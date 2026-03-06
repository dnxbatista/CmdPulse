using System.IO;
using System.Text.Json;

namespace CmdPulse.Settings;

public class AppSettings
{
    private bool _launchAtStartup;

    public bool LaunchAtStartup
    {
        get => _launchAtStartup;
        set
        {
            _launchAtStartup = value;
            // Update Windows registry when setting changes
            StartupManager.SetLaunchAtStartup(value);
        }
    }

    public bool EnableCommandSearch { get; set; } = true;
    public bool EnableAppSearch { get; set; } = true;
    public bool EnableWebSearch { get; set; } = true;
    public bool EnableFolderSearch { get; set; } = true;
    public bool EnableCalculator { get; set; } = true;
    public bool EnableFileSearch { get; set; } = false; // Default to OFF for better memory
    public int MaxSearchResults { get; set; } = 8; // Reduced from 10
    public int WindowOpacity { get; set; } = 90; // 0-100
    public bool ShowNotifications { get; set; } = false; // Default to OFF
    public bool IndexOnStartup { get; set; } = false; // Keep OFF for memory savings
    public int IndexRefreshIntervalMinutes { get; set; } = 60;
    public string Theme { get; set; } = "Dark"; // Dark, Light
    public bool ClearIndexOnClose { get; set; } = true;
    public bool DisableInFullscreen { get; set; } = true; // Don't show launcher when fullscreen app is running

    private const string SettingsFile = "settings.json";

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFile))
            {
                var json = File.ReadAllText(SettingsFile);
                var settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                
                // Sync LaunchAtStartup with registry
                settings._launchAtStartup = StartupManager.IsLaunchAtStartupEnabled();
                
                return settings;
            }
        }
        catch
        {
            // Return default settings if load fails
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            var options = new JsonSerializerOptions 
            { 
                WriteIndented = true,
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.Never
            };
            var json = JsonSerializer.Serialize(this, options);
            File.WriteAllText(SettingsFile, json);
        }
        catch
        {
            // Silently fail - app continues with current settings
        }
    }
}
