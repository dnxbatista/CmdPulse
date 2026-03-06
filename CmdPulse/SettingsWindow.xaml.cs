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

    private void SaveAndClose(object sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel vm)
        {
            vm.SaveSettingsCommand.Execute(null);
            
            // Small delay to ensure theme is applied before closing
            Task.Delay(200).ContinueWith(_ => 
            {
                Dispatcher.Invoke(() => Close());
            });
        }
        else
        {
            Close();
        }
    }
}
