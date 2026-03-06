using System.Runtime.InteropServices;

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

    private const int GWL_STYLE = -16;
    private const int GWL_EXSTYLE = -20;
    private const uint WS_BORDER = 0x00800000;
    private const uint WS_CAPTION = 0x00C00000;
    private const uint WS_EX_TOPMOST = 0x00000008;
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

            // Check if window is visible
            if (!IsWindowVisible(foregroundWindow))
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

            // Check if window covers the entire monitor
            bool coversMonitor = windowRect.Left <= monitorRect.Left &&
                                windowRect.Top <= monitorRect.Top &&
                                windowRect.Right >= monitorRect.Right &&
                                windowRect.Bottom >= monitorRect.Bottom;

            if (!coversMonitor)
                return false;

            // Check window style - fullscreen apps typically don't have borders or captions
            int style = GetWindowLong(foregroundWindow, GWL_STYLE);
            bool hasBorder = (style & WS_BORDER) != 0;
            bool hasCaption = (style & WS_CAPTION) == WS_CAPTION;

            // If window covers monitor and has no border/caption, it's likely fullscreen
            if (!hasBorder && !hasCaption)
                return true;

            // Additional check: some fullscreen apps keep borders but are topmost
            int exStyle = GetWindowLong(foregroundWindow, GWL_EXSTYLE);
            bool isTopmost = (exStyle & WS_EX_TOPMOST) != 0;

            // If it covers the monitor and is topmost, consider it fullscreen
            if (isTopmost)
                return true;

            // Check if it's a known fullscreen application by process name
            if (IsKnownFullscreenApp(foregroundWindow))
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
    /// Checks if the foreground window belongs to a known fullscreen application
    /// </summary>
    private static bool IsKnownFullscreenApp(IntPtr hWnd)
    {
        try
        {
            GetWindowThreadProcessId(hWnd, out uint processId);
            var process = System.Diagnostics.Process.GetProcessById((int)processId);
            string processName = process.ProcessName.ToLowerInvariant();

            // List of common fullscreen applications
            string[] fullscreenApps = new[]
            {
                // Games launchers
                "steam", "epicgameslauncher", "battlenet", "origin", "uplay",
                // Media players
                "vlc", "mpc-hc", "mpc-hc64", "potplayermini", "potplayermini64",
                // Video conferencing (when in fullscreen)
                "zoom", "teams", "skype",
                // Browsers in fullscreen mode
                "chrome", "firefox", "msedge", "brave", "opera",
                // Game streaming
                "discord", "obs64", "obs32", "streamlabs obs",
                // Remote desktop
                "mstsc", "teamviewer", "anydesk"
            };

            foreach (string app in fullscreenApps)
            {
                if (processName.Contains(app))
                {
                    // Only return true if window actually covers the screen
                    // This prevents false positives when these apps are windowed
                    return true;
                }
            }

            return false;
        }
        catch
        {
            return false;
        }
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
