using System.IO;

namespace CmdPulse.Services;

public class CommonFolderSearchProvider : ISearchProvider
{
    private readonly List<CommonFolderItem> _folders;

    public string Name => "CommonFolders";
    public int Priority => 260; // Third priority - Folders after apps

    public CommonFolderSearchProvider()
    {
        _folders = BuildCommonFolders();
    }

    public bool CanHandle(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return false;
        if (query.Contains('/') || query.Contains('\\')) return false;
        if (query.Any(char.IsDigit)) return false;
        return true;
    }

    public Task<IEnumerable<SearchResult>> SearchAsync(string query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            return Task.FromResult(Enumerable.Empty<SearchResult>());

        var q = query.Trim().ToLowerInvariant();

        var matches = _folders
            .Select(f => new { Folder = f, Score = Score(f, q) })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Take(3)
            .Select(x => new SearchResult(
                Title: x.Folder.DisplayName,
                Subtitle: x.Folder.Path,
                Path: x.Folder.Path,
                Type: SearchResultType.Folder,
                ExecuteAction: () => OpenFolder(x.Folder.Path),
                Icon: IconExtractor.GetIcon(x.Folder.Path, true)
            ));

        return Task.FromResult(matches);
    }

    private static int Score(CommonFolderItem folder, string q)
    {
        var name = folder.DisplayNameLower;
        var aliases = folder.AliasesLower;
        int score = 0;

        if (name == q) score += 10000;
        if (aliases.Contains(q)) score += 8000;
        if (name.StartsWith(q)) score += 5000;
        if (name.Contains(q)) score += 2500;

        return score;
    }

    private static List<CommonFolderItem> BuildCommonFolders()
    {
        var list = new List<CommonFolderItem>();

        void add(string displayName, Environment.SpecialFolder folder, params string[] aliases)
        {
            var path = Environment.GetFolderPath(folder);
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
            {
                list.Add(new CommonFolderItem(displayName, path, aliases));
            }
        }

        add("Desktop", Environment.SpecialFolder.DesktopDirectory, "desktop", "area de trabalho");
        add("Documents", Environment.SpecialFolder.MyDocuments, "documents", "documentos", "docs");
        add("Pictures", Environment.SpecialFolder.MyPictures, "pictures", "images", "photos", "imagens", "fotos");
        add("Music", Environment.SpecialFolder.MyMusic, "music", "musicas", "audio");
        add("Videos", Environment.SpecialFolder.MyVideos, "videos", "movies", "filmes");

        // Fix Downloads path (SpecialFolder has no direct Downloads enum in older APIs)
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var downloads = Path.Combine(userProfile, "Downloads");
        if (Directory.Exists(downloads) && list.All(x => !x.Path.Equals(downloads, StringComparison.OrdinalIgnoreCase)))
        {
            list.Add(new CommonFolderItem("Downloads", downloads, new[] { "downloads", "download" }));
        }

        return list;
    }

    private static void OpenFolder(string path)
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

    private sealed record CommonFolderItem(string DisplayName, string Path, string[] Aliases)
    {
        public string DisplayNameLower { get; } = DisplayName.ToLowerInvariant();
        public string[] AliasesLower { get; } = Aliases.Select(a => a.ToLowerInvariant()).ToArray();
    }
}
