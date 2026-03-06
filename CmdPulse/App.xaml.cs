using System.Windows;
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

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Load settings early
            Settings = AppSettings.Load();

            // Apply dark theme
            ThemeManager.ApplyTheme(ThemeManager.Theme.Dark);

            // Handle window opacity in MainWindow
            if (MainWindow is MainWindow mainWindow)
            {
                mainWindow.Opacity = Settings.WindowOpacity / 100.0;
            }

            // Create system tray icon
            InitializeSystemTray();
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
                var settingsWindow = new SettingsWindow();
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
                // This will be handled by FileSearchProvider.ClearIndex() if it's created
            }

            // Dispose system tray icon
            _notifyIcon?.Dispose();

            base.OnExit(e);
        }
    }
}
