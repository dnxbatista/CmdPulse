using System.Windows;
using CmdPulse.Settings;
using CmdPulse.Themes;

namespace CmdPulse
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        public static AppSettings Settings { get; private set; } = null!;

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
        }

        protected override void OnExit(ExitEventArgs e)
        {
            // Clear index on close if enabled
            if (Settings.ClearIndexOnClose)
            {
                // Clear file index to free memory
                // This will be handled by FileSearchProvider.ClearIndex() if it's created
            }

            base.OnExit(e);
        }
    }
}
