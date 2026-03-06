using System.Windows;

namespace CmdPulse.Themes;

/// <summary>
/// Manages theme switching (currently only Dark theme, but extensible)
/// </summary>
public static class ThemeManager
{
    public enum Theme
    {
        Dark,
        // Light, // Future implementation
    }

    public static void ApplyTheme(Theme theme)
    {
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        dictionaries.Clear();

        var themeUri = theme switch
        {
            Theme.Dark => new Uri("Themes/DarkTheme.xaml", UriKind.Relative),
            _ => new Uri("Themes/DarkTheme.xaml", UriKind.Relative)
        };

        dictionaries.Add(new ResourceDictionary { Source = themeUri });
    }
}
