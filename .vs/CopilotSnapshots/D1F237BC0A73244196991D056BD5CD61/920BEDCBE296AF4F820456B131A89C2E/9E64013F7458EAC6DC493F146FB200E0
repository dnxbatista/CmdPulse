using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using CmdPulse.Services;
using CmdPulse.ViewModels;
using CmdPulse.Settings;

namespace CmdPulse
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly GlobalHotKeyManager _hotKeyManager;
        private readonly MainViewModel _viewModel;
        private bool _isInitialized = false;
        private AppSettings _settings;
        private bool _isClosingForReal = false;

        public MainWindow()
        {
            InitializeComponent();

            _settings = AppSettings.Load();
            _viewModel = new MainViewModel();
            DataContext = _viewModel;

            _hotKeyManager = new GlobalHotKeyManager();
            _hotKeyManager.HotKeyPressed += ShowWindow;

            // Don't hide yet - need to load first
            Loaded += MainWindow_Loaded;
            ContentRendered += MainWindow_ContentRendered;
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // Register global hotkey (Alt + Space)
            try
            {
                var helper = new WindowInteropHelper(this);
                _hotKeyManager.Register(helper.Handle);
                _isInitialized = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to register hotkey Alt+Space. Another application might be using it.\n\nError: {ex.Message}",
                    "Hotkey Registration Failed", MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            // Override close button to minimize to tray instead
            this.Closing += (s, e) =>
            {
                if (!_isClosingForReal)
                {
                    e.Cancel = true;
                    Hide();
                    WindowState = WindowState.Minimized;
                }
            };
        }

        private void MainWindow_ContentRendered(object sender, EventArgs e)
        {
            // Hide window after it's fully rendered
            if (_isInitialized)
            {
                Hide();
            }
        }

        private void ShowWindow()
        {
            Dispatcher.Invoke(() =>
            {
                // Double-check fullscreen status when showing (in case hotkey detection was bypassed)
                if (_settings.DisableInFullscreen && FullscreenDetector.IsFullscreenApplicationRunning())
                {
                    // Don't show if fullscreen app is running
                    return;
                }

                // Reset state
                _viewModel.SearchQuery = string.Empty;
                _viewModel.SearchResults.Clear();

                // Position on current monitor (where mouse is)
                MonitorHelper.CenterWindowOnCurrentMonitor(this);

                // Show and focus
                Show();
                Activate();
                SearchBox.Focus();
                SearchBox.SelectAll();
            });
        }

        public void ShowWindowFromTray()
        {
            ShowWindow();
        }

        private void HideWindow()
        {
            Hide();

            // Clear search state to free memory
            _viewModel.SearchQuery = string.Empty;
            _viewModel.SearchResults.Clear();

            // Clear file indices from all providers when entering background mode
            foreach (var provider in _viewModel.SearchProviders)
            {
                if (provider is FileSearchProvider fileProvider)
                    fileProvider.ClearIndex();
                
                if (provider is ApplicationSearchProvider appProvider)
                    appProvider.ClearIndex();
            }

            // Clear icon cache to free memory when backgrounded
            IconExtractor.ClearCache();

            // Trigger garbage collection after a slight delay to allow resources to be released
            // Use optimized collection to minimize impact on background thread
            Task.Delay(100).ContinueWith(_ => 
            {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, false);
                GC.WaitForPendingFinalizers();
                GC.Collect();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void Window_Deactivated(object sender, EventArgs e)
        {
            // Hide when focus is lost
            HideWindow();
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                HideWindow();
                e.Handled = true;
            }
        }

        private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Down:
                    _viewModel.MoveDownCommand.Execute(null);
                    e.Handled = true;
                    break;

                case Key.Up:
                    _viewModel.MoveUpCommand.Execute(null);
                    e.Handled = true;
                    break;

                case Key.Enter:
                    _viewModel.ExecuteCommand.Execute(null);
                    HideWindow();
                    e.Handled = true;
                    break;
            }
        }

        public void UpdateSettings()
        {
            _settings = AppSettings.Load();
            _hotKeyManager.UpdateSettings(_settings);
            
            // Apply theme if it has changed
            CmdPulse.Themes.ThemeManager.ApplyTheme(_settings.Theme);
        }

        protected override void OnClosed(EventArgs e)
        {
            _isClosingForReal = true;

            // Unsubscribe from events before cleanup
            _hotKeyManager.HotKeyPressed -= ShowWindow;
            Loaded -= MainWindow_Loaded;
            ContentRendered -= MainWindow_ContentRendered;
            Deactivated -= Window_Deactivated;

            // Clear file index on close if enabled in settings
            if (App.Settings.ClearIndexOnClose)
            {
                // Find and clear FileSearchProvider if it exists
                if (_viewModel.SearchProviders is List<ISearchProvider> providers)
                {
                    var fileProvider = providers.OfType<FileSearchProvider>().FirstOrDefault();
                    fileProvider?.ClearIndex();
                }
            }

            // Clear all remaining memory
            _viewModel?.SearchResults.Clear();
            IconExtractor.ClearCache();

            // Properly dispose resources
            _hotKeyManager?.Dispose();
            (_viewModel as IDisposable)?.Dispose();

            base.OnClosed(e);
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);

            // Alternative: Register hotkey here if Loaded doesn't work
            if (!_isInitialized)
            {
                try
                {
                    var helper = new WindowInteropHelper(this);
                    if (helper.Handle != IntPtr.Zero)
                    {
                        _hotKeyManager.Register(helper.Handle);
                        _isInitialized = true;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Failed to register hotkey Alt+Space.\n\nError: {ex.Message}",
                        "Hotkey Registration Failed", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }
    }
}