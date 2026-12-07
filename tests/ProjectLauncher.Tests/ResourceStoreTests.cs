using System.Buffers.Binary;
using System.Security.Cryptography;
using ProjectLauncher.Core;
using Xunit;
using Xunit.Abstractions;

namespace ProjectLauncher.Tests;

public sealed class ResourceStoreTests(ITestOutputHelper output) : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-media-test-");
    private string Local(string name) => Path.Combine(_temp.FullName, name);

    [Fact]
    public async Task SharedBytesSurviveReplacementAndLastReferenceControlsCleanup()
    {
        var database = new LauncherDatabase(Local("library.sqlite"));
        long first = Game(database, "One", "First");
        long second = Game(database, "Two", "Second");
        var resources = database.Resources;
        string input = Fixture("asset.png", [1, 2, 3, 4]);
        string alternative = Fixture("alt.png", [5, 6, 7]);

        await Task.WhenAll(
            Task.Run(() => resources.Import(first, ResourceKind.Icon, input)),
            Task.Run(() => resources.Import(second, ResourceKind.Background, input)),
            Task.Run(() => resources.Import(second, ResourceKind.Logo, input)));
        Assert.Equal(new ResourceUsage(4, 1, 0), resources.Usage());
        Assert.Equal(new ResourceUsage(4, 1, 0), resources.Usage(platform: "second"));
        Assert.Equal(new ResourceUsage(0, 0, 0), resources.Usage(LauncherInterface.Shelf, gameId: first));
        Assert.Single(Directory.EnumerateFiles(Local("media/objects")));

        resources.Import(first, ResourceKind.Icon, alternative);
        Assert.Equal(new ResourceUsage(7, 2, 0), resources.Usage());
        resources.Remove(second, ResourceKind.Logo, 0);
        Assert.Equal(2, Directory.EnumerateFiles(Local("media/objects")).Count());
        resources.Remove(second, ResourceKind.Background, 0);
        Assert.Equal(new ResourceUsage(3, 1, 0), resources.Usage());
        Assert.Single(Directory.EnumerateFiles(Local("media/objects")));
        Assert.True(File.Exists(input));
    }

    [Fact]
    public void DisablingResourcesCanKeepFilesOrRemoveOnlyAssociationsUnusedByOtherProfiles()
    {
        var database = new LauncherDatabase(Local("library.sqlite"));
        var defaults = new ProfileSettings(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid);
        long first = database.Profiles.CreateAndActivate("First", defaults);
        long second = database.Profiles.CreateAndActivate("Second", defaults);
        long game = Game(database, "Game", "Windows");
        string source = Fixture("shared.png", [1, 2, 3]);
        database.Resources.Import(game, ResourceKind.Icon, source);
        database.Resources.Import(game, ResourceKind.Logo, source);
        var disabled = defaults with
        {
            Resources = new ResourcePreferences(ResourcePreferences.AllKinds & ~ResourcePreferences.Bit(ResourceKind.Icon))
        };
        database.Profiles.UpdateSettings(first, disabled, cleanDisabledResources: true);
        Assert.Equal(2, database.Resources.List(game).Count);
        Assert.Equal(3, database.Resources.Usage(preferences: disabled.Resources).Bytes);
        Assert.Equal(3, database.Resources.Usage(kind: ResourceKind.Icon).Bytes);
        database.Profiles.UpdateSettings(second, disabled);
        Assert.Equal(2, database.Resources.List(game).Count);
        database.Profiles.UpdateSettings(second, defaults);
        database.Profiles.UpdateSettings(second, disabled, cleanDisabledResources: true);
        Assert.Equal(ResourceKind.Logo, Assert.Single(database.Resources.List(game)).Kind);
        Assert.Equal(new ResourceUsage(3, 1, 0), database.Resources.Usage());
        Assert.True(File.Exists(source));
    }

    [Fact]
    public void ResourceCollectionsKeepDistinctItemsAndUnsupportedFilesAreRejected()
    {
        var database = new LauncherDatabase(Local("library.sqlite"));
        long game = Game(database, "Game", "Console");
        var resources = database.Resources;
        var first = Fixture("one.png", [1, 2]);
        var second = Fixture("two.png", [3, 4]);
        resources.Import(game, ResourceKind.Screenshot, first);
        resources.Import(game, ResourceKind.Screenshot, first);
        resources.Import(game, ResourceKind.Screenshot, second);
        Assert.Equal(2, resources.List(game).Count);
        Assert.Throws<ArgumentException>(() => resources.Import(game, ResourceKind.Manual, Fixture("wrong.exe", [8, 9])));
        Assert.Throws<InvalidDataException>(() => resources.Import(game, ResourceKind.Screenshot, Fixture("empty.png", [])));
        Assert.Equal(new ResourceUsage(4, 2, 0), resources.Usage(kind: ResourceKind.Screenshot));
    }

    [Fact]
    public void ImageEditsPreserveOriginalAndTrackSharedBytesUntilTheLastEditIsRemoved()
    {
        var database = new LauncherDatabase(Local("library.sqlite"));
        long first = Game(database, "One", "First");
        long second = Game(database, "Two", "Second");
        var resources = database.Resources;
        byte[] original = [1, 2, 3];
        byte[] edited = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aEe0AAAAASUVORK5CYII=");
        string input = Fixture("original.webp", original);
        resources.Import(first, ResourceKind.Icon, input);
        resources.Import(second, ResourceKind.Icon, input);
        var firstSource = resources.ReadImageForEdit(first, ResourceKind.Icon, 0)!;
        var secondSource = resources.ReadImageForEdit(second, ResourceKind.Icon, 0)!;

        Assert.True(resources.SaveImageEdit(first, ResourceKind.Icon, 0, firstSource, edited));
        Assert.True(resources.SaveImageEdit(second, ResourceKind.Icon, 0, secondSource, edited));
        Assert.False(resources.RestoreOriginalImage(first, ResourceKind.Icon, 0, firstSource));
        Assert.Equal(new ResourceUsage(original.Length + edited.Length, 2, 0), resources.Usage());
        Assert.Equal(edited, resources.ReadPresentationImage(first, ResourceKind.Icon)!.Bytes);
        Assert.True(Assert.Single(resources.List(first)).Edited);

        var firstEdit = resources.ReadImageForEdit(first, ResourceKind.Icon, 0)!;
        Assert.True(resources.RestoreOriginalImage(first, ResourceKind.Icon, 0, firstEdit));
        Assert.Equal(original, resources.ReadPresentationImage(first, ResourceKind.Icon)!.Bytes);
        Assert.Equal(edited, resources.ReadPresentationImage(second, ResourceKind.Icon)!.Bytes);
        string replacement = Fixture("replacement.png", [4, 5]);
        resources.Import(second, ResourceKind.Icon, replacement);
        Assert.False(Assert.Single(resources.List(second)).Edited);
        Assert.False(resources.SaveImageEdit(second, ResourceKind.Icon, 0, secondSource, edited));
        Assert.Equal(new ResourceUsage(5, 2, 0), resources.Usage());
        Assert.Equal(original, File.ReadAllBytes(input));
    }

    [Fact]
    public void SplitCoverRequiresCurrentSourceAndKeepsExistingPartsUntilReplacementIsApproved()
    {
        var database = new LauncherDatabase(Local("library.sqlite"));
        long game = Game(database, "Cover", "Console");
        var resources = database.Resources;
        byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aEe0AAAAASUVORK5CYII=");
        resources.Import(game, ResourceKind.FullCover, Fixture("cover.png", [1, 2, 3]));
        resources.Import(game, ResourceKind.FrontCover, Fixture("front.png", [5, 6]));
        var source = resources.ReadImageForEdit(game, ResourceKind.FullCover, 0)!;

        Assert.Throws<ArgumentException>(() => resources.SaveCoverParts(game, source, png, [], png, replaceExisting: true));
        Assert.False(resources.SaveCoverParts(game, source, png, png, png, replaceExisting: false));
        Assert.Equal(2, resources.List(game).Count);
        Assert.Equal(new byte[] { 5, 6 }, resources.ReadPresentationImage(game, ResourceKind.FrontCover)!.Bytes);
        resources.Import(game, ResourceKind.FullCover, Fixture("replacement.png", [4]));
        Assert.False(resources.SaveCoverParts(game, source, png, png, png, replaceExisting: true));
        source = resources.ReadImageForEdit(game, ResourceKind.FullCover, 0)!;

        Assert.True(resources.SaveCoverParts(game, source, png, png, png, replaceExisting: true));
        Assert.Equal(4, resources.List(game).Count);
        Assert.Equal(new byte[] { 4 }, resources.ReadPresentationImage(game, ResourceKind.FullCover)!.Bytes);
        Assert.Equal(new ResourceUsage(png.Length + 1, 2, 0), resources.Usage());
    }

    [Fact]
    public void PresentationCacheUsesContentAndSizeAndCleansOnlyItsOwnFiles()
    {
        var database = new LauncherDatabase(Local("library.sqlite"));
        long first = Game(database, "First", "Console");
        long second = Game(database, "Second", "Console");
        string image = Fixture("source.png", [1, 2, 3]);
        database.Resources.Import(first, ResourceKind.Icon, image);
        database.Resources.Import(second, ResourceKind.Icon, image);
        var source = database.Resources.FindPresentationSource(first, ResourceKind.Icon)!;
        var same = database.Resources.FindPresentationSource(second, ResourceKind.Icon)!;
        var cache = database.Presentation;
        byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aEe0AAAAASUVORK5CYII=");
        int generation = cache.Generation;
        cache.Write(source, 1, png, generation);
        Assert.Equal(png, cache.Read(same, 1));
        Assert.Null(cache.Read(same, 2));
        Assert.Equal(1, cache.Inspect().Files);

        string directory = Local("cache/presentation-v1");
        string entry = Directory.GetFiles(directory).Single();
        File.SetLastWriteTimeUtc(entry, DateTime.UtcNow.AddDays(-31));
        Assert.Equal(1, cache.RemoveExpired().Files);
        Assert.Null(cache.Read(same, 1));
        cache.Write(source, 1, png, generation);
        File.WriteAllBytes(entry, new byte[64]);
        Assert.Null(cache.Read(source, 1));
        Directory.CreateDirectory(Local("cache/downloads"));
        string partial = Fixture("cache/downloads/partial", [4]);
        string other = Fixture("cache/presentation-v1/custom.bin", [5]);
        Assert.Equal(1, cache.Clear().Files);
        cache.Write(source, 1, png, generation);
        Assert.Null(cache.Read(source, 1));
        Assert.True(File.Exists(partial));
        Assert.True(File.Exists(other));
        Assert.Equal(new byte[] { 1, 2, 3 }, database.Resources.ReadPresentationSource(source)!.Bytes);
    }

    [Fact]
    public void ManagedCompressionRetainsEveryOriginalByteAndReportsSavingsOnce()
    {
        var database = new LauncherDatabase(Local("library.sqlite"));
        long first = Game(database, "First", "Console");
        long second = Game(database, "Second", "Console");
        const int width = 256;
        const int height = 192;
        byte[] bmp = new byte[54 + width * height * 3];
        bmp[0] = (byte)'B';
        bmp[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(2), bmp.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(10), 54);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(14), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(18), width);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(22), height);
        BinaryPrimitives.WriteUInt16LittleEndian(bmp.AsSpan(26), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(bmp.AsSpan(28), 24);
        bmp.AsSpan(54).Fill(0x7f);
        string imported = Fixture("cover.bmp", bmp);
        database.Resources.Import(first, ResourceKind.Background, imported);
        database.Resources.Import(second, ResourceKind.Background, imported);

        var stored = new FileInfo(Assert.Single(Directory.EnumerateFiles(Local("media/objects"))));
        Assert.Equal(Convert.ToHexString(SHA256.HashData(bmp)), stored.Name);
        Assert.Equal(bmp, File.ReadAllBytes(stored.FullName));
        Assert.Equal(bmp, database.Resources.ReadPresentationImage(second, ResourceKind.Background)!.Bytes);
        Assert.Equal(bmp, File.ReadAllBytes(imported));
        var storage = database.Resources.Usage();
        output.WriteLine($"Managed compression: {storage.Bytes} logical bytes; {storage.CompressionSavings} bytes saved.");
        Assert.Equal(bmp.Length, storage.Bytes);
        Assert.Equal(1, storage.UniqueFiles);
        Assert.Equal(storage.CompressionSavings, database.Resources.Usage(gameId: first).CompressionSavings);
        if (stored.Attributes.HasFlag(FileAttributes.Compressed))
            Assert.InRange(storage.CompressionSavings, 1, bmp.Length - 1);
        else
            Assert.Equal(0, storage.CompressionSavings);
        database.Resources.Remove(first, ResourceKind.Background, 0);
        Assert.True(File.Exists(stored.FullName));
        database.Resources.Remove(second, ResourceKind.Background, 0);
        Assert.False(File.Exists(stored.FullName));
        Assert.Equal(bmp, File.ReadAllBytes(imported));
    }

    [Fact]
    public void PortableStorageKeepsImageHashAndRepairsCorruptObjectsOnReimport()
    {
        var database = new LauncherDatabase(Local("library.sqlite"));
        long first = Game(database, "First", "Console");
        long second = Game(database, "Second", "Console");
        database.Resources.PreferPortableCompression = true;
        byte[] image = Enumerable.Repeat((byte)0x6b, 180 * 1024).ToArray();
        string input = Fixture("image.bmp", image);
        database.Resources.Import(first, ResourceKind.Background, input);
        database.Resources.Import(second, ResourceKind.Background, input);
        string stored = Assert.Single(Directory.EnumerateFiles(Local("media/objects")));
        var encoded = File.ReadAllBytes(stored);
        Assert.True(encoded.AsSpan().StartsWith("PLMEDIA1"u8));
        Assert.Equal(Convert.ToHexString(SHA256.HashData(image)), Path.GetFileName(stored));
        Assert.Equal(image.Length - encoded.Length, database.Resources.Usage().CompressionSavings);
        Assert.Equal(image, database.Resources.ReadPresentationImage(first, ResourceKind.Background)!.Bytes);
        Assert.Equal(image, File.ReadAllBytes(input));

        encoded[16] ^= 0xff;
        File.WriteAllBytes(stored, encoded);
        Assert.Null(database.Resources.ReadPresentationImage(first, ResourceKind.Background));
        database.Resources.Import(first, ResourceKind.Background, input);
        var reopened = new LauncherDatabase(Local("library.sqlite"));
        Assert.True(reopened.Resources.PreferPortableCompression);
        Assert.Equal(image, reopened.Resources.ReadPresentationImage(second, ResourceKind.Background)!.Bytes);
        reopened.Resources.Remove(first, ResourceKind.Background, 0);
        Assert.True(File.Exists(stored));
        reopened.Resources.Remove(second, ResourceKind.Background, 0);
        Assert.False(File.Exists(stored));
    }

    [Fact]
    public void PortableModeOptimizesLegacyCopiesAndLeavesIncompressibleDataRaw()
    {
        var database = new LauncherDatabase(Local("library.sqlite"));
        long game = Game(database, "Fixture", "Console");
        byte[] compressible = Enumerable.Repeat((byte)0x45, 128 * 1024).ToArray();
        string legacy = Fixture("legacy.bmp", compressible);
        database.Resources.Import(game, ResourceKind.Background, legacy);
        database.Resources.PreferPortableCompression = true;
        byte[] random = new byte[128 * 1024];
        new Random(218).NextBytes(random);
        database.Resources.Import(game, ResourceKind.Icon, Fixture("random.bmp", random));
        string raw = Local("media/objects/" + Convert.ToHexString(SHA256.HashData(random)));
        Assert.Equal(random, File.ReadAllBytes(raw));

        var optimized = database.Resources.OptimizeStoredResources();
        Assert.Equal(1, optimized.Files);
        Assert.True(optimized.Bytes > 0);
        Assert.Equal(compressible, database.Resources.ReadPresentationImage(game, ResourceKind.Background)!.Bytes);
        Assert.Equal(0, database.Resources.OptimizeStoredResources().Files);
        Assert.Equal(random, File.ReadAllBytes(raw));
    }

    [Fact]
    public void ManualsOpenAsPagesFromImagesAndComicArchives()
    {
        var database = new LauncherDatabase(Local("library.sqlite"));
        long game = Game(database, "Manual fixture", "Console");
        Assert.Null(database.Resources.OpenManual(game));
        byte[] Page(byte value) => Enumerable.Repeat(value, 64 * 1024).ToArray();
        string archive = Local("manual.cbz");
        using (var zip = System.IO.Compression.ZipFile.Open(archive, System.IO.Compression.ZipArchiveMode.Create))
        {
            foreach (var (name, value) in new[] { ("pages/page10.png", (byte)3), ("pages/Page2.jpg", (byte)2), ("pages/page1.png", (byte)1),
                         ("notes.txt", (byte)9), ("__MACOSX/pages/page0.png", (byte)9) })
            {
                using var entry = zip.CreateEntry(name, System.IO.Compression.CompressionLevel.NoCompression).Open();
                entry.Write(Page(value));
            }
        }
        // The compressed portable copy cannot seek, so it exercises the temporary archive path too.
        database.Resources.PreferPortableCompression = true;
        database.Resources.Import(game, ResourceKind.Manual, archive);
        byte[] archiveBytes = File.ReadAllBytes(archive);
        Assert.True(new FileInfo(Local("media/objects/" + Convert.ToHexString(SHA256.HashData(archiveBytes)))).Length < archiveBytes.Length);
        using (var manual = database.Resources.OpenManual(game)!)
        {
            Assert.True(manual.Supported);
            Assert.Equal(3, manual.PageCount);
            Assert.Equal([1, 2, 3], Enumerable.Range(0, 3).Select(index => manual.ReadPage(index)!.Bytes[0]));
            Assert.Equal(".jpg", manual.ReadPage(1)!.Extension);
            Assert.Throws<ArgumentOutOfRangeException>(() => manual.ReadPage(3));
        }

        database.Resources.Import(game, ResourceKind.Manual, Fixture("manual.png", Page(7)));
        using (var single = database.Resources.OpenManual(game)!)
            Assert.Equal((1, (byte)7), (single.PageCount, single.ReadPage(0)!.Bytes[0]));
        database.Resources.Import(game, ResourceKind.Manual, Fixture("manual.pdf", "%PDF-1.4"u8.ToArray()));
        using (var pdf = database.Resources.OpenManual(game)!)
            Assert.Equal((false, 0), (pdf.Supported, pdf.PageCount));
        string empty = Local("empty.cbz");
        using (var zip = System.IO.Compression.ZipFile.Open(empty, System.IO.Compression.ZipArchiveMode.Create))
            zip.CreateEntry("readme.txt");
        database.Resources.Import(game, ResourceKind.Manual, empty);
        Assert.Throws<InvalidDataException>(() => database.Resources.OpenManual(game));
    }

    [Fact]
    public void PdfRendersBothOrientationsAndEachProfileResumesIndependently()
    {
        var database = new LauncherDatabase(Local("library.sqlite"));
        var settings = new ProfileSettings(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid);
        long first = database.Profiles.CreateAndActivate("First", settings);
        long second = database.Profiles.CreateAndActivate("Second", settings);
        long game = Game(database, "PDF", "Console");
        database.Resources.PreferPortableCompression = true;
        var renderer = new Pdf.Windows.WindowsPdfRenderer();
        database.Resources.Import(game, ResourceKind.Manual, Fixture("book.pdf", Fixtures.ManualPdfFixture.TwoPages()));
        using var manual = database.Resources.OpenManual(game, renderer)!;
        Assert.Equal(2, manual.PageCount);
        for (int index = 0; index < 2; index++)
        {
            var image = manual.ReadPage(index, 200)!;
            Assert.Equal(".png", image.Extension);
            Assert.Equal(index == 0 ? 100 : 200, BinaryPrimitives.ReadInt32BigEndian(image.Bytes.AsSpan(16)));
            Assert.Equal(index == 0 ? 200 : 100, BinaryPrimitives.ReadInt32BigEndian(image.Bytes.AsSpan(20)));
        }
        database.Resources.SaveManualPage(first, game, 1);
        var reopened = new LauncherDatabase(Local("library.sqlite"));
        Assert.Equal(1, reopened.Resources.GetManualPage(first, game));
        Assert.Equal(0, reopened.Resources.GetManualPage(second, game));
        database.Resources.Import(game, ResourceKind.Manual, Fixture("broken.pdf", "invalid"u8.ToArray()));
        Assert.Throws<InvalidDataException>(() => database.Resources.OpenManual(game, renderer));
    }

    [Fact]
    public void OptimizingExistingResourcesKeepsBytesAndReferences()
    {
        var database = new LauncherDatabase(Local("library.sqlite"));
        long first = Game(database, "First", "Console");
        long second = Game(database, "Second", "Console");
        byte[] bytes = Enumerable.Repeat((byte)0x42, 256 * 1024).ToArray();
        string file = Fixture("manual.pdf", bytes);
        database.Resources.Import(first, ResourceKind.Manual, file);
        database.Resources.Import(second, ResourceKind.Manual, file);
        string stored = Assert.Single(Directory.EnumerateFiles(Local("media/objects")));
        bool supported = File.GetAttributes(stored).HasFlag(FileAttributes.Compressed);
        string uncompressed = Fixture("legacy-copy", bytes);
        File.Move(uncompressed, stored, overwrite: true);
        Assert.Equal(0, database.Resources.Usage().CompressionSavings);
        var result = database.Resources.OptimizeStoredResources();
        Assert.Equal(bytes, File.ReadAllBytes(stored));
        Assert.Equal(bytes, File.ReadAllBytes(file));
        Assert.Equal(1, database.Resources.Usage().UniqueFiles);
        Assert.Single(database.Resources.List(first));
        Assert.Single(database.Resources.List(second));
        Assert.Equal(0, database.Resources.OptimizeStoredResources().Files);
        if (supported)
        {
            Assert.Equal(1, result.Files);
            Assert.InRange(result.Bytes, 1, bytes.Length - 1);
            Assert.Equal(result.Bytes, database.Resources.Usage().CompressionSavings);
        }
    }

    [Fact]
    public void BackupKeepsResourceAssociationsAndDoesNotIncludeFiles()
    {
        var source = new LauncherDatabase(Local("source/library.sqlite"));
        long game = Game(source, "Game", "Console");
        string input = Fixture("manual.pdf", [1, 2, 3]);
        source.Resources.Import(game, ResourceKind.Manual, input);
        string backup = Local("media.plbackup");
        source.Backups.Export(backup);

        var destination = new LauncherDatabase(Local("destination/library.sqlite"));
        destination.Backups.Restore(backup);
        Assert.False(Assert.Single(destination.Resources.List(game)).Present);
        Assert.Equal(new ResourceUsage(0, 0, 1), destination.Resources.Usage());
        destination.Resources.Import(game, ResourceKind.Manual, input);
        Assert.Equal(new ResourceUsage(3, 1, 0), destination.Resources.Usage());

        destination.Backups.Reset();
        Assert.Empty(destination.Resources.List(game));
        Assert.Empty(Directory.EnumerateFiles(Local("destination/media/objects")));
        Assert.True(Assert.Single(source.Resources.List(game)).Present);
        Assert.True(File.Exists(input));
    }

    private long Game(LauncherDatabase database, string name, string platform)
    {
        database.Library.Import(new GameImport(GameSource.Cloud, "https://example.com/" + name, platform, Title: name));
        return Assert.Single(database.Library.ListPage(name).Entries).Id;
    }

    private string Fixture(string name, byte[] bytes)
    {
        string path = Local(name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    public void Dispose() => _temp.Delete(recursive: true);
}
