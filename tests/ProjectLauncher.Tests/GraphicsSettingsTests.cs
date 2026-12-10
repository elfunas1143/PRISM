using System.Buffers.Binary;
using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class GraphicsSettingsTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("project-launcher-graphics-");

    [Fact]
    public void HighIsTheDefaultAndEachProfileScalesItsOptions()
    {
        Assert.Equal(GraphicsPreset.High, GraphicsPreferences.Default.Preset);
        Assert.Equal(GraphicsPreferences.Default, GraphicsPreferences.For(GraphicsPreset.High));
        var low = GraphicsPreferences.For(GraphicsPreset.Low);
        var ultra = GraphicsPreferences.For(GraphicsPreset.Ultra);
        Assert.Equal(ShadowQuality.Off, low.Shadows);
        Assert.Equal(AntiAliasing.Fxaa, low.AntiAliasing);
        Assert.False(low.Reflections);
        Assert.True(low.TextureMax < GraphicsPreferences.Default.TextureMax && GraphicsPreferences.Default.TextureMax < ultra.TextureMax);
        Assert.True(low.Anisotropy < ultra.Anisotropy);
        // Spines are never loaded bigger than they can be seen.
        Assert.Equal(512, low.SpineMax);
        Assert.Equal(1024, ultra.SpineMax);
        foreach (var preset in new[] { GraphicsPreset.Low, GraphicsPreset.Medium, GraphicsPreset.High, GraphicsPreset.Ultra })
            Assert.Equal(preset, GraphicsPreferences.For(preset, 512).Matching());
    }

    [Fact]
    public void AnIndividualChangeMakesItCustomAndInvalidValuesFallBack()
    {
        var changed = (GraphicsPreferences.Default with { Reflections = false }).Recomputed();
        Assert.Equal(GraphicsPreset.Custom, changed.Preset);
        Assert.Equal(GraphicsPreset.High, (changed with { Reflections = true }).Recomputed().Preset);
        var invalid = new GraphicsPreferences { Anisotropy = 3, TextureMax = 77, CacheMb = 5, Shadows = (ShadowQuality)9 }.Validated();
        Assert.Equal(GraphicsPreferences.Default, invalid);
    }

    [Fact]
    public void TheSettingsBelongToTheComputerAndPersist()
    {
        var database = new LauncherDatabase(Path.Combine(_directory.FullName, "data.sqlite"));
        Assert.Equal(GraphicsPreferences.Default, database.GetGraphicsPreferences());
        var saved = GraphicsPreferences.For(GraphicsPreset.Low, 256);
        database.SaveGraphicsPreferences(saved);
        Assert.Equal(saved, database.GetGraphicsPreferences());
        database.SaveGraphicsPreferences((saved with { AntiAliasing = AntiAliasing.Msaa8 }).Recomputed());
        Assert.Equal(GraphicsPreset.Custom, database.GetGraphicsPreferences().Preset);
    }

    [Fact]
    public void TheImageCacheIsTrimmedToItsLimitKeepingTheMostRecent()
    {
        var database = new LauncherDatabase(Path.Combine(_directory.FullName, "data.sqlite"));
        var cache = database.Presentation;
        var sources = Enumerable.Range(0, 4).Select(index => new PresentationSource(new string((char)('a' + index), 64), 10, ".png")).ToList();
        foreach (var source in sources)
            cache.Write(source, 64, Png(64, 4000), cache.Generation);
        // The oldest two were used least recently.
        var folder = Path.Combine(_directory.FullName, "cache", "presentation-v1");
        var files = Directory.GetFiles(folder, "*.png").OrderBy(path => path).ToList();
        Assert.Equal(4, files.Count);
        for (int index = 0; index < files.Count; index++)
            File.SetLastWriteTimeUtc(files[index], DateTime.UtcNow.AddHours(-10 + index));
        var removed = cache.Trim(2 * 4000 + 100);
        Assert.Equal(2, removed.Files);
        Assert.Null(cache.Read(sources[0], 64));
        Assert.Null(cache.Read(sources[1], 64));
        Assert.NotNull(cache.Read(sources[2], 64));
        Assert.NotNull(cache.Read(sources[3], 64));
        Assert.Equal(0, cache.Trim(long.MaxValue).Files);
    }

    /// <summary>Bytes that pass for a cached PNG of <paramref name="size"/> pixels.</summary>
    private static byte[] Png(int size, int length)
    {
        var bytes = new byte[length];
        byte[] header = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82];
        header.CopyTo(bytes, 0);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(16), (uint)size);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(20), (uint)size);
        return bytes;
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
