using System.Collections.Concurrent;
using System.IO;

namespace CmdPulse.Services;

/// <summary>
/// Memory-optimized file search provider with LAZY indexed search
/// Only indexes on first search, not on startup
/// </summary>
public class FileSearchProvider : ISearchProvider
{
    private const int IndexedResultLimit = 30;
    private const int MaxIndexDepth = 8;
    private const int MaxLiveSearchDepth = 10;
    private const int MaxFilesPerDirectory = 1500;
    private const int MaxDirectoriesPerDirectory = 600;
    private const int MaxItemsPerRoot = 30000;
    private const int MaxLiveDirectoriesVisitedPerRoot = 4000;

    private static readonly HashSet<string> SkippedDirectoryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git",
        ".vs",
        "bin",
        "obj",
        "node_modules"
    };

    private ConcurrentDictionary<string, FileSystemItem>? _index;
    private readonly SemaphoreSlim _indexLock = new(1, 1);
    private bool _isIndexing;
    private bool _hasIndexed;
    private List<string>? _searchPaths;

    public string Name => "Files";
    public int Priority => 100; // Lowest priority - files/folders at the end

    public FileSearchProvider()
    {
        if (App.Settings.IndexOnStartup)
        {
            _ = Task.Run(() => BuildIndexAsync());
        }
    }

    public bool CanHandle(string query)
    {
        return !string.IsNullOrWhiteSpace(query) && char.IsLetter(query[0]);
    }

    public async Task<IEnumerable<SearchResult>> SearchAsync(string query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query) || !CanHandle(query))
            return Enumerable.Empty<SearchResult>();

        if (!_hasIndexed && !_isIndexing)
        {
            _ = Task.Run(() => BuildIndexAsync(), cancellationToken);
        }

        if (_isIndexing)
            await Task.Delay(100, cancellationToken);

        var queryLower = query.Trim().ToLowerInvariant();
        var terms = queryLower.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var maxResults = Math.Max(App.Settings.MaxSearchResults * 2, IndexedResultLimit);

        var results = _index == null || _index.IsEmpty
            ? new List<SearchResult>()
            : GetRankedResults(_index.Values, terms, queryLower, maxResults).ToList();

        if (results.Count < maxResults)
        {
            var liveResults = await SearchFileSystemAsync(queryLower, terms, maxResults - results.Count, cancellationToken);
            results = results
                .Concat(liveResults)
                .DistinctBy(result => result.Path, StringComparer.OrdinalIgnoreCase)
                .Take(maxResults)
                .ToList();
        }

        return results;
    }

    private IEnumerable<SearchResult> GetRankedResults(IEnumerable<FileSystemItem> items, string[] terms, string fullQuery, int maxResults)
    {
        return items
            .Select(item => new
            {
                Item = item,
                Score = CalculateScore(item, terms, fullQuery)
            })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Take(maxResults)
            .Select(x => CreateSearchResult(x.Item));
    }

    private SearchResult CreateSearchResult(FileSystemItem item)
    {
        return new SearchResult(
            Title: Path.GetFileName(item.Path),
            Subtitle: item.Path,
            Path: item.Path,
            Type: item.IsDirectory ? SearchResultType.Folder : SearchResultType.File,
            ExecuteAction: () => OpenFile(item.Path),
            Icon: IconExtractor.GetIcon(item.Path, item.IsDirectory)
        );
    }

    private int CalculateScore(FileSystemItem item, string[] terms, string fullQuery)
    {
        var fileName = item.FileName.ToLowerInvariant();
        var fileNameWithoutExtension = System.IO.Path.GetFileNameWithoutExtension(item.FileName).ToLowerInvariant();
        var path = item.Path.ToLowerInvariant();
        int score = 0;

        if (fileName == fullQuery || fileNameWithoutExtension == fullQuery)
            score += 1000;

        if (path.Contains($"\\{fullQuery}\\") || path.EndsWith($"\\{fullQuery}"))
            score += 700;

        if (fileName.StartsWith(fullQuery))
            score += 500;

        if (fileName.Contains(fullQuery) || fileNameWithoutExtension.Contains(fullQuery))
            score += 200;

        if (terms.All(term => fileName.Contains(term) || path.Contains(term)))
            score += 100;

        score += FuzzyMatch(fileName, fullQuery) * 10;

        if (item.IsDirectory)
            score += 50;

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
            if (_hasIndexed) return;

            _isIndexing = true;
            _index ??= new ConcurrentDictionary<string, FileSystemItem>(StringComparer.OrdinalIgnoreCase);
            _index.Clear();
            _searchPaths ??= GetSearchPaths();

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

    private void IndexDirectory(string rootPath)
    {
        if (_index == null || !Directory.Exists(rootPath))
            return;

        var pending = new Queue<(string Path, int Depth)>();
        pending.Enqueue((rootPath, 0));

        var options = CreateEnumerationOptions();
        var indexedItems = 0;

        while (pending.Count > 0 && indexedItems < MaxItemsPerRoot)
        {
            var (currentPath, depth) = pending.Dequeue();

            if (ShouldSkipDirectory(currentPath))
                continue;

            if (TryAddToIndex(currentPath, true))
                indexedItems++;

            if (depth >= MaxIndexDepth)
                continue;

            int dirCount = 0;
            try
            {
                foreach (var dir in Directory.EnumerateDirectories(currentPath, "*", options))
                {
                    if (dirCount++ >= MaxDirectoriesPerDirectory || indexedItems >= MaxItemsPerRoot)
                        break;

                    if (ShouldSkipDirectory(dir))
                        continue;

                    if (TryAddToIndex(dir, true))
                        indexedItems++;

                    pending.Enqueue((dir, depth + 1));
                }
            }
            catch { }

            int fileCount = 0;
            try
            {
                foreach (var file in Directory.EnumerateFiles(currentPath, "*", options))
                {
                    if (fileCount++ >= MaxFilesPerDirectory || indexedItems >= MaxItemsPerRoot)
                        break;

                    if (TryAddToIndex(file, false))
                        indexedItems++;
                }
            }
            catch { }
        }
    }

    private async Task<List<SearchResult>> SearchFileSystemAsync(string fullQuery, string[] terms, int remainingResults, CancellationToken cancellationToken)
    {
        if (remainingResults <= 0)
            return new List<SearchResult>();

        _searchPaths ??= GetSearchPaths();

        return await Task.Run(() =>
        {
            var matches = new List<(FileSystemItem Item, int Score)>();

            foreach (var rootPath in _searchPaths)
            {
                cancellationToken.ThrowIfCancellationRequested();
                SearchRoot(rootPath, fullQuery, terms, remainingResults, matches, cancellationToken);

                if (matches.Count >= remainingResults * 3)
                    break;
            }

            return matches
                .OrderByDescending(x => x.Score)
                .Select(x => CreateSearchResult(x.Item))
                .DistinctBy(result => result.Path, StringComparer.OrdinalIgnoreCase)
                .Take(remainingResults)
                .ToList();
        }, cancellationToken);
    }

    private void SearchRoot(string rootPath, string fullQuery, string[] terms, int remainingResults, List<(FileSystemItem Item, int Score)> matches, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(rootPath))
            return;

        var pending = new Queue<(string Path, int Depth)>();
        pending.Enqueue((rootPath, 0));

        var options = CreateEnumerationOptions();
        var visitedDirectories = 0;

        while (pending.Count > 0 && visitedDirectories < MaxLiveDirectoriesVisitedPerRoot && matches.Count < remainingResults * 3)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var (currentPath, depth) = pending.Dequeue();
            visitedDirectories++;

            if (ShouldSkipDirectory(currentPath))
                continue;

            TryAddMatch(currentPath, true, fullQuery, terms, matches);

            if (depth >= MaxLiveSearchDepth)
                continue;

            int dirCount = 0;
            try
            {
                foreach (var dir in Directory.EnumerateDirectories(currentPath, "*", options))
                {
                    if (dirCount++ >= MaxDirectoriesPerDirectory || matches.Count >= remainingResults * 3)
                        break;

                    if (ShouldSkipDirectory(dir))
                        continue;

                    TryAddMatch(dir, true, fullQuery, terms, matches);
                    pending.Enqueue((dir, depth + 1));
                }
            }
            catch { }

            int fileCount = 0;
            try
            {
                foreach (var file in Directory.EnumerateFiles(currentPath, "*", options))
                {
                    if (fileCount++ >= MaxFilesPerDirectory || matches.Count >= remainingResults * 3)
                        break;

                    TryAddMatch(file, false, fullQuery, terms, matches);
                }
            }
            catch { }
        }
    }

    private void TryAddMatch(string path, bool isDirectory, string fullQuery, string[] terms, List<(FileSystemItem Item, int Score)> matches)
    {
        try
        {
            var item = new FileSystemItem(path, isDirectory);
            var score = CalculateScore(item, terms, fullQuery);
            if (score > 0)
            {
                matches.Add((item, score));
            }
        }
        catch { }
    }

    private bool TryAddToIndex(string path, bool isDirectory)
    {
        if (_index == null)
            return false;

        try
        {
            return _index.TryAdd(path, new FileSystemItem(path, isDirectory));
        }
        catch
        {
            return false;
        }
    }

    private static EnumerationOptions CreateEnumerationOptions()
    {
        return new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = false,
            ReturnSpecialDirectories = false,
            AttributesToSkip = FileAttributes.System | FileAttributes.ReparsePoint
        };
    }

    private static bool ShouldSkipDirectory(string path)
    {
        var name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return SkippedDirectoryNames.Contains(name);
    }

    private List<string> GetSearchPaths()
    {
        var paths = new List<string>();

        void add(string? path)
        {
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
            {
                paths.Add(path);
            }
        }

        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        add(userProfile);
        add(Path.Combine(userProfile, "Desktop"));
        add(Path.Combine(userProfile, "Documents"));
        add(Path.Combine(userProfile, "Downloads"));
        add(Path.Combine(userProfile, "AppData"));
        add(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
        add(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

        return paths
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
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
        catch { }
    }

    public void ClearIndex()
    {
        _index?.Clear();
        _index = null;
        _hasIndexed = false;
        _searchPaths = null;
    }

    private record FileSystemItem(string Path, bool IsDirectory)
    {
        public string FileName { get; } = System.IO.Path.GetFileName(Path);
    }
}
