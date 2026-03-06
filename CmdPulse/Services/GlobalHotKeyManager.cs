using System.Runtime.InteropServices;
using System.Windows.Interop;
using CmdPulse.Settings;

namespace CmdPulse.Services;

/// <summary>
/// Manages global hotkey registration (Alt + Space)
/// </summary>
public class GlobalHotKeyManager : IDisposable
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private const int HOTKEY_ID = 9000;
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_NOREPEAT = 0x4000;
    private const uint VK_SPACE = 0x20;
    private const int WM_HOTKEY = 0x0312;

    private IntPtr _windowHandle;
    private HwndSource? _source;
    private bool _isRegistered = false;
    private AppSettings _settings;

    public event Action? HotKeyPressed;

    public GlobalHotKeyManager()
    {
        _settings = AppSettings.Load();
    }

    public void UpdateSettings(AppSettings settings)
    {
        _settings = settings;
    }

    public void Register(IntPtr windowHandle)
    {
        if (_isRegistered)
            return;

        _windowHandle = windowHandle;

        if (_windowHandle == IntPtr.Zero)
        {
            throw new InvalidOperationException("Invalid window handle");
        }

        // Try to register with MOD_NOREPEAT to prevent multiple fires
        if (!RegisterHotKey(_windowHandle, HOTKEY_ID, MOD_ALT | MOD_NOREPEAT, VK_SPACE))
        {
            // Fallback without MOD_NOREPEAT for older Windows versions
            if (!RegisterHotKey(_windowHandle, HOTKEY_ID, MOD_ALT, VK_SPACE))
            {
                int error = Marshal.GetLastWin32Error();
                throw new InvalidOperationException($"Failed to register hotkey Alt+Space. Error code: {error}. " +
                    "The hotkey might already be in use by another application.");
            }
        }

        _source = HwndSource.FromHwnd(_windowHandle);
        if (_source != null)
        {
            _source.AddHook(HwndHook);
            _isRegistered = true;
        }
        else
        {
            UnregisterHotKey(_windowHandle, HOTKEY_ID);
            throw new InvalidOperationException("Failed to get window source");
        }
    }

    private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
        {
            // Check if we should suppress hotkey in fullscreen apps
            if (_settings.DisableInFullscreen && FullscreenDetector.IsFullscreenApplicationRunning())
            {
                // Don't trigger the hotkey when a fullscreen app is running
                handled = true;
                return IntPtr.Zero;
            }

            HotKeyPressed?.Invoke();
            handled = true;
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_isRegistered)
        {
            _source?.RemoveHook(HwndHook);
            _source?.Dispose();
            
            if (_windowHandle != IntPtr.Zero)
            {
                UnregisterHotKey(_windowHandle, HOTKEY_ID);
            }
            _isRegistered = false;
            _source = null;
            _windowHandle = IntPtr.Zero;
        }
    }
}
