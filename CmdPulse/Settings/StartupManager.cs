using Microsoft.Win32;

namespace CmdPulse.Settings;

public static class StartupManager
{
    private const string StartupRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "CmdPulse";

    /// <summary>
    /// Set whether the app should launch at Windows startup
    /// </summary>
    public static void SetLaunchAtStartup(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRegistryPath, writable: true);
            if (key == null) return;

            if (enabled)
            {
                // Add app to startup
                var appPath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                key.SetValue(AppName, appPath);
            }
            else
            {
                // Remove app from startup
                key.DeleteValue(AppName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // Silently fail - user might not have permissions
        }
    }

    /// <summary>
    /// Check if the app is set to launch at startup
    /// </summary>
    public static bool IsLaunchAtStartupEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRegistryPath);
            if (key == null) return false;

            return key.GetValue(AppName) != null;
        }
        catch
        {
            return false;
        }
    }
}
