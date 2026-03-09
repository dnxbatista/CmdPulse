using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using CmdPulse.Services;
using CmdPulse.ViewModels;
using CmdPulse.Settings;
using System.Runtime.InteropServices;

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

        // DWM Backdrop constants for Windows 11 Mica effect
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BACKDROP_TYPE = 38;
        private const int DWM_BLURBEHIND_ENABLED = 1;
        private const int CORNER_ROUND = 2;
        private const int BACKDROP_MICA = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct DWM_BLURBEHIND
        {
            public int dwFlags;
            public bool fEnable;
            public IntPtr hRgnBlur;
            public bool fTransitionOnMaximized;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("dwmapi.dll")]
        private static extern int DwmEnableBlurBehindWindow(IntPtr hWnd, ref DWM_BLURBEHIND pBlurBehind);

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
                
                // Apply Windows 11 Mica backdrop effect using DWM
                try
                {
                    int trueValue = 1;
                    DwmSetWindowAttribute(helper.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref trueValue, sizeof(int));
                    
                    // Apply Mica backdrop (Windows 11 only)
                    int backdropType = BACKDROP_MICA;
                    DwmSetWindowAttribute(helper.Handle, DWMWA_BACKDROP_TYPE, ref backdropType, sizeof(int));
                    
                    // Use rounded corners
                    int cornerType = CORNER_ROUND;
                    DwmSetWindowAttribute(helper.Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerType, sizeof(int));
                }
                catch
                {
                    // Fallback for older Windows versions - the app will still work
                }
                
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
                
                // Clear results using optimized method
                _viewModel.ClearResults();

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

            // Clear search state and release resources immediately
            _viewModel.SearchQuery = string.Empty;
            _viewModel.ClearResults();

            // Clear indices and caches asynchronously to avoid UI lag
            Task.Run(() =>
            {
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

                // Single optimized GC collection for background mode
                GC.Collect(2, GCCollectionMode.Optimized, false);
                GC.WaitForPendingFinalizers();
            });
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

        private void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            SettingsWindow.ShowSettings(this);
            
            // Reload settings after settings window closes
            UpdateSettings();
        }

        public void UpdateSettings()
        {
            _settings = AppSettings.Load();
            _hotKeyManager.UpdateSettings(_settings);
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
                if (_viewModel.SearchProviders is IReadOnlyList<ISearchProvider> providers)
                {
                    var fileProvider = providers.OfType<FileSearchProvider>().FirstOrDefault();
                    fileProvider?.ClearIndex();
                    
                    var appProvider = providers.OfType<ApplicationSearchProvider>().FirstOrDefault();
                    appProvider?.ClearIndex();
                }
            }

            // Dispose ViewModel
            _viewModel?.Dispose();
            
            // Dispose hotkey manager
            _hotKeyManager?.Dispose();

            base.OnClosed(e);
        }
    }
}