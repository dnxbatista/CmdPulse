namespace CmdPulse.Services;

/// <summary>
/// Provides custom system and utility commands (restart, shutdown, cmd, etc.)
/// Modular and easily extensible for adding more commands
/// </summary>
public class CustomCommandProvider : ISearchProvider
{
    private readonly List<CustomCommand> _commands;

    public string Name => "Commands";
    public int Priority => 300; // Highest priority - Commands first

    public CustomCommandProvider()
    {
        _commands = BuildDefaultCommands();
    }

    public bool CanHandle(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return false;
        if (query.Contains('/') || query.Contains('\\')) return false;
        // Don't handle calculations or file paths
        if (query.Any(c => "+-*/%^".Contains(c)) && query.Any(char.IsDigit)) return false;
        return true;
    }

    public Task<IEnumerable<SearchResult>> SearchAsync(string query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            return Task.FromResult(Enumerable.Empty<SearchResult>());

        var q = query.Trim().ToLowerInvariant();

        var matches = _commands
            .Select(c => new { Command = c, Score = Score(c, q) })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Take(5)
            .Select(x => new SearchResult(
                Title: x.Command.Name,
                Subtitle: x.Command.Description,
                Path: x.Command.Name,
                Type: SearchResultType.Command,
                ExecuteAction: x.Command.Execute,
                Icon: CreateCommandIcon(x.Command)
            ));

        return Task.FromResult(matches);
    }

    private static int Score(CustomCommand cmd, string q)
    {
        var name = cmd.NameLower;
        int score = 0;

        if (name == q) score += 10000;
        if (name.StartsWith(q)) score += 5000;
        if (name.Contains(q)) score += 2000;

        // Bonus for keywords
        foreach (var keyword in cmd.KeywordsLower)
        {
            if (keyword == q) score += 5000;
            if (keyword.StartsWith(q)) score += 2000;
            if (keyword.Contains(q)) score += 1000;
        }

        return score;
    }

    private static List<CustomCommand> BuildDefaultCommands()
    {
        return new List<CustomCommand>
        {
            // CmdPulse Settings
            new("Settings", "Open CmdPulse settings", new[] { "settings", "preferences", "config", "options" },
                () => OpenSettingsWindow()),

            // CmdPulse Control
            new("Close", "Close CmdPulse", new[] { "close", "exit", "quit" },
                () => CloseApp()),

            // System Commands
            new("Restart", "Restart your computer", new[] { "reboot", "restart", "restart computer" },
                () => ExecuteCommand("shutdown /r /t 30")),

            new("Shutdown", "Turn off your computer", new[] { "shutdown", "power off", "turn off" },
                () => ExecuteCommand("shutdown /s /t 30")),

            new("Lock", "Lock your computer", new[] { "lock", "lock screen" },
                () => ExecuteCommand("rundll32.exe user32.dll,LockWorkStation")),

            new("Sleep", "Put computer to sleep", new[] { "sleep", "hibernate", "standby" },
                () => ExecuteCommand("rundll32.exe powrprof.dll,SetSuspendState 0,1,0")),

            new("Cancel Shutdown", "Cancel pending shutdown", new[] { "cancel", "abort" },
                () => ExecuteCommand("shutdown /a")),

            // Developer Tools
            new("Command Prompt", "Open command prompt", new[] { "cmd", "command", "terminal", "cmd.exe" },
                () => ExecuteCommand("cmd.exe")),

            new("PowerShell", "Open PowerShell", new[] { "powershell", "posh", "ps" },
                () => ExecuteCommand("powershell.exe")),

            new("Task Manager", "Open task manager", new[] { "task manager", "tasks", "processes" },
                () => ExecuteCommand("taskmgr.exe")),

            // System Utilities
            new("Settings", "Open Windows Settings", new[] { "settings", "preferences", "system" },
                () => ExecuteCommand("ms-settings:")),

            new("Device Manager", "Open device manager", new[] { "device", "devices", "hardware" },
                () => ExecuteCommand("devmgmt.msc")),

            new("Disk Cleanup", "Open disk cleanup", new[] { "cleanup", "disk", "storage" },
                () => ExecuteCommand("cleanmgr")),

            new("Services", "Open Windows Services", new[] { "services", "service" },
                () => ExecuteCommand("services.msc")),

            new("Registry Editor", "Open Windows Registry", new[] { "registry", "regedit" },
                () => ExecuteCommand("regedit.exe")),

            new("Event Viewer", "Open Event Viewer", new[] { "events", "logs", "event" },
                () => ExecuteCommand("eventvwr.exe")),

            new("Resource Monitor", "Open Resource Monitor", new[] { "resources", "monitor", "performance" },
                () => ExecuteCommand("resmon.exe")),

            new("System Information", "View system info", new[] { "sysinfo", "system", "info" },
                () => ExecuteCommand("msinfo32.exe")),

            // Network
            new("Network Settings", "Open network settings", new[] { "network", "wifi", "internet" },
                () => ExecuteCommand("ms-settings:network")),

            new("WiFi", "Open WiFi settings", new[] { "wifi", "wireless" },
                () => ExecuteCommand("ms-settings:network-wifi")),

            // Other
            new("Calculator", "Open Windows Calculator", new[] { "calc", "calculator", "math" },
                () => ExecuteCommand("calc.exe")),

            new("Notepad", "Open Notepad", new[] { "notepad", "text", "editor" },
                () => ExecuteCommand("notepad.exe")),

            new("Disk Management", "Open Disk Management", new[] { "disks", "partitions" },
                () => ExecuteCommand("diskmgmt.msc")),
        };
    }

