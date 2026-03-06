using System.Collections.Concurrent;
using System.IO;

namespace CmdPulse.Services;

/// <summary>
/// High-performance file search provider with LAZY indexed search
/// Optimized for minimal RAM usage - indexes only on first search
/// </summary>
public class FileSearchProvider : ISearchProvider
{
    private readonly ConcurrentDictionary<string, FileSystemItem> _index = new();
    private readonly SemaphoreSlim _indexLock = new(1, 1);
    private bool _isIndexing;
    private bool _hasIndexed;
    private List<string>? _searchPaths;

    public string Name => "Files";
    public int Priority => 100; // Lowest priority - files/folders at the end

    public FileSearchProvider()
    {
        // Start indexing on startup if enabled in settings
        if (App.Settings.IndexOnStartup)
        {
            _ = Task.Run(() => BuildIndexAsync());
        }
    }

    public bool CanHandle(string query)
    {
        // Only search files if first character is a letter
        return !string.IsNullOrWhiteSpace(query) && char.IsLetter(query[0]);
    }

    public async Task<IEnumerable<SearchResult>> SearchAsync(string query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query) || !CanHandle(query))
            return Enumerable.Empty<SearchResult>();

        // Lazy indexing - build index on first search
        if (!_hasIndexed && !_isIndexing)
        {
            _ = Task.Run(() => BuildIndexAsync(), cancellationToken);
        }

        // Wait a bit if still indexing
        if (_isIndexing)
            await Task.Delay(100, cancellationToken);

        var queryLower = query.ToLowerInvariant();
        var terms = queryLower.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        // Fast fuzzy search using scoring
        var results = _index.Values
            .Select(item => new
            {
                Item = item,
                Score = CalculateScore(item, terms, queryLower)
            })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Take(50)
            .Select(x => new SearchResult(
                Title: Path.GetFileName(x.Item.Path),
                Subtitle: x.Item.Path,
                Path: x.Item.Path,
                Type: x.Item.IsDirectory ? SearchResultType.Folder : SearchResultType.File,
                ExecuteAction: () => OpenFile(x.Item.Path),
                Icon: IconExtractor.GetIcon(x.Item.Path, x.Item.IsDirectory)
            ));

        return results;
    }

    private int CalculateScore(FileSystemItem item, string[] terms, string fullQuery)
    {
        var fileName = item.FileName.ToLowerInvariant();
        var path = item.Path.ToLowerInvariant();
        int score = 0;

        // Exact match bonus
        if (fileName == fullQuery)
            score += 1000;

        // Starts with bonus
        if (fileName.StartsWith(fullQuery))
            score += 500;

        // Contains bonus
        if (fileName.Contains(fullQuery))
            score += 200;

        // All terms present
        if (terms.All(term => fileName.Contains(term) || path.Contains(term)))
            score += 100;

        // Fuzzy match
        score += FuzzyMatch(fileName, fullQuery) * 10;

        // Prefer shorter paths
        score -= path.Length / 10;

        return score;
    }

    private int FuzzyMatch(string text, string pattern)
    {
        int score = 0;
        int patternIndex = 0;

        for (int i = 0; i < text.Length && patternIndex < pattern.Length; i++)
        {
            if (text[i] == pattern[patternIndex])
            {
                score++;
                patternIndex++;
            }
        }

        return patternIndex == pattern.Length ? score : 0;
    }

    private async Task BuildIndexAsync()
    {
        await _indexLock.WaitAsync();
        try
        {
            _isIndexing = true;
            _index.Clear();

            // Initialize search paths lazily
            _searchPaths ??= GetSearchPaths();

            // Use lower priority thread for background indexing
            var originalPriority = Thread.CurrentThread.Priority;
            Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;

            try
            {
                var tasks = _searchPaths.Select(path => Task.Run(() => IndexDirectory(path)));
                await Task.WhenAll(tasks);
                _hasIndexed = true;
            }
            finally
            {
                Thread.CurrentThread.Priority = originalPriority;
            }
        }
        finally
        {
            _isIndexing = false;
            _indexLock.Release();
        }
    }

    private void IndexDirectory(string path)
    {
        try
        {
            var options = new EnumerationOptions
            {
                IgnoreInaccessible = true,
                RecurseSubdirectories = true,
                MaxRecursionDepth = 5
            };

            // Index files
            foreach (var file in Directory.EnumerateFiles(path, "*.*", options))
            {
                try
                {
                    var item = new FileSystemItem(file, false);
                    _index.TryAdd(file, item);
                }
                catch { /* Skip files we can't access */ }
            }

            // Index directories
            foreach (var dir in Directory.EnumerateDirectories(path, "*", options))
            {
                try
                {
                    var item = new FileSystemItem(dir, true);
                    _index.TryAdd(dir, item);
                }
                catch { /* Skip directories we can't access */ }
            }
        }
        catch { /* Skip paths we can't access */ }
    }

    private List<string> GetSearchPaths()
    {
        var paths = new List<string>();

        // User profile directories
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        paths.Add(Path.Combine(userProfile, "Desktop"));
        paths.Add(Path.Combine(userProfile, "Documents"));
        paths.Add(Path.Combine(userProfile, "Downloads"));

        // Program Files (for applications)
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (Directory.Exists(programFiles))
            paths.Add(programFiles);

        return paths.Where(Directory.Exists).ToList();
    }

    private void OpenFile(string path)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            });
        }
        catch { /* Handle errors silently */ }
    }

    /// <summary>
    /// Clears the file index to free memory
    /// Call when app goes to background mode
    /// </summary>
    public void ClearIndex()
    {
        _index.Clear();
        _hasIndexed = false;
        _searchPaths = null;

        // Force garbage collection after clearing
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized);
    }

    private record FileSystemItem(string Path, bool IsDirectory)
    {
        public string FileName { get; } = System.IO.Path.GetFileName(Path);
    }
}
