using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CmdPulse.Services;

/// <summary>
/// Memory-optimized icon extraction service with weak references
/// </summary>
public static class IconExtractor
{
    // Use WeakReference for better memory management
    private static readonly Dictionary<string, WeakReference<ImageSource>> _iconCache = new();
    private static readonly object _cacheLock = new();

    private static ImageSource? _folderIcon;
    private static ImageSource? _fileIcon;

    // Reduced cache sizes for minimal memory footprint
    private const int MAX_EXE_CACHE_SIZE = 15;  // Reduced from 30
    private const int MAX_EXTENSION_CACHE_SIZE = 10;  // Reduced from 20

    private static bool RequiresPerFileIconCache(string extension)
    {
        return extension is ".exe" or ".lnk";
    }

    [DllImport("shell32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SHGetFileInfo(
        string pszPath,
        uint dwFileAttributes,
        ref SHFILEINFO psfi,
        uint cbFileInfo,
        uint uFlags);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    private const uint SHGFI_ICON = 0x000000100;
    private const uint SHGFI_SMALLICON = 0x000000001;
    private const uint SHGFI_USEFILEATTRIBUTES = 0x000000010;
    private const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;
    private const uint FILE_ATTRIBUTE_DIRECTORY = 0x00000010;

    public static ImageSource GetIcon(string path, bool isDirectory)
    {
        try
        {
            // Use folder icon for directories
            if (isDirectory)
            {
                return _folderIcon ??= CreateFolderIcon();
            }

            var extension = Path.GetExtension(path)?.ToLowerInvariant() ?? string.Empty;

            // For executable/shortcut files, extract and cache per file path
            if (RequiresPerFileIconCache(extension))
            {
                lock (_cacheLock)
                {
                    if (_iconCache.TryGetValue(path, out var weakRef) && weakRef.TryGetTarget(out var cachedIcon))
                        return cachedIcon;
                }

                var icon = ExtractIcon(path, false, false);

                lock (_cacheLock)
                {
                    // Cleanup dead references first
                    CleanupDeadReferences();

                    var perFileIcons = _iconCache.Keys.Count(k => k.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                                                            || k.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase));

                    if (perFileIcons < MAX_EXE_CACHE_SIZE)
                    {
                        _iconCache[path] = new WeakReference<ImageSource>(icon);
                    }
                    else
                    {
                        // Remove oldest entry
                        var firstPerFile = _iconCache.Keys.FirstOrDefault(k => k.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                                                                             || k.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase));
                        if (firstPerFile != null)
                        {
                            _iconCache.Remove(firstPerFile);
                            _iconCache[path] = new WeakReference<ImageSource>(icon);
                        }
                    }
                }

                return icon;
            }

            // For other files, cache by extension
            if (!string.IsNullOrEmpty(extension))
            {
                lock (_cacheLock)
                {
                    if (_iconCache.TryGetValue(extension, out var weakRef) && weakRef.TryGetTarget(out var cachedIcon))
                        return cachedIcon;
                }

                var icon = ExtractIcon(path, false, true);

                lock (_cacheLock)
                {
                    CleanupDeadReferences();
                    
                    var extensionIcons = _iconCache.Keys.Where(k => k.StartsWith('.')).Count();

                    if (extensionIcons < MAX_EXTENSION_CACHE_SIZE)
                    {
                        _iconCache[extension] = new WeakReference<ImageSource>(icon);
                    }
                }

                return icon;
            }

            return _fileIcon ??= CreateDefaultFileIcon();
        }
        catch
        {
            return _fileIcon ??= CreateDefaultFileIcon();
        }
    }

    private static void CleanupDeadReferences()
    {
        var deadKeys = _iconCache.Where(kvp => !kvp.Value.TryGetTarget(out _)).Select(kvp => kvp.Key).ToList();
        foreach (var key in deadKeys)
        {
            _iconCache.Remove(key);
        }
    }

    private static ImageSource ExtractIcon(string path, bool isDirectory, bool useFileAttributes)
    {
        SHFILEINFO shinfo = new SHFILEINFO();
        uint flags = SHGFI_ICON | SHGFI_SMALLICON;
        uint attributes = isDirectory ? FILE_ATTRIBUTE_DIRECTORY : FILE_ATTRIBUTE_NORMAL;

        if (useFileAttributes)
        {
            flags |= SHGFI_USEFILEATTRIBUTES;
        }

        IntPtr hImgSmall = SHGetFileInfo(path, attributes, ref shinfo, (uint)Marshal.SizeOf(shinfo), flags);

        if (hImgSmall != IntPtr.Zero && shinfo.hIcon != IntPtr.Zero)
        {
            try
            {
                Icon icon = Icon.FromHandle(shinfo.hIcon);
                
                // Use lower DPI (72 instead of 96) to save memory
                ImageSource imageSource = Imaging.CreateBitmapSourceFromHIcon(
                    icon.Handle,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromWidthAndHeight(16, 16)); // Fixed size for consistency

                imageSource.Freeze();

                DestroyIcon(shinfo.hIcon);
                icon.Dispose();

                return imageSource;
            }
            catch
            {
                if (shinfo.hIcon != IntPtr.Zero)
                    DestroyIcon(shinfo.hIcon);
            }
        }

        return CreateDefaultFileIcon();
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private static ImageSource CreateFolderIcon()
    {
        // Use smaller bitmap for memory efficiency
        var bitmap = new RenderTargetBitmap(16, 16, 72, 72, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();

        using (var context = visual.RenderOpen())
        {
            var scale = 16.0 / 24.0;
            
            var brush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(100, 181, 246));
            var pen = new System.Windows.Media.Pen(
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 122, 204)), 0.8);

            var folderGeometry = new StreamGeometry();
            using (var ctx = folderGeometry.Open())
            {
                ctx.BeginFigure(new System.Windows.Point(2 * scale, 11 * scale), true, false);
                ctx.LineTo(new System.Windows.Point(2 * scale, 4.6 * scale), true, false);
                ctx.LineTo(new System.Windows.Point(8.8 * scale, 4 * scale), true, false);
                ctx.LineTo(new System.Windows.Point(12.3 * scale, 6.9 * scale), true, false);
                ctx.LineTo(new System.Windows.Point(22 * scale, 7 * scale), true, false);
                ctx.LineTo(new System.Windows.Point(22 * scale, 19.4 * scale), true, false);
                ctx.LineTo(new System.Windows.Point(2 * scale, 19.4 * scale), true, false);
                ctx.LineTo(new System.Windows.Point(2 * scale, 11 * scale), true, false);
            }
            folderGeometry.Freeze();

            context.DrawGeometry(brush, pen, folderGeometry);
            context.DrawLine(pen, 
                new System.Windows.Point(2 * scale, 11 * scale), 
                new System.Windows.Point(22 * scale, 11 * scale));
        }

        bitmap.Render(visual);
        bitmap.Freeze();

        return bitmap;
    }

    private static ImageSource CreateDefaultFileIcon()
    {
        var bitmap = new RenderTargetBitmap(16, 16, 72, 72, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();

        using (var context = visual.RenderOpen())
        {
            var brush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(200, 200, 200));
            var wmPen = new System.Windows.Media.Pen(
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(100, 100, 100)), 0.8);
            context.DrawRectangle(brush, wmPen, new Rect(2, 2, 12, 12));
        }

        bitmap.Render(visual);
        bitmap.Freeze();

        return bitmap;
    }

    public static void ClearCache()
    {
        lock (_cacheLock)
        {
            _iconCache.Clear();
        }
        _folderIcon = null;
        _fileIcon = null;

        // Request GC for large object heap where images live
        GC.Collect(2, GCCollectionMode.Aggressive, true);
    }
}
