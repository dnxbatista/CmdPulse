using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CmdPulse.Services;

/// <summary>
/// Web search provider - opens URLs and provides shortcuts to popular websites
/// Similar to Raycast's web search functionality
/// </summary>
public class WebSearchProvider : ISearchProvider
{
    private readonly List<WebShortcut> _shortcuts;
    private static readonly Regex UrlPattern = new Regex(
        @"^(https?://|www\.)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase
    );

    public string Name => "Web";
    public int Priority => 250; // Between apps and folders

    public WebSearchProvider()
    {
        _shortcuts = BuildDefaultShortcuts();
    }

    public bool CanHandle(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return false;
        
        // Handle direct URLs
        if (UrlPattern.IsMatch(query)) return true;
        
        // Handle shortcuts and search queries
        var parts = query.Trim().Split(' ', 2);
        var keyword = parts[0].ToLowerInvariant();
        
        return _shortcuts.Any(s => s.Keyword == keyword || s.AlternativeKeywords.Contains(keyword));
    }

    public Task<IEnumerable<SearchResult>> SearchAsync(string query, CancellationToken cancellationToken = default)
    {
        var results = new List<SearchResult>();
        var trimmedQuery = query.Trim();

        // Handle direct URL
        if (UrlPattern.IsMatch(trimmedQuery))
        {
            var url = EnsureHttpPrefix(trimmedQuery);
            results.Add(new SearchResult(
                Title: $"Open {url}",
                Subtitle: "Press Enter to open in browser",
                Path: url,
                Type: SearchResultType.Command,
                ExecuteAction: () => OpenUrl(url),
                Icon: CreateBrowserIcon()
            ));
            return Task.FromResult<IEnumerable<SearchResult>>(results);
        }

        // Handle shortcuts and searches
        var parts = trimmedQuery.Split(' ', 2);
        var keyword = parts[0].ToLowerInvariant();
        var searchTerm = parts.Length > 1 ? parts[1] : "";

        var matchingShortcuts = _shortcuts
            .Where(s => s.Keyword == keyword || s.AlternativeKeywords.Contains(keyword))
            .ToList();

        foreach (var shortcut in matchingShortcuts)
        {
            string url;
            string title;
            string subtitle;

            if (!string.IsNullOrWhiteSpace(searchTerm) && !string.IsNullOrWhiteSpace(shortcut.SearchUrl))
            {
                // Search query
                url = string.Format(shortcut.SearchUrl, Uri.EscapeDataString(searchTerm));
                title = $"Search {shortcut.Name} for '{searchTerm}'";
                subtitle = $"Open {shortcut.BaseUrl}";
            }
            else
            {
                // Direct shortcut
                url = shortcut.BaseUrl;
                title = $"Open {shortcut.Name}";
                subtitle = shortcut.BaseUrl;
            }

            results.Add(new SearchResult(
                Title: title,
                Subtitle: subtitle,
                Path: url,
                Type: SearchResultType.Command,
                ExecuteAction: () => OpenUrl(url),
                Icon: CreateWebsiteIcon(shortcut)
            ));
        }

        return Task.FromResult<IEnumerable<SearchResult>>(results);
    }

