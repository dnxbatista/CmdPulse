using System.Windows.Media;

namespace CmdPulse.Services;

/// <summary>
/// Interface for search providers - allows modular search implementations
/// </summary>
public interface ISearchProvider
{
    string Name { get; }
    int Priority { get; }
    Task<IEnumerable<SearchResult>> SearchAsync(string query, CancellationToken cancellationToken = default);
    bool CanHandle(string query);
}

public record SearchResult(
    string Title,
    string Subtitle,
    string Path,
    SearchResultType Type,
    Action ExecuteAction,
    ImageSource? Icon = null
);

public enum SearchResultType
{
    File,
    Folder,
    Application,
    Command,
    Web
}
