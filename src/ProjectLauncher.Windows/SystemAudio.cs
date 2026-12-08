using System.Diagnostics;
using System.Runtime.InteropServices;
using ProjectLauncher.Core;

namespace ProjectLauncher.Windows;

/// <summary>The general volume of Windows and the volume of each application in the mixer.</summary>
public interface ISystemAudio
{
    /// <summary>The volume of the default output, 0 to 1; null without an output device.</summary>
    float? MasterVolume { get; set; }
    bool MasterMuted { get; set; }
    IReadOnlyList<AudioSession> Sessions();
    void SetSessionVolume(int processId, float volume);
    void SetSessionMuted(int processId, bool muted);
}

/// <summary>
/// Core Audio through COM: <c>IAudioEndpointVolume</c> for the general volume of the default output and
/// <c>IAudioSessionManager2</c> for the applications. Nothing changes the default device; the launcher chooses its
/// own output in its sound settings.
/// </summary>
public sealed class SystemAudio : ISystemAudio
{
    private static Guid _context = Guid.Empty;

    public float? MasterVolume
    {
        get => WithEndpoint(volume =>
        {
            Check(volume.GetMasterVolumeLevelScalar(out float level));
            return (float?)level;
        });
        set
        {
            if (value is { } level)
                WithEndpoint(volume => Check(volume.SetMasterVolumeLevelScalar(Math.Clamp(level, 0, 1), ref _context)));
        }
    }

    public bool MasterMuted
    {
        get => WithEndpoint(volume =>
        {
            Check(volume.GetMute(out bool muted));
            return muted;
        });
        set => WithEndpoint(volume => Check(volume.SetMute(value, ref _context)));
    }

    public IReadOnlyList<AudioSession> Sessions()
    {
        var sessions = new List<AudioSession>();
        ForEachSession((control, simple, processId) =>
        {
            if (processId == 0 || control.IsSystemSoundsSession() == 0)
                return;
            float? level = null;
            bool? muted = null;
            if (simple is not null && simple.GetMasterVolume(out float value) >= 0 && simple.GetMute(out bool silent) >= 0)
                (level, muted) = (value, silent);
            string name = "";
            try
            {
                using var process = Process.GetProcessById(processId);
                name = process.MainWindowTitle is { Length: > 0 } title ? title : process.ProcessName;
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                return;
            }
            if (sessions.All(session => session.ProcessId != processId))
                sessions.Add(new AudioSession(processId, name, level, muted));
        });
        return sessions.OrderBy(session => session.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public void SetSessionVolume(int processId, float volume) =>
        ForEachSession((_, simple, id) =>
        {
            if (id == processId && simple is not null)
                Check(simple.SetMasterVolume(Math.Clamp(volume, 0, 1), ref _context));
        });

    public void SetSessionMuted(int processId, bool muted) =>
        ForEachSession((_, simple, id) =>
        {
            if (id == processId && simple is not null)
                Check(simple.SetMute(muted, ref _context));
        });

    private static T? WithEndpoint<T>(Func<IAudioEndpointVolume, T> use)
    {
        var device = DefaultDevice();
        if (device is null)
            return default;
        try
        {
            var iid = typeof(IAudioEndpointVolume).GUID;
            Check(device.Activate(ref iid, ClsCtxAll, 0, out object endpoint));
            try
            {
                return use((IAudioEndpointVolume)endpoint);
            }
            finally
            {
                Marshal.ReleaseComObject(endpoint);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(device);
        }
    }

    private static void WithEndpoint(Action<IAudioEndpointVolume> use) => WithEndpoint<object?>(volume =>
    {
        use(volume);
        return null;
    });

    private static void ForEachSession(Action<IAudioSessionControl2, ISimpleAudioVolume?, int> visit)
    {
        var device = DefaultDevice();
        if (device is null)
            return;
        try
        {
            var iid = typeof(IAudioSessionManager2).GUID;
            Check(device.Activate(ref iid, ClsCtxAll, 0, out object managerObject));
            var manager = (IAudioSessionManager2)managerObject;
            try
            {
                Check(manager.GetSessionEnumerator(out var sessions));
                try
                {
                    Check(sessions.GetCount(out int count));
                    for (int index = 0; index < count; index++)
                    {
                        Check(sessions.GetSession(index, out var control));
                        try
                        {
                            control.GetProcessId(out uint processId);
                            // Some Windows builds do not offer the volume of another application's session.
                            visit(control, control as ISimpleAudioVolume, (int)processId);
                        }
                        finally
                        {
                            Marshal.ReleaseComObject(control);
                        }
                    }
                }
                finally
                {
                    Marshal.ReleaseComObject(sessions);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(managerObject);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(device);
        }
    }

    private static IMMDevice? DefaultDevice()
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
        try
        {
            // eRender, eMultimedia. Without an output device Windows answers E_NOTFOUND.
            return enumerator.GetDefaultAudioEndpoint(0, 1, out var device) == 0 ? device : null;
        }
        finally
        {
            Marshal.ReleaseComObject(enumerator);
        }
    }

    private static void Check(int result)
    {
        if (result < 0)
            Marshal.ThrowExceptionForHR(result);
    }

    private const int ClsCtxAll = 23;

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out nint devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int context, nint parameters, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(nint notify);
        [PreserveSig] int UnregisterControlChangeNotify(nint notify);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float level, ref Guid context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
        [PreserveSig] int GetMasterVolumeLevel(out float level);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float level, ref Guid context);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float level);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(nint group, int flags, out nint control);
        [PreserveSig] int GetSimpleAudioVolume(nint group, int flags, out nint volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, out IAudioSessionControl2 session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName(out nint name);
        [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, ref Guid context);
        [PreserveSig] int GetIconPath(out nint path);
        [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid context);
        [PreserveSig] int GetGroupingParam(out Guid group);
        [PreserveSig] int SetGroupingParam(ref Guid group, ref Guid context);
        [PreserveSig] int RegisterAudioSessionNotification(nint notifications);
        [PreserveSig] int UnregisterAudioSessionNotification(nint notifications);
        [PreserveSig] int GetSessionIdentifier(out nint identifier);
        [PreserveSig] int GetSessionInstanceIdentifier(out nint identifier);
        [PreserveSig] int GetProcessId(out uint processId);
        /// <summary>S_OK (0) for the system sounds session, S_FALSE (1) otherwise.</summary>
        [PreserveSig] int IsSystemSoundsSession();
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6F5CE1AE1A7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, ref Guid context);
        [PreserveSig] int GetMasterVolume(out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
}
