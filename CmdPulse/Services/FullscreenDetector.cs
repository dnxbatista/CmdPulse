using System.Runtime.InteropServices;
using System.Text;

namespace CmdPulse.Services;

/// <summary>
/// Detects if a fullscreen application is currently running
/// </summary>
public static class FullscreenDetector
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    private const int GWL_STYLE = -16;
    private const int GWL_EXSTYLE = -20;
    private const uint WS_BORDER = 0x00800000;
    private const uint WS_CAPTION = 0x00C00000;
    private const uint WS_THICKFRAME = 0x00040000;
    private const uint WS_EX_TOPMOST = 0x00000008;
    private const uint WS_EX_TOOLWINDOW = 0x00000080;
    private const uint MONITOR_DEFAULTTONEAREST = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public uint Size;
        public RECT Monitor;
        public RECT WorkArea;
        public uint Flags;
    }

    /// <summary>
    /// Checks if a fullscreen application is currently running
    /// </summary>
    public static bool IsFullscreenApplicationRunning()
    {
        try
        {
            IntPtr foregroundWindow = GetForegroundWindow();

            if (foregroundWindow == IntPtr.Zero)
                return false;

            // Check if it's the desktop/shell window
            IntPtr shellWindow = GetShellWindow();
            if (foregroundWindow == shellWindow)
                return false;

            // Check if window is visible
            if (!IsWindowVisible(foregroundWindow))
                return false;

            // Get the window class name to exclude certain system windows
            StringBuilder className = new StringBuilder(256);
            GetClassName(foregroundWindow, className, className.Capacity);
            string classNameStr = className.ToString();

            // Exclude desktop and taskbar windows
            string[] excludedClasses = new[]
            {
                "Progman",           // Desktop window
                "WorkerW",           // Desktop worker window
                "Shell_TrayWnd",     // Taskbar
                "DV2ControlHost",    // Windows widgets
                "Windows.UI.Core.CoreWindow", // Windows UI elements
                "ApplicationFrameWindow" // Some UWP apps that shouldn't be considered fullscreen
            };

            if (excludedClasses.Any(c => classNameStr.Contains(c, StringComparison.OrdinalIgnoreCase)))
                return false;

            // Get process info early to exclude system processes
            GetWindowThreadProcessId(foregroundWindow, out uint processId);
            var process = System.Diagnostics.Process.GetProcessById((int)processId);
            string processName = process.ProcessName.ToLowerInvariant();

            // Exclude system processes that should never block the launcher
            string[] excludedProcesses = new[]
            {
                "explorer",         // Windows Explorer/Desktop
                "dwm",              // Desktop Window Manager
                "searchhost",       // Windows Search
                "searchapp",        // Windows Search
                "startmenuexperiencehost", // Start Menu
                "shellexperiencehost",     // Shell Experience
                "textinputhost",    // Touch keyboard
                "lockapp",          // Lock screen
                "sihost",           // Shell infrastructure host
                "taskhostw"         // Task Host Window
            };

            if (excludedProcesses.Contains(processName))
                return false;

            // Get window rectangle
            if (!GetWindowRect(foregroundWindow, out RECT windowRect))
                return false;

            // Get monitor info for the window
            IntPtr monitor = MonitorFromWindow(foregroundWindow, MONITOR_DEFAULTTONEAREST);
            MONITORINFO monitorInfo = new MONITORINFO { Size = (uint)Marshal.SizeOf<MONITORINFO>() };

            if (!GetMonitorInfo(monitor, ref monitorInfo))
                return false;

            RECT monitorRect = monitorInfo.Monitor;

            // Check if window covers the entire monitor (with small tolerance for DPI scaling)
            const int tolerance = 5;
            bool coversMonitor = windowRect.Left <= (monitorRect.Left + tolerance) &&
                                windowRect.Top <= (monitorRect.Top + tolerance) &&
                                windowRect.Right >= (monitorRect.Right - tolerance) &&
                                windowRect.Bottom >= (monitorRect.Bottom - tolerance);

            if (!coversMonitor)
                return false;

            // Get window styles
            int style = GetWindowLong(foregroundWindow, GWL_STYLE);
            int exStyle = GetWindowLong(foregroundWindow, GWL_EXSTYLE);

            bool hasBorder = (style & WS_BORDER) != 0;
            bool hasCaption = (style & WS_CAPTION) == WS_CAPTION;
            bool hasThickFrame = (style & WS_THICKFRAME) != 0;
            bool isToolWindow = (exStyle & WS_EX_TOOLWINDOW) != 0;

            // Exclude tool windows (they shouldn't block)
            if (isToolWindow)
                return false;

            // True fullscreen apps have no caption, no border, and no thick frame
            bool isTrueFullscreen = !hasCaption && !hasBorder && !hasThickFrame;

            if (isTrueFullscreen)
            {
                // Additional check: must be a known fullscreen app type
                return IsLikelyFullscreenApp(processName);
            }

            // Some apps go fullscreen but keep minimal window decorations
            // Only consider these as fullscreen if they're in the known list
            if (!hasCaption && IsKnownFullscreenApp(processName))
                return true;

            return false;
        }
        catch
        {
            // If detection fails, err on the side of caution and assume no fullscreen
            return false;
        }
    }

    /// <summary>
    /// Checks if process name matches patterns typical of fullscreen apps
    /// </summary>
    private static bool IsLikelyFullscreenApp(string processName)
    {
        // Games often have these patterns
        if (processName.Contains("game") ||
            processName.Contains("launch") && !processName.Contains("launcher") ||
            processName.EndsWith("64") ||   // Many games end with 64
            processName.EndsWith("dx11") || // DirectX games
            processName.EndsWith("dx12"))
        {
            return true;
        }

        // Media players in fullscreen
        string[] mediaPlayers = new[] { "vlc", "mpv", "mpc", "potplayer", "kmplayer" };
        if (mediaPlayers.Any(mp => processName.Contains(mp)))
            return true;

        // Known fullscreen apps
        return IsKnownFullscreenApp(processName);
    }

    /// <summary>
    /// Checks if the process is a known fullscreen application
    /// </summary>
    private static bool IsKnownFullscreenApp(string processName)
    {
        // List of applications that commonly run fullscreen
        string[] fullscreenApps = new[]
        {
            // Game launchers and clients
            "steam", "steamwebhelper",
            // Media players (when fullscreen)
            "vlc", "mpc-hc", "mpc-hc64", "potplayermini", "potplayermini64", "mpv",
            // Streaming/conferencing in presentation mode
            "zoom", "obs64", "obs32", "obs", "streamlabs",
            // Remote desktop
            "mstsc", "teamviewer", "anydesk",
            // Presentation software
            "powerpnt", "keynote"
        };

        return fullscreenApps.Any(app => processName.Contains(app));
    }

    /// <summary>
    /// Gets the name of the foreground application (for debugging)
    /// </summary>
    public static string GetForegroundApplicationName()
    {
        try
        {
            IntPtr foregroundWindow = GetForegroundWindow();
            if (foregroundWindow == IntPtr.Zero)
                return "None";

            GetWindowThreadProcessId(foregroundWindow, out uint processId);
            var process = System.Diagnostics.Process.GetProcessById((int)processId);
            return process.ProcessName;
        }
        catch
        {
            return "Unknown";
        }
    }
}
