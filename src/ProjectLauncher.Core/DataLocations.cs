namespace ProjectLauncher.Core;

/// <summary>How the launcher found its data folder.</summary>
public enum DataLocationKind
{
    /// <summary>The <c>PROJECT_LAUNCHER_DATA</c> variable chose it: tests, measurements and checks use throwaway folders.</summary>
    Override,

    /// <summary>A development build inside the repository: the persistent <c>user-data</c> folder at its root.</summary>
    Development,

    /// <summary>A distributed portable or installed build: the <c>data</c> folder next to the program.</summary>
    Program
}

/// <summary>Where the launcher keeps its data and its backups.</summary>
public sealed record DataLocation(string DataDirectory, string BackupDirectory, DataLocationKind Kind, string? DevelopmentRoot);

/// <summary>
/// Works out the data folder (R1). Development builds, wherever they are exported inside the repository, share the
/// persistent <c>user-data</c> folder at the repository root, found through the marker file committed there, so a new
/// build needs no copying and cleaning <c>build/</c> never touches the user's library. Outside a repository the data
/// stays next to the program, as before: the distributed portable folder or the installation folder.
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

    /// <summary>How many folders above the program the repository root is looked for.</summary>
    public const int SearchDepth = 6;

    /// <param name="executablePath">The running program: the exported launcher or, in the editor, the engine.</param>
    /// <param name="overrideDirectory">The value of <see cref="OverrideVariable"/>, if any.</param>
    public static DataLocation Resolve(string executablePath, string? overrideDirectory)
    {
        if (!string.IsNullOrWhiteSpace(overrideDirectory))
        {
            string data = Path.GetFullPath(overrideDirectory);
            return new(data, Path.Combine(Path.GetDirectoryName(data) ?? data, BackupFolder), DataLocationKind.Override, null);
        }
        string programFolder = Path.GetDirectoryName(Path.GetFullPath(executablePath))
            ?? throw new ArgumentException("The program path has no folder.", nameof(executablePath));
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
    /// True when the command line asks for an automatic check, measurement or verification. Those must run on a
    /// throwaway folder chosen with <see cref="OverrideVariable"/>, never on the user's library.
    /// </summary>
    public static bool IsAutomatedRun(IEnumerable<string> arguments) => arguments.Any(argument => argument is
        "--controller-smoke" or "--startup-smoke" or "--benchmark" or "--youtube-live-check");
}
