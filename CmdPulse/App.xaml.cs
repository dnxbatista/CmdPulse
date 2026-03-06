using System.Windows;
using System.Runtime.InteropServices;
using System.Threading;
using CmdPulse.Services;
using CmdPulse.Settings;
using CmdPulse.Themes;
using Hardcodet.Wpf.TaskbarNotification;

namespace CmdPulse
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        public static AppSettings Settings { get; private set; } = null!;
        private TaskbarIcon? _notifyIcon;
        private Mutex? _mutex;
        private const string MutexName = "CmdPulse_SingleInstance";

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr FindWindow(string? lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool SetForeground(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        private const int SW_SHOW = 5;
        private const int SW_RESTORE = 9;

        protected override void OnStartup(StartupEventArgs e)
        {
            // Check for existing instance
            _mutex = new Mutex(true, MutexName, out bool isNewInstance);
            
            if (!isNewInstance)
            {
                // Another instance is already running, activate it and exit
                ActivateExistingInstance();
                Shutdown();
                return;
            }

            base.OnStartup(e);

            // Optimize for low memory mode
            System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.Interactive;

            // Load settings early
            Settings = AppSettings.Load();

            // Apply theme from settings
            ThemeManager.ApplyTheme(Settings.Theme);

            // Handle window opacity in MainWindow
            if (MainWindow is MainWindow mainWindow)
            {
                mainWindow.Opacity = Settings.WindowOpacity / 100.0;
            }

            // Create system tray icon lazily - defer to reduce startup memory
            Dispatcher.InvokeAsync(() => InitializeSystemTray(), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        private void ActivateExistingInstance()
        {
            IntPtr existingWindow = FindWindow(null, "CmdPulse");
            if (existingWindow != IntPtr.Zero)
            {
                ShowWindow(existingWindow, SW_RESTORE);
                SetForeground(existingWindow);
            }
        }

        private void InitializeSystemTray()
        {
            _notifyIcon = new TaskbarIcon
            {
                Icon = new System.Drawing.Icon(Application.GetResourceStream(new Uri("pack://application:,,,/Assets/logo.ico"))?.Stream ?? throw new InvalidOperationException("Icon not found")),
                ToolTipText = "CmdPulse - Press Alt+Space to open"
            };

            // Create context menu
            var contextMenu = new System.Windows.Controls.ContextMenu();
            
            var showItem = new System.Windows.Controls.MenuItem { Header = "Show CmdPulse" };
            showItem.Click += (s, e) =>
            {
                if (MainWindow is MainWindow mainWindow)
                {
                    mainWindow.ShowWindowFromTray();
                }
            };
            contextMenu.Items.Add(showItem);

            var settingsItem = new System.Windows.Controls.MenuItem { Header = "Settings" };
            settingsItem.Click += (s, e) =>
            {
                var settingsWindow = new SettingsWindow
                {
                    Owner = MainWindow
                };
                settingsWindow.ShowDialog();
            };
            contextMenu.Items.Add(settingsItem);

            contextMenu.Items.Add(new System.Windows.Controls.Separator());

            var exitItem = new System.Windows.Controls.MenuItem { Header = "Exit" };
            exitItem.Click += (s, e) =>
            {
                _notifyIcon?.Dispose();
                Shutdown();
            };
            contextMenu.Items.Add(exitItem);

            _notifyIcon.ContextMenu = contextMenu;

            // Double-click to show window
            _notifyIcon.TrayLeftMouseDown += (s, e) =>
            {
                if (MainWindow is MainWindow mainWindow)
                {
                    mainWindow.ShowWindowFromTray();
                }
            };
        }

        protected override void OnExit(ExitEventArgs e)
        {
            // Clear file index on close if enabled
            if (Settings.ClearIndexOnClose)
            {
                // This will be handled by providers in MainWindow.OnClosed
            }

            // Dispose system tray icon
            _notifyIcon?.Dispose();

            // Release the mutex
            _mutex?.ReleaseMutex();
            _mutex?.Dispose();

            base.OnExit(e);
        }
    }
}
