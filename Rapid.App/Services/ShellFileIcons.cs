using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace Rapid.App.Services;

/// <summary>Reads association icons, never opens downloaded files or invokes thumbnail handlers.</summary>
internal static class ShellFileIcons
{
    private static readonly ConcurrentDictionary<string, Lazy<Task<byte[]?>>> Cache = new(StringComparer.OrdinalIgnoreCase);
    public static Task<byte[]?> GetAsync(string name)
    {
        string extension;
        try { extension = Path.GetExtension(name); } catch (ArgumentException) { extension = ""; }
        if (extension.Length > 32 || extension.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) extension = "";
        // Bound arbitrary server-provided extensions. The generic result remains cacheable.
        if (Cache.Count >= 255 && !Cache.ContainsKey(extension)) extension = "";
        var key = extension;
        return Cache.GetOrAdd(key, k => new Lazy<Task<byte[]?>>(() => Task.Run(() => Load(k)))).Value;
    }
    private static byte[]? Load(string extension)
    {
        var initialized = CoInitializeEx(0, 0);
        nint icon = 0;
        try {
            const uint iconFlag = 0x100, useAttributes = 0x10;
            var info = new ShellInfo();
            // Synthetic filename avoids touching untrusted/remote paths and works before a file exists.
            if (SHGetFileInfo("download" + extension, 0x80, ref info, (uint)Marshal.SizeOf<ShellInfo>(), iconFlag | useAttributes) == 0)
                return null;
            icon = info.Icon;
            if (icon == 0) return null;
            var black = Render(icon, 0x00000000);
            var white = Render(icon, 0x00FFFFFF);
            if (black is null || white is null) return null;
            // Recover coverage from black/white renders, including older mask-only shell icons.
            for (var i = 0; i < black.Length; i += 4) {
                var alpha = 255 - Math.Clamp(white[i] - black[i], 0, 255);
                black[i + 3] = (byte)alpha;
            }
            return black;
        } catch (Exception ex) { App.Log("Shell icon lookup failed: " + ex.Message); return null; }
        finally {
            if (icon != 0) DestroyIcon(icon);
            if (initialized >= 0) CoUninitialize();
        }
    }
    private static byte[]? Render(nint icon, uint background)
    {
        const int size = 32;
        var dc = CreateCompatibleDC(0);
        if (dc == 0) return null;
        nint bitmap = 0, previous = 0;
        try {
            var header = new BitmapHeader { Size = 40, Width = size, Height = -size, Planes = 1, BitCount = 32 };
            bitmap = CreateDIBSection(dc, ref header, 0, out var bits, 0, 0);
            if (bitmap == 0 || bits == 0) return null;
            previous = SelectObject(dc, bitmap);
            var pixels = new int[size * size]; Array.Fill(pixels, (int)background);
            Marshal.Copy(pixels, 0, bits, pixels.Length);
            if (!DrawIconEx(dc, 0, 0, icon, size, size, 0, 0, 3)) return null;
            GdiFlush();
            var bytes = new byte[size * size * 4]; Marshal.Copy(bits, bytes, 0, bytes.Length);
            return bytes;
        } finally {
            if (previous != 0) SelectObject(dc, previous);
            if (bitmap != 0) DeleteObject(bitmap);
            DeleteDC(dc);
        }
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellInfo {
        public nint Icon; public int IconIndex; public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string TypeName;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader {
        public uint Size; public int Width, Height; public ushort Planes, BitCount;
        public uint Compression, SizeImage; public int XPelsPerMeter, YPelsPerMeter; public uint ColorsUsed, ColorsImportant;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern nint SHGetFileInfo(string path, uint attributes, ref ShellInfo info, uint size, uint flags);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DestroyIcon(nint icon);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DrawIconEx(nint dc, int x, int y, nint icon, int width, int height, uint step, nint brush, uint flags);
    [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GdiFlush();
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] private static extern nint CreateDIBSection(nint dc, ref BitmapHeader header, uint usage, out nint bits, nint section, uint offset);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DeleteObject(nint obj);
    [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DeleteDC(nint dc);
    [DllImport("ole32.dll")] private static extern int CoInitializeEx(nint reserved, uint flags);
    [DllImport("ole32.dll")] private static extern void CoUninitialize();
}
