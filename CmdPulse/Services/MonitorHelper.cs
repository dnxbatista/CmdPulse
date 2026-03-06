using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Diagnostics;

namespace CmdPulse.Services;

/// <summary>
/// Helper for multi-monitor positioning
/// </summary>
public static class MonitorHelper
{
    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

    private const uint MONITOR_DEFAULTTONEAREST = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MONITORINFOEX
    {
        public uint Size;
        public RECT Monitor;
        public RECT WorkArea;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
    }

    /// <summary>
    /// Centers a window on the monitor where the cursor is located
    /// </summary>
    public static void CenterWindowOnCurrentMonitor(Window window)
    {
        try
        {
            // Get DPI scale factor for this window
            var source = PresentationSource.FromVisual(window);
            double dpiScaleX = 1.0;
            double dpiScaleY = 1.0;

            if (source?.CompositionTarget != null)
            {
                dpiScaleX = source.CompositionTarget.TransformToDevice.M11;
                dpiScaleY = source.CompositionTarget.TransformToDevice.M22;
            }

            Debug.WriteLine($"DPI Scale: {dpiScaleX}x, {dpiScaleY}y");

            // Get cursor position
            if (!GetCursorPos(out POINT cursorPos))
            {
                CenterOnScreen(window);
                return;
            }

            Debug.WriteLine($"Cursor: {cursorPos.X}, {cursorPos.Y}");

            // Get monitor from cursor position
            IntPtr hMonitor = MonitorFromPoint(cursorPos, MONITOR_DEFAULTTONEAREST);
            if (hMonitor == IntPtr.Zero)
            {
                CenterOnScreen(window);
                return;
            }

            // Get monitor info
            MONITORINFOEX monitorInfo = new MONITORINFOEX();
            monitorInfo.Size = (uint)Marshal.SizeOf(typeof(MONITORINFOEX));

            if (!GetMonitorInfo(hMonitor, ref monitorInfo))
            {
                CenterOnScreen(window);
                return;
            }

            // Get work area (screen minus taskbar) - these are in PHYSICAL pixels
            var workArea = monitorInfo.WorkArea;
            int physicalLeft = workArea.Left;
            int physicalTop = workArea.Top;
            int physicalWidth = workArea.Right - workArea.Left;
            int physicalHeight = workArea.Bottom - workArea.Top;

            Debug.WriteLine($"Physical Monitor: {physicalLeft},{physicalTop} {physicalWidth}x{physicalHeight}");

            // Convert physical pixels to WPF device-independent pixels (DIPs)
            double screenLeft = physicalLeft / dpiScaleX;
            double screenTop = physicalTop / dpiScaleY;
            double screenWidth = physicalWidth / dpiScaleX;
            double screenHeight = physicalHeight / dpiScaleY;

            Debug.WriteLine($"Logical Monitor: {screenLeft},{screenTop} {screenWidth}x{screenHeight}");

            // Get window dimensions (already in DIPs)
            double windowWidth = window.Width;
            double windowHeight = window.Height;

            // Calculate centered position
            double centerLeft = screenLeft + (screenWidth - windowWidth) / 2.0;
            double centerTop = screenTop + (screenHeight - windowHeight) / 2.0;

            // Set position (WPF expects DIPs)
            window.Left = centerLeft;
            window.Top = centerTop;

            Debug.WriteLine($"Window: {windowWidth}x{windowHeight}");
            Debug.WriteLine($"Position: {centerLeft}, {centerTop}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error centering window: {ex.Message}");
            CenterOnScreen(window);
        }
    }

    private static void CenterOnScreen(Window window)
    {
        // Fallback: use WPF's built-in centering on primary monitor
        var screenWidth = SystemParameters.PrimaryScreenWidth;
        var screenHeight = SystemParameters.PrimaryScreenHeight;
        window.Left = (screenWidth - window.Width) / 2;
        window.Top = (screenHeight - window.Height) / 2;
    }
}
