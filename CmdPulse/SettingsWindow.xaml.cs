using System.Windows;
using CmdPulse.ViewModels;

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
        }
        Close();
    }
}
