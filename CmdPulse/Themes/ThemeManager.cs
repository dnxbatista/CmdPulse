using System.Windows;
using System.Windows.Media;
using CmdPulse.ViewModels;

namespace CmdPulse.Themes;

/// <summary>
/// Manages theme switching (Dark and Light themes)
/// </summary>
public static class ThemeManager
{
    public enum Theme
    {
        Dark,
        Light,
    }

    public static void ApplyTheme(Theme theme)
    {
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        dictionaries.Clear();

        var themeUri = theme switch
        {
            Theme.Dark => new Uri("Themes/DarkTheme.xaml", UriKind.Relative),
            Theme.Light => new Uri("Themes/LightTheme.xaml", UriKind.Relative),
            _ => new Uri("Themes/DarkTheme.xaml", UriKind.Relative)
        };

        dictionaries.Add(new ResourceDictionary { Source = themeUri });
        
        // Add ComboBox styles
        var comboBoxStylesUri = new Uri("Themes/ComboBoxStyles.xaml", UriKind.Relative);
        var comboBoxDictionary = new ResourceDictionary { Source = comboBoxStylesUri };
        dictionaries.Add(comboBoxDictionary);
        
        // Force refresh of all windows with the new theme
        RefreshAllWindows();
    }

    public static void ApplyTheme(string themeName)
    {
        if (Enum.TryParse<Theme>(themeName, true, out var theme))
        {
            ApplyTheme(theme);
        }
        else
        {
            ApplyTheme(Theme.Dark);
        }
    }

    private static void RefreshAllWindows()
    {
        // Refresh all open windows to apply the new theme
        foreach (Window window in Application.Current.Windows)
        {
            RefreshWindowTree(window);
        }
    }

    private static void RefreshWindowTree(DependencyObject obj)
    {
        if (obj == null)
            return;

        // Refresh all children in the visual tree
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); i++)
        {
            var child = VisualTreeHelper.GetChild(obj, i);
            RefreshWindowTree(child);
        }

        // Force the element to re-evaluate all dynamic resources
        if (obj is FrameworkElement element)
        {
            element.InvalidateProperty(FrameworkElement.StyleProperty);
            element.InvalidateVisual();
        }
    }
}
