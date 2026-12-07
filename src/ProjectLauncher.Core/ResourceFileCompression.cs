using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ProjectLauncher.Core;

internal static class ResourceFileCompression
{
    private const uint SetCompression = 0x0009C040;
    private const ushort DefaultCompression = 1;
    private const int MinimumBytes = 64 * 1024;
    private const long MaximumBytes = 30L * 1024 * 1024 * 1024;

    // Called only on an exclusively opened staging file, before storing its contents.
    internal static bool Eligible(long length) => length is >= MinimumBytes and <= MaximumBytes;

    internal static bool EnableOnNewFile(SafeFileHandle handle, long length)
    {
        if (!OperatingSystem.IsWindows() || !Eligible(length))
            return false;

        ushort format = DefaultCompression;
        // Unsupported volumes and files with incompatible attributes keep using normal writes.
        return DeviceIoControl(handle, SetCompression, ref format, sizeof(ushort), IntPtr.Zero, 0, out _, IntPtr.Zero);
    }

    internal static long SavedBytes(FileInfo file, long length)
    {
        if (!OperatingSystem.IsWindows() || !file.Attributes.HasFlag(FileAttributes.Compressed))
            return 0;
        uint low = GetCompressedFileSize(file.FullName, out uint high);
        if (low == uint.MaxValue && Marshal.GetLastPInvokeError() != 0)
            return 0;
        ulong stored = ((ulong)high << 32) | low;
        return stored < (ulong)length ? length - (long)stored : 0;
    }

    [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint controlCode, ref ushort inputBuffer,
        uint inputLength, IntPtr outputBuffer, uint outputLength, out uint bytesReturned, IntPtr overlapped);

    [DllImport("kernel32.dll", EntryPoint = "GetCompressedFileSizeW", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    private static extern uint GetCompressedFileSize(string fileName, out uint high);
}
