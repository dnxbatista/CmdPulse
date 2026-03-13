using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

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
        if (n.Contains(q) )  s += 2000;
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
                Task.Run(IndexCommonLocations),
                Task.Run(IndexAppPathsRegistry),
                Task.Run(IndexInstalledAppsRegistry));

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
                foreach (var sub in Directory.GetDirectories(dir).Take(200))
                    IndexDirectory(sub, "*.exe", 1);
            }
            catch { }
        }
    }

    private void IndexAppPathsRegistry()
    {
        if (_appIndex == null) return;

        IndexAppPathsFromHive(RegistryHive.CurrentUser, RegistryView.Default);
        IndexAppPathsFromHive(RegistryHive.LocalMachine, RegistryView.Registry64);
        IndexAppPathsFromHive(RegistryHive.LocalMachine, RegistryView.Registry32);
    }

    private void IndexAppPathsFromHive(RegistryHive hive, RegistryView view)
    {
        if (_appIndex == null) return;

        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var appPaths = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths");
            if (appPaths == null) return;

            foreach (var subKeyName in appPaths.GetSubKeyNames())
            {
                try
                {
                    using var subKey = appPaths.OpenSubKey(subKeyName);
                    var rawPath = subKey?.GetValue(null) as string;
                    var exePath = ParseExecutablePath(rawPath);
                    if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
                        continue;

                    var name = BuildDisplayName(exePath, Path.GetFileNameWithoutExtension(subKeyName));
                    var app = new ApplicationItem(name, exePath, exePath, null, BuildKeywords(name, exePath));
                    if (!IsUseful(app))
                        continue;

                    _appIndex.AddOrUpdate(app.NameLower, app, (_, existing) => Prefer(app, existing));
                }
                catch { }
            }
        }
        catch { }
    }

    private void IndexInstalledAppsRegistry()
    {
        if (_appIndex == null) return;

        IndexInstalledAppsFromHive(RegistryHive.CurrentUser, RegistryView.Default);
        IndexInstalledAppsFromHive(RegistryHive.LocalMachine, RegistryView.Registry64);
        IndexInstalledAppsFromHive(RegistryHive.LocalMachine, RegistryView.Registry32);
    }

    private void IndexInstalledAppsFromHive(RegistryHive hive, RegistryView view)
    {
        if (_appIndex == null) return;

        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var uninstall = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            if (uninstall == null) return;

            foreach (var subKeyName in uninstall.GetSubKeyNames())
            {
                try
                {
                    using var appKey = uninstall.OpenSubKey(subKeyName);
                    if (appKey == null || IsSystemOrUpdateEntry(appKey))
                        continue;

                    var name = appKey.GetValue("DisplayName") as string;
                    if (string.IsNullOrWhiteSpace(name))
                        continue;

                    var iconPath = ParseExecutablePath(appKey.GetValue("DisplayIcon") as string);
                    var installLocation = appKey.GetValue("InstallLocation") as string;
                    var exePath = ResolveExecutablePath(iconPath, installLocation, name);
                    if (string.IsNullOrWhiteSpace(exePath))
                        continue;

                    var app = new ApplicationItem(name.Trim(), exePath, exePath, null, BuildKeywords(name, exePath));
                    if (!IsUseful(app))
                        continue;

                    _appIndex.AddOrUpdate(app.NameLower, app, (_, existing) => Prefer(app, existing));
                }
                catch { }
            }
        }
        catch { }
    }

    private static bool IsSystemOrUpdateEntry(RegistryKey appKey)
    {
        var systemComponent = appKey.GetValue("SystemComponent");
        if (systemComponent is int intValue && intValue == 1)
            return true;

        var releaseType = (appKey.GetValue("ReleaseType") as string) ?? string.Empty;
        if (releaseType.Contains("Update", StringComparison.OrdinalIgnoreCase)
            || releaseType.Contains("Hotfix", StringComparison.OrdinalIgnoreCase)
            || releaseType.Contains("Security", StringComparison.OrdinalIgnoreCase))
            return true;

        var parentKeyName = appKey.GetValue("ParentKeyName") as string;
        return !string.IsNullOrWhiteSpace(parentKeyName);
    }

    private static string? ResolveExecutablePath(string? iconPath, string? installLocation, string displayName)
    {
        if (!string.IsNullOrWhiteSpace(iconPath) && File.Exists(iconPath))
            return iconPath;

        if (string.IsNullOrWhiteSpace(installLocation))
            return null;

        var expandedPath = Environment.ExpandEnvironmentVariables(installLocation.Trim().Trim('"'));
        if (!Directory.Exists(expandedPath))
            return null;

        try
        {
            var tokenized = displayName.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            var top = Directory.EnumerateFiles(expandedPath, "*.exe", SearchOption.TopDirectoryOnly)
                .Take(40)
                .Select(path => new
                {
                    Path = path,
                    Score = tokenized.Count(t => Path.GetFileNameWithoutExtension(path).Contains(t, StringComparison.OrdinalIgnoreCase))
                })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .Select(x => x.Path)
                .FirstOrDefault();

            return top;
        }
        catch
        {
            return null;
        }
    }

    private static string? ParseExecutablePath(string? rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
            return null;

        var value = Environment.ExpandEnvironmentVariables(rawPath).Trim();
        var commaIndex = value.IndexOf(',');
        if (commaIndex > 0)
            value = value[..commaIndex];

        value = value.Trim().Trim('"');

        return value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? value : null;
    }

    private static string BuildDisplayName(string exePath, string fallback)
    {
        try
        {
            var info = FileVersionInfo.GetVersionInfo(exePath);
            if (!string.IsNullOrWhiteSpace(info.ProductName) && info.ProductName.Length > 2)
                return info.ProductName;
            if (!string.IsNullOrWhiteSpace(info.FileDescription) && info.FileDescription.Length > 2)
                return info.FileDescription;
        }
        catch { }

        return fallback;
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
