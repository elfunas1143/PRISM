using System.ComponentModel;
using System.Diagnostics;

namespace ProjectLauncher.Core;

public enum LaunchAction { Play, Install, OpenLink }

public enum LaunchProblem { None, MissingFile, NeedsEmulator, MissingEmulator, InvalidLink, InvalidExecutable, StartFailed }

/// <summary>What to start for a game, decided without touching the system.</summary>
public sealed record LaunchPlan(LaunchAction Action, string Target, string? WorkingDirectory, bool UseShell, string? WatchFolder)
{
    public LaunchProblem Problem { get; init; }
    /// <summary>Arguments passed one by one to the program, never through a shell.</summary>
    public IReadOnlyList<string> Arguments { get; init; } = [];
    public bool Ready => Problem == LaunchProblem.None;
    /// <summary>Whether a running game can be observed to measure the session.</summary>
    public bool Observable => Action == LaunchAction.Play && (!UseShell || WatchFolder is not null);
    /// <summary>
    /// A store opens the game itself (Steam, Epic). The process Windows returns for the store link is only the store's
    /// helper, which hands the link to the running store and ends at once: it is never the game, so only the game's
    /// folder is observed (user's report, 2026-12-13: Steam sessions ended while the game was still opening).
    /// </summary>
    public bool StoreLaunch { get; init; }
}

public sealed record LaunchResult(LaunchPlan Plan, Process? Process, LaunchProblem Problem, string? TechnicalDetail = null)
{
    public bool Started => Problem == LaunchProblem.None;
}

public static class GameLauncher
{
    public static LaunchPlan Plan(GameEntry game, EmulatorLaunch? emulator = null)
    {
        switch (game.Source)
        {
            case GameSource.Windows:
            {
                if (!File.Exists(game.Location))
                    return Failed(LaunchProblem.MissingFile, game.Location);
                string folder = Path.GetDirectoryName(game.Location)!;
                bool shortcut = Path.GetExtension(game.Location).Equals(".lnk", StringComparison.OrdinalIgnoreCase);
                // Windows shows a blocking system dialog for files it cannot run, so they are rejected first.
                if (!shortcut && !IsWindowsExecutable(game.Location))
                    return Failed(LaunchProblem.InvalidExecutable, game.Location);
                return new LaunchPlan(LaunchAction.Play, game.Location, folder, UseShell: shortcut,
                    WatchFolder: shortcut ? null : WatchableFolder(folder));
            }
            case GameSource.Cloud:
                return Uri.TryCreate(game.Location, UriKind.Absolute, out var uri)
                    && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) && uri.UserInfo.Length == 0
                    ? new LaunchPlan(LaunchAction.OpenLink, uri.AbsoluteUri, null, UseShell: true, WatchFolder: null)
                    : Failed(LaunchProblem.InvalidLink, game.Location);
            case GameSource.Steam when game.SteamAppId is { } app:
                return game.Availability == GameAvailability.Installed
                    ? new LaunchPlan(LaunchAction.Play, $"steam://rungameid/{app}", null, UseShell: true, WatchableFolder(game.InstallPath)) { StoreLaunch = true }
                    : new LaunchPlan(LaunchAction.Install, $"steam://install/{app}", null, UseShell: true, WatchFolder: null);
            case GameSource.Epic when game.EpicProductKey is { } product:
            {
                string apps = "com.epicgames.launcher://apps/" + Uri.EscapeDataString(product);
                return game.Availability == GameAvailability.Installed
                    ? new LaunchPlan(LaunchAction.Play, apps + "?action=launch&silent=true", null, UseShell: true, WatchableFolder(game.InstallPath)) { StoreLaunch = true }
                    : new LaunchPlan(LaunchAction.Install, apps + "?action=install", null, UseShell: true, WatchFolder: null);
            }
            case GameSource.Rom:
            {
                if (!File.Exists(game.Location))
                    return Failed(LaunchProblem.MissingFile, game.Location);
                if (emulator is null)
                    return Failed(LaunchProblem.NeedsEmulator, game.Location);
                string program = emulator.Emulator.Executable;
                if (!File.Exists(program))
                    return Failed(LaunchProblem.MissingEmulator, program);
                if (!IsWindowsExecutable(program))
                    return Failed(LaunchProblem.InvalidExecutable, program);
                string folder = Path.GetDirectoryName(program)!;
                return new LaunchPlan(LaunchAction.Play, program, folder, UseShell: false, WatchableFolder(folder))
                {
                    Arguments = EmulatorStore.Expand(emulator.Arguments, game.Location)
                };
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(game));
        }
    }

    public static LaunchResult Start(LaunchPlan plan)
    {
        if (!plan.Ready)
            return new LaunchResult(plan, null, plan.Problem);
        var start = new ProcessStartInfo(plan.Target) { UseShellExecute = plan.UseShell };
        foreach (string argument in plan.Arguments)
            start.ArgumentList.Add(argument);
        if (plan.WorkingDirectory is not null)
            start.WorkingDirectory = plan.WorkingDirectory;
        try
        {
            var process = Process.Start(start);
            if (plan.StoreLaunch && process is not null)
            {
                process.Dispose();
                process = null;
            }
            return new LaunchResult(plan, process, LaunchProblem.None);
        }
        catch (Win32Exception error)
        {
            return new LaunchResult(plan, null, LaunchProblem.StartFailed, $"Win32 error {error.NativeErrorCode}");
        }
        catch (Exception error) when (error is InvalidOperationException or FileNotFoundException or UnauthorizedAccessException)
        {
            return new LaunchResult(plan, null, LaunchProblem.StartFailed, error.GetType().Name);
        }
    }

    /// <summary>
    /// Returns a folder whose processes can stand for the game, or null when the folder could also
    /// contain unrelated programs: drive roots, Windows, shared program or user folders, or this launcher.
    /// </summary>
    public static string? WatchableFolder(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathFullyQualified(folder) || folder.StartsWith(@"\\", StringComparison.Ordinal))
            return null;
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if (!Directory.Exists(full) || Path.GetPathRoot(full) is not { } root
            || full.Equals(Path.TrimEndingDirectorySeparator(root), StringComparison.OrdinalIgnoreCase))
            return null;
        string[] shared =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
            Path.GetTempPath()
        ];
        if (shared.Any(path => path.Length > 0 && full.Equals(Path.TrimEndingDirectorySeparator(path), StringComparison.OrdinalIgnoreCase)))
            return null;
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (windows.Length > 0 && ProcessObserver.IsWithin(full, windows))
            return null;
        if (Environment.ProcessPath is { } self && ProcessObserver.IsWithin(self, full))
            return null;
        return full;
    }

    /// <summary>Whether the file has the headers of a 32 or 64-bit Windows program (MZ stub followed by a PE header).</summary>
    internal static bool IsWindowsExecutable(string path)
    {
        try
        {
            using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            Span<byte> header = stackalloc byte[64];
            if (file.Length < header.Length || file.Read(header) != header.Length || header[0] != 'M' || header[1] != 'Z')
                return false;
            int offset = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(header[0x3C..]);
            if (offset < header.Length || offset > file.Length - 4)
                return false;
            Span<byte> signature = stackalloc byte[4];
            file.Position = offset;
            return file.Read(signature) == 4 && signature.SequenceEqual("PE\0\0"u8);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // An unreadable file is left to Windows, which reports its own error code.
            return true;
        }
    }

    private static LaunchPlan Failed(LaunchProblem problem, string target) =>
        new(LaunchAction.Play, target, null, UseShell: false, WatchFolder: null) { Problem = problem };
}
