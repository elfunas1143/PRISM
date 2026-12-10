using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class FileBrowsingTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("project-launcher-files-");

    [Fact]
    public void FoldersComeFirstThenTheWantedFilesByNameWithoutHiddenOnes()
    {
        Directory.CreateDirectory(Path.Combine(_directory.FullName, "zeta"));
        Directory.CreateDirectory(Path.Combine(_directory.FullName, "Alpha"));
        var hidden = Directory.CreateDirectory(Path.Combine(_directory.FullName, "secret"));
        hidden.Attributes |= FileAttributes.Hidden;
        File.WriteAllText(Path.Combine(_directory.FullName, "b.EXE"), "x");
        File.WriteAllText(Path.Combine(_directory.FullName, "a.lnk"), "x");
        File.WriteAllText(Path.Combine(_directory.FullName, "notes.txt"), "x");
        var listed = FileBrowsing.List(_directory.FullName, [".exe", ".lnk"], foldersOnly: false);
        Assert.Equal(FileBrowserEntryKind.Up, listed[0].Kind);
        Assert.Equal(_directory.Parent!.FullName, listed[0].Path);
        Assert.Equal(["Alpha", "zeta", "a.lnk", "b.EXE"], listed.Skip(1).Select(entry => entry.Name));
        Assert.Equal(1, listed.Single(entry => entry.Name == "a.lnk").Size);
        // Choosing a folder lists no files; no extension lists every file.
        Assert.DoesNotContain(FileBrowsing.List(_directory.FullName, [], foldersOnly: true), entry => entry.Kind == FileBrowserEntryKind.File);
        Assert.Equal(3, FileBrowsing.List(_directory.FullName, [], foldersOnly: false).Count(entry => entry.Kind == FileBrowserEntryKind.File));
    }

    [Fact]
    public void TheTopLevelListsTheDrivesAndAMissingFolderListsOnlyTheWayUp()
    {
        Assert.Contains(FileBrowsing.List(null, [], false), entry => entry.Kind == FileBrowserEntryKind.Drive && Directory.Exists(entry.Path));
        var missing = FileBrowsing.List(Path.Combine(_directory.FullName, "gone"), [], false);
        Assert.Equal(FileBrowserEntryKind.Up, Assert.Single(missing).Kind);
    }

    [Fact]
    public void SavesAddTheExtensionAndNeverLeaveTheFolder()
    {
        Assert.Equal(Path.Combine(_directory.FullName, "copy.plbackup"), FileBrowsing.SaveTarget(_directory.FullName, " copy ", ".plbackup"));
        Assert.Equal(Path.Combine(_directory.FullName, "copy.PLBACKUP"), FileBrowsing.SaveTarget(_directory.FullName, "copy.PLBACKUP", ".plbackup"));
        Assert.Null(FileBrowsing.SaveTarget(_directory.FullName, "..", ".plbackup"));
        Assert.Null(FileBrowsing.SaveTarget(_directory.FullName, "a/b", ".plbackup"));
        Assert.Null(FileBrowsing.SaveTarget(_directory.FullName, "  ", ".plbackup"));
        Assert.Equal([".png", ".jpg"], FileBrowsing.FromFilter("*.png, *.jpg"));
        Assert.Empty(FileBrowsing.FromFilter(null));
    }

    [Fact]
    public void LongPathsAreShortenedFromTheStartKeepingTheFolderShown()
    {
        Assert.Equal(@"C:\Juegos", FileBrowsing.ShortPath(@"C:\Juegos", 40));
        string shortened = FileBrowsing.ShortPath(@"C:\Users\Someone\Desktop\Projects\Launcher\build\gallery\Juegos de prueba", 40);
        Assert.True(shortened.Length <= 40, shortened);
        Assert.StartsWith(@"C:\…\", shortened);
        Assert.EndsWith(@"\gallery\Juegos de prueba", shortened);
        // A last folder longer than the limit is still shown whole.
        Assert.Equal(@"C:\…\" + new string('a', 50), FileBrowsing.ShortPath(@"C:\x\" + new string('a', 50), 20));
    }

    public void Dispose()
    {
        foreach (var folder in _directory.EnumerateDirectories("*", new EnumerationOptions { AttributesToSkip = 0, RecurseSubdirectories = true }))
            folder.Attributes = FileAttributes.Directory;
        _directory.Delete(recursive: true);
    }
}
