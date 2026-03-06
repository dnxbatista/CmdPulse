using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CmdPulse.Services;

/// <summary>
/// High-performance icon extraction service
/// Caches icons to minimize memory usage and improve speed
/// Optimized for low memory footprint
/// </summary>
public static class IconExtractor
{
    private static readonly Dictionary<string, ImageSource> _iconCache = new();
    private static readonly object _cacheLock = new();

    private static ImageSource? _folderIcon;
    private static ImageSource? _fileIcon;

    // Reduced cache limit for lower RAM usage
    private const int MAX_EXE_CACHE_SIZE = 50; // Reduced from 100
    private const int MAX_EXTENSION_CACHE_SIZE = 30; // Limit extension cache too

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

    /// <summary>
    /// Gets icon for a file or folder path
    /// </summary>
    public static ImageSource GetIcon(string path, bool isDirectory)
    {
        try
        {
            // Use cached icons for common types
            if (isDirectory)
            {
                return _folderIcon ??= ExtractIcon(path, true, true);
            }

            // Check if we have a cached icon
            var extension = Path.GetExtension(path)?.ToLowerInvariant() ?? string.Empty;

            // For .exe files, always extract the specific icon (not cached by extension)
            if (extension == ".exe")
            {
                // Check if this specific exe is cached
                lock (_cacheLock)
                {
                    if (_iconCache.TryGetValue(path, out var cachedIcon))
                        return cachedIcon;
                }

                var icon = ExtractIcon(path, false, false);

                // Cache this specific exe icon with strict size limit
                lock (_cacheLock)
                {
                    // Count only exe icons
                    var exeIcons = _iconCache.Keys.Where(k => k.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)).Count();

                    if (exeIcons < MAX_EXE_CACHE_SIZE)
                    {
                        _iconCache[path] = icon;
                    }
                    else
                    {
                        // Remove oldest exe entry (simple FIFO)
                        var firstExe = _iconCache.Keys.FirstOrDefault(k => k.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
                        if (firstExe != null)
                        {
                            _iconCache.Remove(firstExe);
                            _iconCache[path] = icon;
                        }
                    }
                }

                return icon;
            }

            // For other files, cache by extension with limit
            if (!string.IsNullOrEmpty(extension))
            {
                lock (_cacheLock)
                {
                    if (_iconCache.TryGetValue(extension, out var cachedIcon))
                        return cachedIcon;
                }

                var icon = ExtractIcon(path, false, true);

                lock (_cacheLock)
                {
                    // Count extension-based icons
                    var extensionIcons = _iconCache.Keys.Where(k => k.StartsWith('.')).Count();

                    if (extensionIcons < MAX_EXTENSION_CACHE_SIZE)
                    {
                        _iconCache[extension] = icon;
                    }
                }

                return icon;
            }

            // Generic file icon
            return _fileIcon ??= ExtractIcon("file.txt", false, true);
        }
        catch
        {
            // Return generic file icon on error
            return _fileIcon ??= CreateDefaultFileIcon();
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
                ImageSource imageSource = Imaging.CreateBitmapSourceFromHIcon(
                    icon.Handle,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                
                // Freeze for better performance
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

    private static ImageSource CreateDefaultFileIcon()
    {
        // Create a simple default icon in memory
        var bitmap = new RenderTargetBitmap(16, 16, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(
                System.Windows.Media.Brushes.Gray,
                new System.Windows.Media.Pen(System.Windows.Media.Brushes.DarkGray, 1),
                new Rect(2, 2, 12, 12)
            );
        }
        
        bitmap.Render(visual);
        bitmap.Freeze();
        
        return bitmap;
    }

    /// <summary>
    /// Clears the icon cache to free memory
    /// </summary>
    public static void ClearCache()
    {
        lock (_cacheLock)
        {
            _iconCache.Clear();
        }
        _folderIcon = null;
        _fileIcon = null;
    }
}