    private static void ExecuteCommand(string command)
    {
        try
        {
            // For direct executable launches (cmd.exe, powershell.exe, calc.exe, etc.)
            if (command.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = command,
                    CreateNoWindow = false,
                    UseShellExecute = true
                });
            }
            else
            {
                // For system commands, run through cmd with /k to keep window open
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/k {command}",
                    CreateNoWindow = false,
                    UseShellExecute = true
                });
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Command execution failed: {ex.Message}");
        }
    }

    private static void OpenSettingsWindow()
    {
        var settingsWindow = new SettingsWindow();
        settingsWindow.ShowDialog();
    }

    private static void CloseApp()
    {
        System.Windows.Application.Current.Shutdown();
    }

    private static System.Windows.Media.ImageSource CreateCommandIcon(CustomCommand cmd)
    {
        // Create a simple command icon (terminal/console style)
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
            20, 20, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        var visual = new System.Windows.Media.DrawingVisual();

        using (var context = visual.RenderOpen())
        {
            // Background - teal/cyan for commands
            context.DrawRectangle(
                new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 153, 153)),
                null,
                new System.Windows.Rect(1, 1, 18, 18));

            // Terminal cursor symbol
            var pen = new System.Windows.Media.Pen(System.Windows.Media.Brushes.White, 1.2);
            context.DrawLine(pen, new System.Windows.Point(5, 10), new System.Windows.Point(10, 10));
            context.DrawLine(pen, new System.Windows.Point(10, 8), new System.Windows.Point(10, 12));
        }

        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>
    /// Add a custom command to the provider
    /// </summary>
    public void AddCommand(CustomCommand command)
    {
        if (!_commands.Any(c => c.NameLower == command.NameLower))
        {
            _commands.Add(command);
        }
    }

    /// <summary>
    /// Remove a command by name
    /// </summary>
    public void RemoveCommand(string commandName)
    {
        _commands.RemoveAll(c => c.NameLower == commandName.ToLowerInvariant());
    }

    /// <summary>
    /// Clear all commands (for testing)
    /// </summary>
    public void ClearCommands()
    {
        _commands.Clear();
    }

    /// <summary>
    /// Get all available commands
    /// </summary>
    public IReadOnlyList<CustomCommand> GetAllCommands() => _commands.AsReadOnly();
}

/// <summary>
/// Represents a custom command
/// </summary>
public sealed record CustomCommand(
    string Name,
    string Description,
    string[] Keywords,
    Action Execute)
{
    public string NameLower { get; } = Name.ToLowerInvariant();
    public string[] KeywordsLower { get; } = Keywords.Select(k => k.ToLowerInvariant()).ToArray();
}
