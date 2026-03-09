using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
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
        private IntPtr _hwnd;

        // DWM Backdrop constants for Windows 11 Mica effect
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BACKDROP_TYPE = 38;
        private const int DWMWA_CAPTION_COLOR = 35;
        private const int DWMWA_SHADOW = 2; // Disable shadow
        private const int CORNER_ROUND = 2;
        private const int BACKDROP_MICA = 2;
        private const int BACKDROP_ACRYLIC = 3;

        [DllImport("dwmapi.dll", PreserveSig = false)]
        private static extern void DwmSetWindowAttributeInt(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("dwmapi.dll", PreserveSig = false)]
        private static extern void DwmSetWindowAttributeUint(IntPtr hwnd, int attr, ref uint attrValue, int attrSize);

        [DllImport("user32.dll")]
        private static extern int SetWindowCompositeAttribute(IntPtr hwnd, ref WindowCompositeAttributeData data);

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositeAttributeData
        {
            public int Attribute;
            public IntPtr Data;
            public int Size;
        }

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
                _hwnd = helper.Handle;
                
                // Apply Windows 11 Mica backdrop effect using DWM
                ApplyMicaBackdrop();
                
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

        private void ApplyMicaBackdrop()
        {
            try
            {
                // Enable immersive dark mode
                int darkMode = 1;
                DwmSetWindowAttributeInt(_hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));

                // Apply Mica backdrop (Windows 11 Build 22000+)
                try
                {
                    int backdrop = BACKDROP_MICA;
                    DwmSetWindowAttributeInt(_hwnd, DWMWA_BACKDROP_TYPE, ref backdrop, sizeof(int));
                }
                catch
                {
                    // Fallback to Acrylic if Mica fails
                    int backdrop = BACKDROP_ACRYLIC;
                    try
                    {
                        DwmSetWindowAttributeInt(_hwnd, DWMWA_BACKDROP_TYPE, ref backdrop, sizeof(int));
                    }
                    catch
                    {
                        // If both fail, the app will still work with transparency
                    }
                }

                // Apply rounded corners
                int cornerType = CORNER_ROUND;
                DwmSetWindowAttributeInt(_hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerType, sizeof(int));

                // Disable window shadow for clean appearance
                try
                {
                    int disableShadow = 0;
                    DwmSetWindowAttributeInt(_hwnd, DWMWA_SHADOW, ref disableShadow, sizeof(int));
                }
                catch
                {
                    // Shadow disabling is optional
                }

                // Set caption color to transparent dark theme
                uint captionColor = 0xFFFFFFFF; // DWMWA_COLOR_DEFAULT (use system default)
                try
                {
                    DwmSetWindowAttributeUint(_hwnd, DWMWA_CAPTION_COLOR, ref captionColor, sizeof(uint));
                }
                catch
                {
                    // Caption color setting is optional
                }
            }
            catch
            {
                // Gracefully degrade on older Windows versions
            }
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