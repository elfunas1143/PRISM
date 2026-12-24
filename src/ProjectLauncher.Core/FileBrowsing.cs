namespace ProjectLauncher.Core;

public enum FileBrowserEntryKind { Up, Drive, Folder, File }

/// <summary>One row of the launcher's own file browser (R18).</summary>
public sealed record FileBrowserEntry(FileBrowserEntryKind Kind, string Path, string Name, long Size);

/// <summary>
/// What the launcher's own file browser lists (R18): it replaces Godot's file dialogs, which cannot be used with a
/// controller. Folders first, then the files with one of the wanted extensions, both by name; hidden and system
/// entries are left out, and a folder that cannot be read lists nothing instead of failing.
/// </summary>
public static class FileBrowsing
{
    /// <summary>The drives that are ready, for the top level.</summary>
    public static IReadOnlyList<FileBrowserEntry> Drives() =>
    [
        .. DriveInfo.GetDrives().Where(drive =>
        {
            try { return drive.IsReady; }
            catch (IOException) { return false; }
        }).Select(drive => new FileBrowserEntry(FileBrowserEntryKind.Drive, drive.RootDirectory.FullName,
            Label(drive), 0))
    ];

    private static string Label(DriveInfo drive)
    {
        string root = drive.Name.TrimEnd('\\');
        try
        {
            return drive.VolumeLabel.Length > 0 ? $"{drive.VolumeLabel} ({root})" : root;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return root;
        }
    }

    /// <param name="folder">The folder to list; null lists the drives.</param>
    /// <param name="extensions">Wanted extensions with their dot (".exe"); empty lists every file.</param>
    /// <param name="foldersOnly">For choosing a folder: no files are listed.</param>
    public static IReadOnlyList<FileBrowserEntry> List(string? folder, IReadOnlyCollection<string> extensions, bool foldersOnly)
    {
        if (folder is null)
            return Drives();
        var entries = new List<FileBrowserEntry>();
        var directory = new DirectoryInfo(folder);
        entries.Add(new FileBrowserEntry(FileBrowserEntryKind.Up, directory.Parent?.FullName ?? "", "..", 0));
        try
        {
            if (!directory.Exists)
                return entries;
            var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System };
            entries.AddRange(directory.EnumerateDirectories("*", options).OrderBy(child => child.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(child => new FileBrowserEntry(FileBrowserEntryKind.Folder, child.FullName, child.Name, 0)));
            if (!foldersOnly)
                entries.AddRange(directory.EnumerateFiles("*", options).Where(file => Matches(file.Name, extensions))
                    .OrderBy(file => file.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(file => new FileBrowserEntry(FileBrowserEntryKind.File, file.FullName, file.Name, SafeLength(file))));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        return entries;
    }

    /// <summary>
    /// A long path shortened from the start, so the folder being shown stays readable: the drive, an ellipsis and the
    /// last folders that fit in <paramref name="maximum"/> characters.
    /// </summary>
    public static string ShortPath(string path, int maximum)
    {
        if (path.Length <= maximum)
            return path;
        string root = Path.GetPathRoot(path) ?? "";
        var parts = path[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        string tail = parts[^1];
        for (int index = parts.Length - 2; index >= 0; index--)
        {
            string longer = parts[index] + Path.DirectorySeparatorChar + tail;
            if (root.Length + 2 + longer.Length > maximum)
                break;
            tail = longer;
        }
        return root + "…" + Path.DirectorySeparatorChar + tail;
    }

    public static bool Matches(string name, IReadOnlyCollection<string> extensions) =>
        extensions.Count == 0 || extensions.Any(extension => name.EndsWith(extension, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The file a save goes to: the name typed in the folder shown, with the wanted extension added when it is missing.
    /// Null for an empty name or one that tries to leave the folder.
    /// </summary>
    public static string? SaveTarget(string folder, string name, string extension)
    {
        name = name.Trim();
        if (name.Length == 0 || name is "." or ".." || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return null;
        if (extension.Length > 0 && !name.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            name += extension;
        return Path.Combine(folder, name);
    }

    /// <summary>Extensions from a Godot-style filter such as "*.png, *.jpg".</summary>
    public static IReadOnlyList<string> FromFilter(string? filter) =>
        filter is null ? [] : [.. filter.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.TrimStart('*')).Where(part => part.StartsWith('.') && part.Length > 1)];

    /// <summary>The free space of a drive, or null when it cannot be read.</summary>
    public static long? FreeSpace(string root)
    {
        try { return new DriveInfo(root).AvailableFreeSpace; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }

    /// <summary>When a file last changed, or null when it cannot be read.</summary>
    public static DateTime? Changed(string path)
    {
        try { return File.GetLastWriteTime(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>How many visible entries a folder holds, up to one more than <paramref name="limit"/>; null when it cannot be read.</summary>
    public static int? Count(string folder, int limit)
    {
        try { return Directory.EnumerateFileSystemEntries(folder, "*", new EnumerationOptions { AttributesToSkip = FileAttributes.Hidden | FileAttributes.System }).Take(limit + 1).Count(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return null; }
    }

    private static long SafeLength(FileInfo file)
    {
        try { return file.Length; }
        catch (IOException) { return 0; }
    }
}
