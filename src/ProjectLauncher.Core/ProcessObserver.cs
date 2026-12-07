using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ProjectLauncher.Core;

internal static class ProcessObserver
{
    private const uint QueryLimitedInformation = 0x1000;

    internal static bool IsWithin(string path, string folder)
    {
        string relative = Path.GetRelativePath(folder, path);
        return relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !Path.IsPathRooted(relative);
    }

    /// <summary>Whether any process other than this one runs an image stored inside <paramref name="folder"/>.</summary>
    internal static bool AnyWithin(string folder)
    {
        if (!OperatingSystem.IsWindows())
            return false;
        int self = Environment.ProcessId;
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                if (process.Id != self && process.Id > 4 && ImagePath(process.Id) is { } image && IsWithin(image, folder))
                    return true;
            }
        }
        return false;
    }

    private static string? ImagePath(int processId)
    {
        nint handle = OpenProcess(QueryLimitedInformation, false, (uint)processId);
        if (handle == 0)
            return null;
        try
        {
            var buffer = new StringBuilder(1024);
            int length = buffer.Capacity;
            return QueryFullProcessImageName(handle, 0, buffer, ref length) ? buffer.ToString(0, length) : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
    private static extern nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint processId);

    [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(nint process, uint flags, StringBuilder name, ref int size);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint handle);
}
