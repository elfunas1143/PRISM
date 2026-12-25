using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using ProjectLauncher.Core;

namespace ProjectLauncher.Windows;

/// <summary>Power actions, plans, monitoring, start with Windows and Windows settings, without administrator rights.</summary>
public interface IWindowsSystem
{
    IReadOnlySet<PowerAction> AvailablePowerActions();
    void Execute(PowerAction action);
    IReadOnlyList<PowerPlan> PowerPlans();
    void ActivatePowerPlan(Guid plan);
    SystemSnapshot Snapshot();
    void OpenSettings(string page);
    bool StartsWithWindows();
    void SetStartWithWindows(bool enabled, string executable);
}

public sealed partial class WindowsSystem(string runKey = WindowsSystem.RunKey, string valueName = "ProjectLauncher") : IWindowsSystem
{
    public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>The Windows settings pages the launcher opens: display, network, power, notifications, sound and clock.</summary>
    public static readonly IReadOnlyDictionary<string, string> Pages = new Dictionary<string, string>
    {
        ["display"] = "ms-settings:display",
        ["network"] = "ms-settings:network-status",
        ["power"] = "ms-settings:powersleep",
        ["notifications"] = "ms-settings:notifications",
        ["sound"] = "ms-settings:sound",
        ["mixer"] = "ms-settings:apps-volume",
        ["bluetooth"] = "ms-settings:bluetooth",
        ["clock"] = "ms-settings:dateandtime"
    };

    private ulong _idle, _total;

    public IReadOnlySet<PowerAction> AvailablePowerActions()
    {
        var actions = new HashSet<PowerAction> { PowerAction.CloseLauncher, PowerAction.Restart, PowerAction.ShutDown };
        var capabilities = new byte[256];
        if (GetPwrCapabilities(capabilities))
        {
            // SYSTEM_POWER_CAPABILITIES: SystemS3 at 5, SystemS4 at 6, HiberFilePresent at 8, AoAc (modern standby) at 20.
            if (capabilities[5] != 0 || capabilities[20] != 0)
                actions.Add(PowerAction.Sleep);
            if (capabilities[6] != 0 && capabilities[8] != 0)
                actions.Add(PowerAction.Hibernate);
        }
        return actions;
    }

    public void Execute(PowerAction action)
    {
        switch (action)
        {
            case PowerAction.Sleep:
                SetSuspendState(false, false, false);
                break;
            case PowerAction.Hibernate:
                SetSuspendState(true, false, false);
                break;
            case PowerAction.Restart:
                Run("shutdown.exe", "/r", "/t", "0");
                break;
            case PowerAction.ShutDown:
                Run("shutdown.exe", "/s", "/t", "0");
                break;
        }
    }

    public IReadOnlyList<PowerPlan> PowerPlans() => Core.PowerPlans.Parse(Capture("powercfg.exe", "/list"));

    public void ActivatePowerPlan(Guid plan) => Capture("powercfg.exe", "/setactive", plan.ToString());

    public SystemSnapshot Snapshot()
    {
        double cpu = 0;
        if (GetSystemTimes(out long idle, out long kernel, out long user))
        {
            ulong total = (ulong)(kernel + user), idleNow = (ulong)idle;
            if (_total > 0 && total > _total)
                cpu = 100.0 * (1 - (double)(idleNow - _idle) / (total - _total));
            (_idle, _total) = (idleNow, total);
        }
        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        long used = 0, totalMemory = 0;
        if (GlobalMemoryStatusEx(ref memory))
            (totalMemory, used) = ((long)memory.TotalPhysical, (long)(memory.TotalPhysical - memory.AvailablePhysical));
        int? battery = null;
        bool? charging = null;
        if (GetSystemPowerStatus(out var power) && (power.BatteryFlag & 128) == 0 && power.BatteryLifePercent <= 100)
        {
            battery = power.BatteryLifePercent;
            charging = power.AcLineStatus == 1;
        }
        return new SystemSnapshot(Math.Clamp(cpu, 0, 100), used, totalMemory, battery, charging, DateTimeOffset.Now);
    }

    public void OpenSettings(string page)
    {
        if (!Pages.TryGetValue(page, out string? uri))
            throw new ArgumentOutOfRangeException(nameof(page));
        Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true })?.Dispose();
    }

    public bool StartsWithWindows()
    {
        using var key = Registry.CurrentUser.OpenSubKey(runKey);
        return key?.GetValue(valueName) is string;
    }

    public void SetStartWithWindows(bool enabled, string executable)
    {
        using var key = Registry.CurrentUser.CreateSubKey(runKey, writable: true);
        if (enabled)
            key.SetValue(valueName, $"\"{executable}\"", RegistryValueKind.String);
        else if (key.GetValue(valueName) is not null)
            key.DeleteValue(valueName);
    }

    private static void Run(string program, params string[] arguments)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, program)) { UseShellExecute = false, CreateNoWindow = true };
        foreach (string argument in arguments)
            start.ArgumentList.Add(argument);
        Process.Start(start)?.Dispose();
    }

    private static string Capture(string program, params string[] arguments)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, program))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            StandardOutputEncoding = ConsoleEncoding()
        };
        foreach (string argument in arguments)
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"{program} did not start.");
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(10_000);
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"{program} failed ({process.ExitCode}).");
        return output;
    }

    /// <summary>Console tools write in the OEM code page of the system (850 in Spanish Windows).</summary>
    private static System.Text.Encoding ConsoleEncoding()
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        int page = (int)GetOEMCP();
        try
        {
            return System.Text.Encoding.GetEncoding(page);
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException)
        {
            return System.Text.Encoding.UTF8;
        }
    }

    [LibraryImport("kernel32.dll")]
    private static partial uint GetOEMCP();

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, MemoryLoad;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerStatus
    {
        public byte AcLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        public int BatteryLifeTime, BatteryFullLifeTime;
    }

    [LibraryImport("powrprof.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool GetPwrCapabilities([Out] byte[] capabilities);

    [LibraryImport("powrprof.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool SetSuspendState([MarshalAs(UnmanagedType.U1)] bool hibernate, [MarshalAs(UnmanagedType.U1)] bool force,
        [MarshalAs(UnmanagedType.U1)] bool disableWakeEvent);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetSystemTimes(out long idle, out long kernel, out long user);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalMemoryStatusEx(ref MemoryStatus status);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetSystemPowerStatus(out PowerStatus status);
}
