using LibVLCSharp.Shared;

namespace ProjectLauncher.Vlc;

/// <summary>
/// One LibVLC instance for the process. The native libraries are looked for next to this assembly first
/// (libvlc/win-x64), which is where the build and the exported game place them.
/// </summary>
public static class VlcEngine
{
    private static readonly Lock Gate = new();
    private static LibVLC? _instance;

    public static LibVLC Instance
    {
        get
        {
            lock (Gate)
            {
                if (_instance is not null)
                    return _instance;
                string folder = Path.Combine(Path.GetDirectoryName(typeof(VlcEngine).Assembly.Location) ?? AppContext.BaseDirectory, "libvlc", "win-x64");
                if (Directory.Exists(folder))
                    LibVLCSharp.Shared.Core.Initialize(folder);
                else
                    LibVLCSharp.Shared.Core.Initialize();
                _instance = new LibVLC("--no-video", "--no-metadata-network-access", "--quiet", "--no-stats");
                return _instance;
            }
        }
    }
}
