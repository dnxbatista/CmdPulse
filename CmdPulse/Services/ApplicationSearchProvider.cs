using System.Collections.Concurrent;
using System.IO;
using System.Text.RegularExpressions;

namespace CmdPulse.Services;

/// <summary>
/// Memory-optimized application search provider
/// </summary>
public class ApplicationSearchProvider : ISearchProvider
{
    private ConcurrentDictionary<string, ApplicationItem>? _appIndex;
    private readonly SemaphoreSlim _indexLock = new(1, 1);
    private bool _isIndexing;
    private bool _hasIndexed;

    public string Name => "Applications";
    public int Priority => 280; // Second priority - Apps after commands

    private static readonly string[] DenyNameContains =
    [
        "uninstall", "updater", "update", "installer", "setup", "bootstrap",
        "crash", "reporter", "helper", "assistant", "diagnostic", "profiler",
        "debugger", "telemetry", "maintenance", "repair", "service", "daemon"
    ];

    private static readonly string[] DenyPathContains =
    [
        "\\windows kits\\", "\\administrative tools\\", "\\windowsapps\\microsoft",
        "\\temp\\", "\\cache\\", "\\logs\\", "\\driverstore\\",
    ];

    private static readonly Regex NonAppNameRegex = new(
        "(unins\\d*|vc_redist|redistributable|runtime|driver|sdk|framework)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public bool CanHandle(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return false;
        if (query.Contains('/') || query.Contains('\\')) return false;
        if (query.Any(c => "+-*/%^".Contains(c)) && query.Any(char.IsDigit)) return false;
        return true;
    }

    public async Task<IEnumerable<SearchResult>> SearchAsync(string query, CancellationToken cancellationToken = default)
    {
        if (!_hasIndexed && !_isIndexing)
        {
            _ = Task.Run(BuildIndexAsync, cancellationToken);
        }

        if (_isIndexing)
            await Task.Delay(100, cancellationToken);

        if (string.IsNullOrWhiteSpace(query) || _appIndex == null || _appIndex.IsEmpty)
            return Enumerable.Empty<SearchResult>();

        var q = query.ToLowerInvariant();

        var top = _appIndex.Values
            .Select(a => new { App = a, Score = Score(a, q) })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .FirstOrDefault();

        if (top is null)
            return Enumerable.Empty<SearchResult>();

        return
        [
            new SearchResult(
                Title: top.App.Name,
                Subtitle: top.App.Description ?? top.App.Path,
                Path: top.App.Path,
                Type: SearchResultType.Application,
                ExecuteAction: () => Launch(top.App.Path),
                Icon: IconExtractor.GetIcon(top.App.ExecutablePath ?? top.App.Path, false)
            )
        ];
    }

    private int Score(ApplicationItem app, string q)
    {
        var n = app.NameLower;
        int s = 0;

        if (n == q) s += 10000;
        if (n.StartsWith(q)) s += 5000;
        if (n.Contains(q)) s += 2000;
        if (app.KeywordsLower.Contains(q)) s += 800;

        return s;
    }

    private async Task BuildIndexAsync()
    {
        await _indexLock.WaitAsync();
        try
        {
            if (_hasIndexed) return;
            _isIndexing = true;
            _appIndex ??= new ConcurrentDictionary<string, ApplicationItem>();
            _appIndex.Clear();

            await Task.WhenAll(
                Task.Run(IndexStartMenuShortcuts),
                Task.Run(IndexCommonLocations));

            _hasIndexed = true;
        }
        finally
        {
            _isIndexing = false;
            _indexLock.Release();
        }
    }

