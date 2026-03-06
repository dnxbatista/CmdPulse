using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using CmdPulse.Services;

namespace CmdPulse.ViewModels;

/// <summary>
/// Main view model for the search window
/// </summary>
public class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly List<ISearchProvider> _searchProviders;
    private CancellationTokenSource? _searchCts;
    private string _searchQuery = string.Empty;
    private SearchResult? _selectedResult;
    private int _selectedIndex;
    private Visibility _resultsVisibility = Visibility.Collapsed;
    private bool _disposed = false;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<SearchResult> SearchResults { get; } = new();

    // Expose search providers for access (e.g., ClearIndex on app close)
    public IReadOnlyList<ISearchProvider> SearchProviders => _searchProviders.AsReadOnly();

    public Visibility ResultsVisibility
    {
        get => _resultsVisibility;
        set
        {
            if (_resultsVisibility != value)
            {
                _resultsVisibility = value;
                OnPropertyChanged();
            }
        }
    }

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (_searchQuery != value)
            {
                _searchQuery = value;
                OnPropertyChanged();
                UpdateResultsVisibility();
                _ = PerformSearchAsync();
            }
        }
    }

    public SearchResult? SelectedResult
    {
        get => _selectedResult;
        set
        {
            if (_selectedResult != value)
            {
                _selectedResult = value;
                OnPropertyChanged();
            }
        }
    }

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (_selectedIndex != value)
            {
                _selectedIndex = value;
                OnPropertyChanged();
            }
        }
    }

    public ICommand ExecuteCommand { get; }
    public ICommand MoveUpCommand { get; }
    public ICommand MoveDownCommand { get; }

    public MainViewModel()
    {
        // Lazy initialization - providers created on first use
        _searchProviders = new List<ISearchProvider>();

        ExecuteCommand = new RelayCommand(ExecuteSelected);
        MoveUpCommand = new RelayCommand(MoveUp);
        MoveDownCommand = new RelayCommand(MoveDown);
    }

    private void EnsureProvidersInitialized()
    {
        if (_searchProviders.Count == 0)
        {
            var settings = App.Settings;

            if (settings.EnableCommandSearch)
                _searchProviders.Add(new CustomCommandProvider());     // Priority 300
            if (settings.EnableAppSearch)
                _searchProviders.Add(new ApplicationSearchProvider()); // Priority 280
            if (settings.EnableFolderSearch)
                _searchProviders.Add(new CommonFolderSearchProvider()); // Priority 260
            if (settings.EnableWebSearch)
                _searchProviders.Add(new WebSearchProvider());         // Priority 250
            if (settings.EnableCalculator)
                _searchProviders.Add(new CalculatorProvider());        // Priority 200
            if (settings.EnableFileSearch)
                _searchProviders.Add(new FileSearchProvider());        // Priority 100
        }
    }

    private async Task PerformSearchAsync()
    {
        // Ensure providers are initialized (lazy loading)
        EnsureProvidersInitialized();

        // Cancel previous search and properly dispose old token source
        if (_searchCts != null)
        {
            _searchCts.Cancel();
            try { _searchCts.Dispose(); }
            catch { /* Ignore disposal errors */ }
        }

        _searchCts = new CancellationTokenSource();
        var token = _searchCts.Token;

        // Clear if query is empty
        if (string.IsNullOrWhiteSpace(_searchQuery))
        {
            SearchResults.Clear();
            return;
        }

        // Small delay for debouncing
        try
        {
            await Task.Delay(50, token);
            if (token.IsCancellationRequested) return;
        }
        catch (OperationCanceledException) { return; }

        // Execute search across all providers
        var results = new List<SearchResult>();
        foreach (var provider in _searchProviders.Where(p => p.CanHandle(_searchQuery)))
        {
            try
            {
                var providerResults = await provider.SearchAsync(_searchQuery, token);
                results.AddRange(providerResults);
            }
            catch (OperationCanceledException) { return; }
            catch { /* Skip failed providers */ }
        }

        if (token.IsCancellationRequested) return;

        // Update UI - respect MaxSearchResults setting
        SearchResults.Clear();
        int maxResults = App.Settings.MaxSearchResults;
        foreach (var result in results.Take(maxResults))
        {
            SearchResults.Add(result);
        }

        SelectedIndex = 0;
        if (SearchResults.Any())
            SelectedResult = SearchResults[0];
    }

    private void UpdateResultsVisibility()
    {
        // Show results list only when there's text in search box
        ResultsVisibility = string.IsNullOrWhiteSpace(_searchQuery) 
            ? Visibility.Collapsed 
            : Visibility.Visible;
    }

    private void ExecuteSelected()
    {
        if (SelectedResult != null)
        {
            SelectedResult.ExecuteAction?.Invoke();
        }
    }

    private void MoveUp()
    {
        if (SelectedIndex > 0)
        {
            SelectedIndex--;
            SelectedResult = SearchResults[SelectedIndex];
        }
    }

    private void MoveDown()
    {
        if (SelectedIndex < SearchResults.Count - 1)
        {
            SelectedIndex++;
            SelectedResult = SearchResults[SelectedIndex];
        }
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    /// <summary>
    /// Properly dispose resources when view model is no longer needed
    /// </summary>
    public void Dispose()
    {
        if (_disposed) return;
        
        // Cancel any pending search operations
        _searchCts?.Cancel();
        _searchCts?.Dispose();
        _searchCts = null;

        // Clear all collections to release references
        SearchResults.Clear();
        _searchProviders.Clear();
        
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    ~MainViewModel()
    {
        Dispose();
    }
}

/// <summary>
/// Simple relay command implementation
/// </summary>
public class RelayCommand : ICommand
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;

    public event EventHandler? CanExecuteChanged;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;
    public void Execute(object? parameter) => _execute();
}
