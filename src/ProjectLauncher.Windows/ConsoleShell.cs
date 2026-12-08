using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ProjectLauncher.Windows;

/// <summary>The taskbars of Windows, which the console mode hides while the launcher runs.</summary>
public interface ITaskbar
{
    bool Hidden { get; }
    void Hide();
    void Show();
}

/// <summary>
/// Hides and shows every taskbar (the main one and those of other monitors) with <c>ShowWindow</c>. Explorer keeps
/// running and nothing is written to the registry, so the desktop comes back as it was.
/// </summary>
public sealed partial class WindowsTaskbar : ITaskbar
{
    private const int Hide_ = 0, ShowNoActivate = 8;

    public bool Hidden => Windows().Any() && !Windows().Any(IsWindowVisible);

    public void Hide()
    {
        foreach (var window in Windows())
            ShowWindow(window, Hide_);
    }

    public void Show()
    {
        foreach (var window in Windows())
            ShowWindow(window, ShowNoActivate);
    }

    public static IReadOnlyList<nint> Windows()
    {
        var found = new List<nint>();
        nint main = FindWindowW("Shell_TrayWnd", null);
        if (main != 0)
            found.Add(main);
        nint secondary = 0;
        while ((secondary = FindWindowExW(0, secondary, "Shell_SecondaryTrayWnd", null)) != 0)
            found.Add(secondary);
        return found;
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowW(string className, string? windowName);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowExW(nint parent, nint after, string className, string? windowName);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(nint window, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(nint window);
}

/// <summary>
/// The console mode: hides the taskbars and guarantees they come back. A marker file records that they are hidden; a
/// watchdog process restores them when the launcher ends for any reason (closed, killed or crashed), and the next start
/// restores them too if the marker is still there.
/// </summary>
public sealed class ConsoleShell(string dataFolder, ITaskbar taskbar)
{
    public string Marker => Path.Combine(dataFolder, "console", "taskbar-hidden");
    public string WatchdogScript => Path.Combine(dataFolder, "console", "restore-taskbar.ps1");
    public bool Active { get; private set; }
    /// <summary>True while the desktop is shown on request; the launcher hides the taskbar again when it regains focus.</summary>
    public bool DesktopShown { get; private set; }
    private Process? _watchdog;

    /// <summary>Restores the taskbars left hidden by a launcher that could not do it, before anything else.</summary>
    public bool RecoverIfNeeded()
    {
        if (!File.Exists(Marker))
            return false;
        taskbar.Show();
        TryDelete(Marker);
        return true;
    }

    public void Enter(bool startWatchdog = true)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Marker)!);
        File.WriteAllText(Marker, Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (startWatchdog && (_watchdog is null || _watchdog.HasExited))
            _watchdog = StartWatchdog(Environment.ProcessId);
        taskbar.Hide();
        Active = true;
        DesktopShown = false;
    }

    /// <summary>Shows the desktop and the taskbar for a moment, without leaving the console mode.</summary>
    /// <summary>
    /// A restarted Explorer brings a visible taskbar back. While the console is active and the desktop is not shown,
    /// it is hidden again; returns whether it had to.
    /// </summary>
    public bool KeepHidden()
    {
        if (!Active || DesktopShown || taskbar.Hidden)
            return false;
        taskbar.Hide();
        return true;
    }

    public void ShowDesktop()
    {
        if (!Active)
            return;
        taskbar.Show();
        DesktopShown = true;
    }

    /// <summary>Called when the launcher has the focus again after <see cref="ShowDesktop"/>.</summary>
    public void Resume()
    {
        if (!Active || !DesktopShown)
            return;
        taskbar.Hide();
        DesktopShown = false;
    }

    public void Leave()
    {
        taskbar.Show();
        TryDelete(Marker);
        Active = false;
        DesktopShown = false;
        try
        {
            if (_watchdog is { HasExited: false })
                _watchdog.Kill();
        }
        catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
        }
        _watchdog?.Dispose();
        _watchdog = null;
    }

    /// <summary>Starts a hidden PowerShell that waits for <paramref name="processId"/> and restores the taskbars if the marker remains.</summary>
    public Process? StartWatchdog(int processId)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(WatchdogScript)!);
        File.WriteAllText(WatchdogScript, Script);
        string powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        if (!File.Exists(powershell))
            return null;
        var start = new ProcessStartInfo(powershell)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        foreach (string argument in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden",
            "-File", WatchdogScript, "-LauncherProcess", processId.ToString(System.Globalization.CultureInfo.InvariantCulture), "-Marker", Marker })
            start.ArgumentList.Add(argument);
        return Process.Start(start);
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }

    public const string Script = """
        param([int]$LauncherProcess, [string]$Marker)
        try { Wait-Process -Id $LauncherProcess -ErrorAction SilentlyContinue } catch { }
        if (Test-Path -LiteralPath $Marker) {
            Add-Type -Namespace ProjectLauncher -Name Taskbar -MemberDefinition @'
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string windowName);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr window, int command);
        '@
            $main = [ProjectLauncher.Taskbar]::FindWindowEx([IntPtr]::Zero, [IntPtr]::Zero, 'Shell_TrayWnd', $null)
            if ($main -ne [IntPtr]::Zero) { [void][ProjectLauncher.Taskbar]::ShowWindow($main, 8) }
            $other = [IntPtr]::Zero
            while (($other = [ProjectLauncher.Taskbar]::FindWindowEx([IntPtr]::Zero, $other, 'Shell_SecondaryTrayWnd', $null)) -ne [IntPtr]::Zero) {
                [void][ProjectLauncher.Taskbar]::ShowWindow($other, 8)
            }
            Remove-Item -LiteralPath $Marker -Force -ErrorAction SilentlyContinue
        }
        """;
}
