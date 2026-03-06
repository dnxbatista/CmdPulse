using System.Windows;
using CmdPulse.ViewModels;
using CmdPulse.Themes;
using System.Threading.Tasks;

namespace CmdPulse;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        DataContext = new SettingsViewModel();
    }

    private async void SaveAndClose(object sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel vm)
        {
            vm.SaveSettingsCommand.Execute(null);
            
            // Small delay to ensure theme is applied before closing
            await Task.Delay(100);  // Reduced from 200
            Close();
        }
        else
        {
            Close();
        }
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