    private void IndexStartMenuShortcuts()
    {
        if (_appIndex == null) return;

        var paths = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft\\Windows\\Start Menu\\Programs"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft\\Windows\\Start Menu\\Programs")
        };

        foreach (var p in paths.Where(Directory.Exists))
            IndexDirectory(p, "*.lnk", 5);
    }

    private void IndexCommonLocations()
    {
        if (_appIndex == null) return;

        var appDirs = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs")
        };

        foreach (var dir in appDirs.Where(Directory.Exists))
        {
            try
            {
                foreach (var sub in Directory.GetDirectories(dir).Take(30))  // Reduced from 40
                    IndexDirectory(sub, "*.exe", 1);
            }
            catch { }
        }
    }

    private void IndexDirectory(string path, string pattern, int depth)
    {
        if (_appIndex == null) return;

        try
        {
            var opt = new EnumerationOptions
            {
                IgnoreInaccessible = true,
                RecurseSubdirectories = true,
                MaxRecursionDepth = depth
            };

            var fileCount = 0;
            foreach (var file in Directory.EnumerateFiles(path, pattern, opt))
            {
                if (fileCount++ > 500) break;  // Limit to prevent excessive memory
                
                try
                {
                    ApplicationItem? app = file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)
                        ? ParseShortcut(file)
                        : CreateFromExe(file);

                    if (app is null || !IsUseful(app))
                        continue;

                    // Keep best candidate for same display name
                    _appIndex.AddOrUpdate(
                        app.NameLower,
                        app,
                        (_, existing) => Prefer(app, existing));
                }
                catch { }
            }
        }
        catch { }
    }

    private static ApplicationItem Prefer(ApplicationItem candidate, ApplicationItem existing)
    {
        int c = CandidateQuality(candidate);
        int e = CandidateQuality(existing);
        return c > e ? candidate : existing;
    }

    private static int CandidateQuality(ApplicationItem a)
    {
        int score = 0;
        var p = (a.ExecutablePath ?? a.Path).ToLowerInvariant();

        if (p.Contains("\\program files\\")) score += 30;
        if (p.Contains("\\appdata\\local\\programs\\")) score += 20;
        if (a.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) score += 10;
        if (!p.Contains("update") && !p.Contains("helper")) score += 15;

        return score;
    }

    private ApplicationItem? ParseShortcut(string shortcutPath)
    {
        try
        {
            var name = Path.GetFileNameWithoutExtension(shortcutPath)
                .Replace(" - Shortcut", "")
                .Replace("-Shortcut", "")
                .Replace("(x64)", "")
                .Replace("(x86)", "")
                .Trim();

            return new ApplicationItem(name, shortcutPath, shortcutPath, null, BuildKeywords(name, shortcutPath));
        }
        catch
        {
            return null;
        }
    }

    private ApplicationItem CreateFromExe(string exePath)
    {
        var name = Path.GetFileNameWithoutExtension(exePath)
            .Replace("_", " ")
            .Replace("-", " ")
            .Trim();

        return new ApplicationItem(name, exePath, exePath, null, BuildKeywords(name, exePath));
    }

    private static string BuildKeywords(string name, string path)
    {
        var n = name.ToLowerInvariant();
        var p = path.ToLowerInvariant();
        var list = new List<string> { n };

        if (p.Contains("chrome") || p.Contains("firefox") || p.Contains("brave") || p.Contains("edge"))
            list.Add("browser");
        if (p.Contains("code") || p.Contains("studio"))
            list.Add("editor");

        return string.Join(' ', list);
    }

    private static bool IsUseful(ApplicationItem app)
    {
        if (string.IsNullOrWhiteSpace(app.Name)) return false;

        var n = app.NameLower;
        var p = app.Path.ToLowerInvariant();
        var ep = (app.ExecutablePath ?? string.Empty).ToLowerInvariant();

        if (n.Length < 2) return false;
        if (NonAppNameRegex.IsMatch(n)) return false;

        foreach (var token in DenyNameContains)
        {
            if (n.Contains(token)) return false;
        }

        foreach (var token in DenyPathContains)
        {
            if (p.Contains(token) || ep.Contains(token)) return false;
        }

        return true;
    }

    private static void Launch(string path)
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

    private sealed record ApplicationItem(string Name, string Path, string? ExecutablePath, string? Description, string Keywords)
    {
        public string NameLower { get; } = Name.ToLowerInvariant();
        public string KeywordsLower { get; } = Keywords.ToLowerInvariant();
    }

    /// <summary>
    /// Clears the application index to free memory when entering background mode
    /// </summary>
    public void ClearIndex()
    {
        _appIndex?.Clear();
        _appIndex = null;
        _hasIndexed = false;
    }
}
