using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using CmdPulse.Settings;

namespace CmdPulse.ViewModels;

public class SettingsViewModel : INotifyPropertyChanged
{
    private readonly AppSettings _settings;
    private bool _launchAtStartup;
    private bool _enableCommandSearch;
    private bool _enableAppSearch;
    private bool _enableWebSearch;
    private bool _enableFolderSearch;
    private bool _enableCalculator;
    private bool _enableFileSearch;
    private int _maxSearchResults;
    private int _windowOpacity;
    private bool _showNotifications;
    private bool _indexOnStartup;
    private int _indexRefreshIntervalMinutes;
    private bool _clearIndexOnClose;
    private bool _disableInFullscreen;
    private string _appVersion;
    private string _releaseChannel;

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string name = "") =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool SetProperty<T>(ref T backingStore, T value, [CallerMemberName] string propertyName = "")
    {
        if (EqualityComparer<T>.Default.Equals(backingStore, value))
            return false;

        backingStore = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    public bool LaunchAtStartup
    {
        get => _launchAtStartup;
        set
        {
            if (SetProperty(ref _launchAtStartup, value))
                _settings.LaunchAtStartup = value;
        }
    }

    public bool EnableCommandSearch
    {
        get => _enableCommandSearch;
        set
        {
            if (SetProperty(ref _enableCommandSearch, value))
                _settings.EnableCommandSearch = value;
        }
    }

    public bool EnableAppSearch
    {
        get => _enableAppSearch;
        set
        {
            if (SetProperty(ref _enableAppSearch, value))
                _settings.EnableAppSearch = value;
        }
    }

    public bool EnableWebSearch
    {
        get => _enableWebSearch;
        set
        {
            if (SetProperty(ref _enableWebSearch, value))
                _settings.EnableWebSearch = value;
        }
    }

    public bool EnableFolderSearch
    {
        get => _enableFolderSearch;
        set
        {
            if (SetProperty(ref _enableFolderSearch, value))
                _settings.EnableFolderSearch = value;
        }
    }

    public bool EnableCalculator
    {
        get => _enableCalculator;
        set
        {
            if (SetProperty(ref _enableCalculator, value))
                _settings.EnableCalculator = value;
        }
    }

    public bool EnableFileSearch
    {
        get => _enableFileSearch;
        set
        {
            if (SetProperty(ref _enableFileSearch, value))
                _settings.EnableFileSearch = value;
        }
    }

    public int MaxSearchResults
    {
        get => _maxSearchResults;
        set
        {
            if (SetProperty(ref _maxSearchResults, value))
                _settings.MaxSearchResults = value;
        }
    }

    public int WindowOpacity
    {
        get => _windowOpacity;
        set
        {
            if (SetProperty(ref _windowOpacity, value))
                _settings.WindowOpacity = value;
        }
    }

    public bool ShowNotifications
    {
        get => _showNotifications;
        set
        {
            if (SetProperty(ref _showNotifications, value))
                _settings.ShowNotifications = value;
        }
    }

    public bool IndexOnStartup
    {
        get => _indexOnStartup;
        set
        {
            if (SetProperty(ref _indexOnStartup, value))
                _settings.IndexOnStartup = value;
        }
    }

    public int IndexRefreshIntervalMinutes
    {
        get => _indexRefreshIntervalMinutes;
        set
        {
            if (SetProperty(ref _indexRefreshIntervalMinutes, value))
                _settings.IndexRefreshIntervalMinutes = value;
        }
    }

    public bool ClearIndexOnClose
    {
        get => _clearIndexOnClose;
        set
        {
            if (SetProperty(ref _clearIndexOnClose, value))
                _settings.ClearIndexOnClose = value;
        }
    }

    public bool DisableInFullscreen
    {
        get => _disableInFullscreen;
        set
        {
            if (SetProperty(ref _disableInFullscreen, value))
                _settings.DisableInFullscreen = value;
        }
    }

    public string AppVersion
    {
        get => _appVersion;
    }

    public string ReleaseChannel
    {
        get => _releaseChannel;
    }

    public ICommand SaveSettingsCommand { get; }
    public ICommand ResetSettingsCommand { get; }

    public SettingsViewModel()
    {
        _settings = AppSettings.Load();
        LoadSettings();

        // Get app version from assembly
        var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        _appVersion = version?.ToString(3) ?? "1.0.0";

#if DEBUG
        _releaseChannel = "Development Release";
#else
        _releaseChannel = "Official Release";
#endif

        SaveSettingsCommand = new RelayCommand(SaveSettings);
        ResetSettingsCommand = new RelayCommand(ResetSettings);
    }

    private void LoadSettings()
    {
        _launchAtStartup = _settings.LaunchAtStartup;
        _enableCommandSearch = _settings.EnableCommandSearch;
        _enableAppSearch = _settings.EnableAppSearch;
        _enableWebSearch = _settings.EnableWebSearch;
        _enableFolderSearch = _settings.EnableFolderSearch;
        _enableCalculator = _settings.EnableCalculator;
        _enableFileSearch = _settings.EnableFileSearch;
        _maxSearchResults = _settings.MaxSearchResults;
        _windowOpacity = _settings.WindowOpacity;
        _showNotifications = _settings.ShowNotifications;
        _indexOnStartup = _settings.IndexOnStartup;
        _indexRefreshIntervalMinutes = _settings.IndexRefreshIntervalMinutes;
        _clearIndexOnClose = _settings.ClearIndexOnClose;
        _disableInFullscreen = _settings.DisableInFullscreen;
    }

    private void SaveSettings()
    {
        _settings.Save();
        
        // Notify MainWindow to update settings
        if (App.Current.MainWindow is MainWindow mainWindow)
        {
            mainWindow.UpdateSettings();
        }
    }

    private void ResetSettings()
    {
        var defaultSettings = new AppSettings();
        LaunchAtStartup = defaultSettings.LaunchAtStartup;
        EnableCommandSearch = defaultSettings.EnableCommandSearch;
        EnableAppSearch = defaultSettings.EnableAppSearch;
        EnableWebSearch = defaultSettings.EnableWebSearch;
        EnableFolderSearch = defaultSettings.EnableFolderSearch;
        EnableCalculator = defaultSettings.EnableCalculator;
        EnableFileSearch = defaultSettings.EnableFileSearch;
        MaxSearchResults = defaultSettings.MaxSearchResults;
        WindowOpacity = defaultSettings.WindowOpacity;
        ShowNotifications = defaultSettings.ShowNotifications;
        IndexOnStartup = defaultSettings.IndexOnStartup;
        IndexRefreshIntervalMinutes = defaultSettings.IndexRefreshIntervalMinutes;
        ClearIndexOnClose = defaultSettings.ClearIndexOnClose;
        DisableInFullscreen = defaultSettings.DisableInFullscreen;
    }
}
