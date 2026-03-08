using System.Windows;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using CmdPulse.ViewModels;
using CmdPulse.Themes;
using System.Threading.Tasks;

namespace CmdPulse;

public partial class SettingsWindow : Window
{
    private static SettingsWindow? _instance;
    private const int GWL_STYLE = -16;
    private const int WS_SYSMENU = 0x80000;
    
    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    
    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    public static void ShowSettings(Window owner)
    {
        if (_instance != null)
        {
            _instance.Activate();
            _instance.Focus();
            return;
        }

        _instance = new SettingsWindow
        {
            Owner = owner
        };
        _instance.Closed += (s, e) => _instance = null;
        _instance.ShowDialog();
    }

    private SettingsWindow()
    {
        InitializeComponent();
        DataContext = new SettingsViewModel();
        
        // Remove system menu (close button will still work via content)
        SourceInitialized += (s, e) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            SetWindowLong(hwnd, GWL_STYLE, GetWindowLong(hwnd, GWL_STYLE) & ~WS_SYSMENU);
        };
    }

    // Prevent window from being moved
    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        
        // Always keep centered
        if (Owner != null)
        {
            Left = Owner.Left + (Owner.Width - Width) / 2;
            Top = Owner.Top + (Owner.Height - Height) / 2;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
    }

    private async void SaveAndClose(object sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel vm)
        {
            vm.SaveSettingsCommand.Execute(null);
            
            // Small delay to ensure theme is applied before closing
            await Task.Delay(100);
            Close();
        }
        else
        {
            Close();
        }
    }
    
    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        // Clean up DataContext to prevent memory leaks
        if (DataContext is IDisposable disposable)
        {
            disposable.Dispose();
        }
        DataContext = null;

        base.OnClosed(e);
    }
}