    private static string EnsureHttpPrefix(string url)
    {
        if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return "https://" + url;
        }
        return url;
    }

    private static void OpenUrl(string url)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            };
            Process.Start(psi);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"Failed to open URL: {ex.Message}",
                "Error",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error
            );
        }
    }

    private static ImageSource CreateBrowserIcon()
    {
        // Create a simple browser icon
        var drawingGroup = new DrawingGroup();
        var geometryDrawing = new GeometryDrawing
        {
            Brush = new SolidColorBrush(Color.FromRgb(0, 120, 215)),
            Geometry = Geometry.Parse("M12,2C6.48,2 2,6.48 2,12C2,17.52 6.48,22 12,22C17.52,22 22,17.52 22,12C22,6.48 17.52,2 12,2M12,20C7.59,20 4,16.41 4,12C4,7.59 7.59,4 12,4C16.41,4 20,7.59 20,12C20,16.41 16.41,20 12,20M12,6C8.69,6 6,8.69 6,12C6,15.31 8.69,18 12,18C15.31,18 18,15.31 18,12C18,8.69 15.31,6 12,6Z")
        };
        drawingGroup.Children.Add(geometryDrawing);
        return new DrawingImage(drawingGroup);
    }

    private static ImageSource CreateWebsiteIcon(WebShortcut shortcut)
    {
        // Create colored icon based on shortcut color
        var drawingGroup = new DrawingGroup();
        var geometryDrawing = new GeometryDrawing
        {
            Brush = new SolidColorBrush(shortcut.Color),
            Geometry = Geometry.Parse("M12,2C6.48,2 2,6.48 2,12C2,17.52 6.48,22 12,22C17.52,22 22,17.52 22,12C22,6.48 17.52,2 12,2M12,20C7.59,20 4,16.41 4,12C4,7.59 7.59,4 12,4C16.41,4 20,7.59 20,12C20,16.41 16.41,20 12,20Z")
        };
        drawingGroup.Children.Add(geometryDrawing);
        return new DrawingImage(drawingGroup);
    }

    private static List<WebShortcut> BuildDefaultShortcuts()
    {
        return new List<WebShortcut>
        {
            // Search Engines
            new("Google", "google", "https://www.google.com", "https://www.google.com/search?q={0}",
                Color.FromRgb(66, 133, 244), new[] { "g", "search" }),
            new("Bing", "bing", "https://www.bing.com", "https://www.bing.com/search?q={0}",
                Color.FromRgb(0, 130, 153), new[] { "b" }),
            new("DuckDuckGo", "ddg", "https://duckduckgo.com", "https://duckduckgo.com/?q={0}",
                Color.FromRgb(222, 88, 51), new[] { "duck", "duckduckgo" }),

            // Social Media
            new("YouTube", "youtube", "https://www.youtube.com", "https://www.youtube.com/results?search_query={0}",
                Color.FromRgb(255, 0, 0), new[] { "yt", "video" }),
            new("Twitter/X", "twitter", "https://twitter.com", "https://twitter.com/search?q={0}",
                Color.FromRgb(29, 155, 240), new[] { "x", "tweet" }),
            new("LinkedIn", "linkedin", "https://www.linkedin.com", "https://www.linkedin.com/search/results/all/?keywords={0}",
                Color.FromRgb(0, 119, 181), new[] { "li" }),
            new("Reddit", "reddit", "https://www.reddit.com", "https://www.reddit.com/search/?q={0}",
                Color.FromRgb(255, 69, 0), new[] { "r" }),

            // Development
            new("GitHub", "github", "https://github.com", "https://github.com/search?q={0}",
                Color.FromRgb(36, 41, 47), new[] { "gh", "git" }),
            new("Stack Overflow", "stackoverflow", "https://stackoverflow.com", "https://stackoverflow.com/search?q={0}",
                Color.FromRgb(244, 128, 36), new[] { "so", "stack" }),
            new("GitLab", "gitlab", "https://gitlab.com", "https://gitlab.com/search?search={0}",
                Color.FromRgb(252, 109, 38), new[] { "gl" }),
            new("NPM", "npm", "https://www.npmjs.com", "https://www.npmjs.com/search?q={0}",
                Color.FromRgb(203, 56, 55), Array.Empty<string>()),
            new("NuGet", "nuget", "https://www.nuget.org", "https://www.nuget.org/packages?q={0}",
                Color.FromRgb(0, 112, 204), Array.Empty<string>()),

            // Productivity
            new("Gmail", "gmail", "https://mail.google.com", "https://mail.google.com/mail/u/0/#search/{0}",
                Color.FromRgb(234, 67, 53), new[] { "mail", "email" }),
            new("Google Drive", "drive", "https://drive.google.com", "https://drive.google.com/drive/search?q={0}",
                Color.FromRgb(66, 133, 244), new[] { "gdrive" }),
            new("Notion", "notion", "https://www.notion.so", null,
                Color.FromRgb(0, 0, 0), Array.Empty<string>()),
            new("Trello", "trello", "https://trello.com", "https://trello.com/search?q={0}",
                Color.FromRgb(0, 121, 191), Array.Empty<string>()),

            // Shopping & Entertainment
            new("Amazon", "amazon", "https://www.amazon.com", "https://www.amazon.com/s?k={0}",
                Color.FromRgb(255, 153, 0), new[] { "amz" }),
            new("Netflix", "netflix", "https://www.netflix.com", "https://www.netflix.com/search?q={0}",
                Color.FromRgb(229, 9, 20), Array.Empty<string>()),
            new("Spotify", "spotify", "https://open.spotify.com", "https://open.spotify.com/search/{0}",
                Color.FromRgb(30, 215, 96), Array.Empty<string>()),

            // Documentation
            new("MDN", "mdn", "https://developer.mozilla.org", "https://developer.mozilla.org/en-US/search?q={0}",
                Color.FromRgb(0, 0, 0), new[] { "mozilla" }),
            new("Microsoft Docs", "docs", "https://docs.microsoft.com", "https://docs.microsoft.com/en-us/search/?terms={0}",
                Color.FromRgb(0, 120, 215), new[] { "msdocs", "microsoft" }),

            // Maps
            new("Google Maps", "maps", "https://www.google.com/maps", "https://www.google.com/maps/search/{0}",
                Color.FromRgb(52, 168, 83), new[] { "map", "gmaps" }),

            // Translation
            new("Google Translate", "translate", "https://translate.google.com", "https://translate.google.com/?sl=auto&tl=en&text={0}",
                Color.FromRgb(66, 133, 244), new[] { "trans" }),
        };
    }

    private record WebShortcut(
        string Name,
        string Keyword,
        string BaseUrl,
        string? SearchUrl,
        Color Color,
        string[] AlternativeKeywords
    );
}
