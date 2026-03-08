using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Wpf.Ui.Controls;

namespace CmdPulse.Services;

internal static class FluentIconFactory
{
    private static readonly Dictionary<string, ImageSource> _cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object _lock = new();

    public static ImageSource Create(string symbolName, int size = 20)
    {
        var cacheKey = $"{symbolName}:{size}";

        lock (_lock)
        {
            if (_cache.TryGetValue(cacheKey, out var icon))
                return icon;
        }

        var parsed = Enum.TryParse(symbolName, true, out SymbolRegular symbol);
        if (!parsed)
        {
            symbol = SymbolRegular.Search24;
        }

        // Render at higher resolution to avoid pixelation when scaled in the UI
        var renderSize = Math.Max(size * 2, 48);

        var symbolIcon = new SymbolIcon
        {
            Symbol = symbol,
            FontSize = renderSize,
            Width = renderSize,
            Height = renderSize,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            SnapsToDevicePixels = true
        };

        var container = new Grid
        {
            Width = renderSize,
            Height = renderSize,
            Background = Brushes.Transparent,
            SnapsToDevicePixels = true
        };
        container.Children.Add(symbolIcon);

        container.Measure(new Size(renderSize, renderSize));
        container.Arrange(new Rect(0, 0, renderSize, renderSize));
        container.UpdateLayout();

        var bitmap = new RenderTargetBitmap(renderSize, renderSize, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(container);
        bitmap.Freeze();

        lock (_lock)
        {
            _cache[cacheKey] = bitmap;
        }

        return bitmap;
    }
}