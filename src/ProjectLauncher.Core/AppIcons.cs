using System.Runtime.InteropServices;

namespace ProjectLauncher.Core;

/// <summary>An icon read from Windows: straight RGBA pixels, top row first.</summary>
public sealed record IconPixels(int Width, int Height, byte[] Rgba)
{
    public bool HasVisiblePixels
    {
        get
        {
            for (int index = 3; index < Rgba.Length; index += 4)
                if (Rgba[index] > 0)
                    return true;
            return false;
        }
    }
}

/// <summary>
/// The original icon of an external application (R13-06), as Windows shows it in the Explorer: the shell icon of the
/// file, so a program, a shortcut, a script or an internet link each give theirs. It asks the shell's jumbo image list
/// (256 px) and falls back to the extra-large one (48 px) when the program only has small icons, which the jumbo list
/// draws in a corner. Windows only; elsewhere, or when the file does not exist, it gives nothing.
/// </summary>
public static class AppIcons
{
    private const uint ShgfiSysIconIndex = 0x4000;
    private const int ShilExtraLarge = 2, ShilJumbo = 4;
    private const int IldTransparent = 1;
    private static readonly Guid ImageListId = new("46EB5926-582E-4017-9FDF-E8998DAA0950");

    public static IconPixels? Extract(string path)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(path) || !(File.Exists(path) || Directory.Exists(path)))
            return null;
        IconPixels? result = null;
        // The shell wants a single-threaded apartment; a short thread of its own keeps the caller's apartment untouched.
        var thread = new Thread(() =>
        {
            try
            {
                result = Read(path, ShilJumbo);
                if (result is null || SmallInCorner(result))
                    result = Read(path, ShilExtraLarge) ?? result;
                if (result is not null)
                    result = Trim(result);
            }
            catch (Exception error) when (error is COMException or ExternalException or DllNotFoundException or EntryPointNotFoundException or InvalidCastException)
            {
                result = null;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return result is { HasVisiblePixels: true } ? result : null;
    }

    private static IconPixels? Read(string path, int list)
    {
        var info = new ShFileInfo();
        if (SHGetFileInfoW(path, 0, ref info, (uint)Marshal.SizeOf<ShFileInfo>(), ShgfiSysIconIndex) == IntPtr.Zero)
            return null;
        Guid id = ImageListId;
        if (SHGetImageList(list, ref id, out IImageList? images) != 0 || images is null)
            return null;
        try
        {
            IntPtr icon = IntPtr.Zero;
            if (images.GetIcon(info.Icon, IldTransparent, ref icon) != 0 || icon == IntPtr.Zero)
                return null;
            try { return Pixels(icon); }
            finally { DestroyIcon(icon); }
        }
        finally
        {
            Marshal.ReleaseComObject(images);
        }
    }

    private static IconPixels? Pixels(IntPtr icon)
    {
        if (!GetIconInfo(icon, out var parts))
            return null;
        try
        {
            if (parts.Color == IntPtr.Zero || GetObjectW(parts.Color, Marshal.SizeOf<Bitmap>(), out Bitmap bitmap) == 0)
                return null;
            int width = bitmap.Width, height = bitmap.Height;
            if (width <= 0 || height <= 0 || width > 1024 || height > 1024)
                return null;
            byte[] color = Bits(parts.Color, width, height) ?? [];
            if (color.Length == 0)
                return null;
            bool alpha = false;
            for (int index = 3; index < color.Length && !alpha; index += 4)
                alpha = color[index] != 0;
            byte[]? mask = alpha || parts.Mask == IntPtr.Zero ? null : Bits(parts.Mask, width, height);
            var rgba = new byte[width * height * 4];
            for (int pixel = 0; pixel < width * height; pixel++)
            {
                int at = pixel * 4;
                rgba[at] = color[at + 2];
                rgba[at + 1] = color[at + 1];
                rgba[at + 2] = color[at];
                // Old icons have no alpha: the mask says which pixels are see-through.
                rgba[at + 3] = alpha ? color[at + 3] : mask is null ? (byte)255 : mask[at] == 0 ? (byte)255 : (byte)0;
            }
            return new IconPixels(width, height, rgba);
        }
        finally
        {
            if (parts.Color != IntPtr.Zero)
                DeleteObject(parts.Color);
            if (parts.Mask != IntPtr.Zero)
                DeleteObject(parts.Mask);
        }
    }

    private static byte[]? Bits(IntPtr bitmap, int width, int height)
    {
        var header = new BitmapInfoHeader
        {
            Size = 40, Width = width, Height = -height, Planes = 1, BitCount = 32, Colors = new uint[256]
        };
        var pixels = new byte[width * height * 4];
        IntPtr screen = GetDC(IntPtr.Zero);
        try
        {
            return GetDIBits(screen, bitmap, 0, (uint)height, pixels, ref header, 0) == height ? pixels : null;
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screen);
        }
    }

    /// <summary>A small icon drawn by the jumbo list in its top-left corner, with the rest empty.</summary>
    internal static bool SmallInCorner(IconPixels icon)
    {
        var (_, _, right, bottom) = Bounds(icon);
        return icon.Width >= 128 && right <= icon.Width / 4 && bottom <= icon.Height / 4;
    }

    /// <summary>Cuts the empty border, keeping the icon square and centred.</summary>
    internal static IconPixels Trim(IconPixels icon)
    {
        var (left, top, right, bottom) = Bounds(icon);
        if (right <= left || bottom <= top)
            return icon;
        int side = Math.Max(right - left, bottom - top);
        if (side >= icon.Width - 2 && side >= icon.Height - 2)
            return icon;
        int x0 = left - (side - (right - left)) / 2, y0 = top - (side - (bottom - top)) / 2;
        var rgba = new byte[side * side * 4];
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                int sx = x0 + x, sy = y0 + y;
                if (sx < 0 || sy < 0 || sx >= icon.Width || sy >= icon.Height)
                    continue;
                Array.Copy(icon.Rgba, (sy * icon.Width + sx) * 4, rgba, (y * side + x) * 4, 4);
            }
        return new IconPixels(side, side, rgba);
    }

    private static (int Left, int Top, int Right, int Bottom) Bounds(IconPixels icon)
    {
        int left = icon.Width, top = icon.Height, right = 0, bottom = 0;
        for (int y = 0; y < icon.Height; y++)
            for (int x = 0; x < icon.Width; x++)
                if (icon.Rgba[(y * icon.Width + x) * 4 + 3] > 0)
                {
                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x + 1);
                    bottom = Math.Max(bottom, y + 1);
                }
        return (left, top, right, bottom);
    }

    // --- Windows ------------------------------------------------------------------------------------------------

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShFileInfo
    {
        public IntPtr Handle;
        public int Icon;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string TypeName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo
    {
        [MarshalAs(UnmanagedType.Bool)] public bool IsIcon;
        public int HotspotX;
        public int HotspotY;
        public IntPtr Mask;
        public IntPtr Color;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Bitmap
    {
        public int Type;
        public int Width;
        public int Height;
        public int WidthBytes;
        public ushort Planes;
        public ushort BitsPixel;
        public IntPtr Bits;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
        // Room for the colour table GetDIBits may write after the header.
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public uint[] Colors;
    }

    /// <summary>The first methods of the shell's IImageList, in order: only GetIcon is called.</summary>
    [ComImport, Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IImageList
    {
        [PreserveSig] int Add(IntPtr image, IntPtr mask, ref int index);
        [PreserveSig] int ReplaceIcon(int index, IntPtr icon, ref int result);
        [PreserveSig] int SetOverlayImage(int image, int overlay);
        [PreserveSig] int Replace(int index, IntPtr image, IntPtr mask);
        [PreserveSig] int AddMasked(IntPtr image, int mask, ref int index);
        [PreserveSig] int Draw(IntPtr parameters);
        [PreserveSig] int Remove(int index);
        [PreserveSig] int GetIcon(int index, int flags, ref IntPtr icon);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfoW(string path, uint attributes, ref ShFileInfo info, uint size, uint flags);

    [DllImport("shell32.dll")]
    private static extern int SHGetImageList(int list, ref Guid id, out IImageList? images);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetIconInfo(IntPtr icon, out IconInfo info);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr icon);

    [DllImport("gdi32.dll", EntryPoint = "GetObjectW")]
    private static extern int GetObjectW(IntPtr handle, int size, out Bitmap bitmap);

    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(IntPtr context, IntPtr bitmap, uint start, uint lines, [Out] byte[] bits, ref BitmapInfoHeader info, uint usage);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr handle);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr window, IntPtr context);
}
