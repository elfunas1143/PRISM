namespace ProjectLauncher.Core;

/// <summary>How the launcher found its data folder.</summary>
public enum DataLocationKind
{
    /// <summary>The <c>PROJECT_LAUNCHER_DATA</c> variable chose it: tests, measurements and checks use throwaway folders.</summary>
    Override,

    /// <summary>A development build inside the repository: the persistent <c>user-data</c> folder at its root.</summary>
    Development,

    /// <summary>A distributed portable build: the <c>data</c> folder next to the program.</summary>
    Program,

    /// <summary>
    /// An installed build (R2): the installer leaves <see cref="DataLocations.InstallMarker"/> next to the program, and the
    /// data lives in the user's local application data, so it never needs write access to the installation folder and
    /// survives updates.
    /// </summary>
    Installed
}

/// <summary>Where the launcher keeps its data and its backups.</summary>
public sealed record DataLocation(string DataDirectory, string BackupDirectory, DataLocationKind Kind, string? DevelopmentRoot)
{
    /// <summary>Installed builds before R2 kept their data next to the program; it is moved from here once.</summary>
    public string? LegacyDataDirectory { get; init; }

    public string? LegacyBackupDirectory { get; init; }

    /// <summary>
    /// True for folders chosen for a check (the override, or an installed build whose local application data was
    /// redirected by the installer test); automatic checks run only there, never on the user's library.
    /// </summary>
    public bool Throwaway { get; init; }
}

/// <summary>
/// Works out the data folder (R1). Development builds, wherever they are exported inside the repository, share the
/// persistent <c>user-data</c> folder at the repository root, found through the marker file committed there, so a new
/// build needs no copying and cleaning <c>build/</c> never touches the user's library. Outside a repository the data
/// stays next to the program, as before, in a distributed portable folder; an installed build (R2) keeps it in the
/// user's local application data.
/// </summary>
public static class DataLocations
{
    /// <summary>The file at the repository root that marks a development checkout.</summary>
    public const string DevelopmentMarker = ".project-launcher-dev-root";

    /// <summary>The persistent data folder of development builds, at the repository root, outside Git.</summary>
    public const string DevelopmentFolder = "user-data";

    /// <summary>The data folder next to a distributed program.</summary>
    public const string ProgramFolder = "data";

    public const string BackupFolder = "backups";

    /// <summary>The environment variable that points the launcher to another data folder.</summary>
    public const string OverrideVariable = "PROJECT_LAUNCHER_DATA";

    /// <summary>The file the installer writes next to the program: this copy is installed, not portable.</summary>
    public const string InstallMarker = "project-launcher-install.ini";

    /// <summary>The folder of an installed build's data inside the local application data.</summary>
    public const string InstalledFolder = "Project Launcher";

    /// <summary>Redirects the local application data of an installed build, only for the installer test.</summary>
    public const string LocalAppDataVariable = "PROJECT_LAUNCHER_LOCALAPPDATA";

    /// <summary>How many folders above the program the repository root is looked for.</summary>
    public const int SearchDepth = 6;

    /// <param name="executablePath">The running program: the exported launcher or, in the editor, the engine.</param>
    /// <param name="overrideDirectory">The value of <see cref="OverrideVariable"/>, if any.</param>
    /// <param name="localAppData">The user's local application data folder, for installed builds.</param>
    /// <param name="redirectedLocalAppData">The value of <see cref="LocalAppDataVariable"/>, if any (installer test).</param>
    public static DataLocation Resolve(string executablePath, string? overrideDirectory, string? localAppData = null,
        string? redirectedLocalAppData = null)
    {
        if (!string.IsNullOrWhiteSpace(overrideDirectory))
        {
            string data = Path.GetFullPath(overrideDirectory);
            return new(data, Path.Combine(Path.GetDirectoryName(data) ?? data, BackupFolder), DataLocationKind.Override, null) { Throwaway = true };
        }
        string programFolder = Path.GetDirectoryName(Path.GetFullPath(executablePath))
            ?? throw new ArgumentException("The program path has no folder.", nameof(executablePath));
        // An installed copy is never a development build, even when it is installed inside the repository (installer test).
        if (File.Exists(Path.Combine(programFolder, InstallMarker)))
        {
            bool redirected = !string.IsNullOrWhiteSpace(redirectedLocalAppData);
            string local = redirected ? redirectedLocalAppData! : localAppData
                ?? throw new ArgumentException("An installed build needs the local application data folder.", nameof(localAppData));
            string home = Path.Combine(Path.GetFullPath(local), InstalledFolder);
            return new(Path.Combine(home, ProgramFolder), Path.Combine(home, BackupFolder), DataLocationKind.Installed, null)
            {
                LegacyDataDirectory = Path.Combine(programFolder, ProgramFolder),
                LegacyBackupDirectory = Path.Combine(programFolder, BackupFolder),
                Throwaway = redirected
            };
        }
        if (FindDevelopmentRoot(programFolder) is { } root)
            return new(Path.Combine(root, DevelopmentFolder), Path.Combine(root, BackupFolder), DataLocationKind.Development, root);
        return new(Path.Combine(programFolder, ProgramFolder), Path.Combine(programFolder, BackupFolder), DataLocationKind.Program, null);
    }

    /// <summary>The repository root above <paramref name="folder"/> (itself included), or null outside a repository.</summary>
    public static string? FindDevelopmentRoot(string folder)
    {
        var current = new DirectoryInfo(Path.GetFullPath(folder));
        for (int level = 0; current is not null && level <= SearchDepth; level++, current = current.Parent)
        {
            if (File.Exists(Path.Combine(current.FullName, DevelopmentMarker)))
                return current.FullName;
        }
        return null;
    }

    /// <summary>
    /// True when an installed build still has its data next to the program (installed before R2) and nothing has been
    /// moved yet: the library is moved once, and a library already in the new place is never replaced.
    /// </summary>
    public static bool NeedsLegacyMove(DataLocation location) =>
        location.Kind == DataLocationKind.Installed && location.LegacyDataDirectory is { } legacy
        && File.Exists(Path.Combine(legacy, UserDataMigration.DatabaseFile))
        && !File.Exists(Path.Combine(location.DataDirectory, UserDataMigration.DatabaseFile))
        && (!Directory.Exists(location.DataDirectory) || !Directory.EnumerateFileSystemEntries(location.DataDirectory).Any());

    /// <summary>
    /// Moves an installed build's data from next to the program to its persistent place. The database is copied and
    /// checked by <see cref="UserDataMigration"/>, the backups are copied when the new place has none, and the old
    /// folders are kept untouched as a fallback.
    /// </summary>
    public static DataMigrationReport? MoveLegacyData(DataLocation location)
    {
        if (!NeedsLegacyMove(location))
            return null;
        var report = UserDataMigration.Migrate(location.LegacyDataDirectory!, location.DataDirectory);
        if (location.LegacyBackupDirectory is { } oldBackups && Directory.Exists(oldBackups) && !Directory.Exists(location.BackupDirectory))
        {
            foreach (string file in Directory.EnumerateFiles(oldBackups, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(location.BackupDirectory, Path.GetRelativePath(oldBackups, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }
        }
        return report;
    }

    /// <summary>
    /// True when the command line asks for an automatic check, measurement or verification. Those must run on a
    /// throwaway folder chosen with <see cref="OverrideVariable"/>, never on the user's library.
    /// </summary>
    public static bool IsAutomatedRun(IEnumerable<string> arguments) => arguments.Any(argument => argument is
        "--controller-smoke" or "--startup-smoke" or "--benchmark" or "--youtube-live-check");
}
