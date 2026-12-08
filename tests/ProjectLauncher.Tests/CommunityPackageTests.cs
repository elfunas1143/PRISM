using System.IO.Compression;
using System.Text;
using System.Text.Json;
using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class CommunityPackageTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "pl-packages-" + Guid.NewGuid().ToString("N"));

    public CommunityPackageTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private string Local(string name) => Path.Combine(_folder, name);

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];

    /// <summary>A minimal glTF 2.0 binary, optionally pointing at an external buffer.</summary>
    internal static byte[] Glb(string? bufferUri = null)
    {
        string json = bufferUri is null
            ? """{"asset":{"version":"2.0"},"scenes":[{"nodes":[]}],"scene":0}"""
            : $$"""{"asset":{"version":"2.0"},"buffers":[{"uri":"{{bufferUri}}","byteLength":4}]}""";
        while (json.Length % 4 != 0)
            json += " ";
        byte[] chunk = Encoding.UTF8.GetBytes(json);
        using var memory = new MemoryStream();
        using var writer = new BinaryWriter(memory);
        writer.Write(0x46546C67u);
        writer.Write(2u);
        writer.Write((uint)(12 + 8 + chunk.Length));
        writer.Write((uint)chunk.Length);
        writer.Write(0x4E4F534Au);
        writer.Write(chunk);
        writer.Flush();
        return memory.ToArray();
    }

    private static PackageManifest Manifest(string id = "studio.retro-pack", string version = "1.0.0", params PackageResource[] resources) =>
        new(id, "Retro pack", "Studio", version, "CC0-1.0", resources.Length > 0 ? resources :
            [
                new PackageResource(PackageResourceType.Model, "DVD", "models/dvd.glb", Format: "dvd-case"),
                new PackageResource(PackageResourceType.Television, "Portable", "models/tv.glb"),
                new PackageResource(PackageResourceType.Decoration, "Stars", "art/stars.png"),
                new PackageResource(PackageResourceType.Material, "Oak", Material: "wood", Color: "#8a6a44", Texture: "art/stars.png"),
                new PackageResource(PackageResourceType.Template, "Blue case", For: "virtual-case", Color: "#123456", TextColor: "#ffffff"),
                new PackageResource(PackageResourceType.Widget, "Clock", "widgets/clock.json")
            ], "Made by Studio for testing.");

    private static readonly string ClockWidget = new WidgetDefinition("Clock", 256, 128, "#10141c",
    [
        new WidgetElement("rect", 0, 0, 1, 0.2f, Color: "#f3ae65"),
        new WidgetElement("text", 0.05f, 0.3f, 0.9f, 0.5f, "{time}", 48, "#ffffff", "center"),
        new WidgetElement("image", 0.8f, 0.7f, 0.15f, 0.25f, File: "art/stars.png")
    ]).ToJson();

    private string Package(string name, PackageManifest manifest, Dictionary<string, byte[]>? files = null)
    {
        files ??= new()
        {
            ["models/dvd.glb"] = Glb(), ["models/tv.glb"] = Glb(), ["art/stars.png"] = Png,
            ["widgets/clock.json"] = Encoding.UTF8.GetBytes(ClockWidget)
        };
        string path = Local(name);
        PackageStore.Write(path, manifest, files);
        return path;
    }

    private static string RawPackage(string path, params (string Name, byte[] Data)[] entries)
    {
        using var stream = File.Create(path);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
        foreach (var (name, data) in entries)
        {
            using var entry = archive.CreateEntry(name).Open();
            entry.Write(data);
        }
        return path;
    }

    [Fact]
    public void APackageIsValidatedInstalledListedAndUninstalled()
    {
        var database = new LauncherDatabase(Local("data.sqlite"));
        string path = Package("retro.plpack", Manifest());
        Assert.Equal("Retro pack", database.Packages.Inspect(path).Name);
        Assert.Empty(database.Packages.List());

        var installed = database.Packages.Install(path);
        Assert.True(installed.Enabled);
        Assert.False(installed.Official);
        Assert.True(File.Exists(Path.Combine(installed.Folder, "models", "dvd.glb")));
        Assert.Equal("Made by Studio for testing.", new LauncherDatabase(Local("data.sqlite")).Packages.Get("studio.retro-pack")!.Manifest.Attribution);
        Assert.Single(database.Packages.Resources(PackageResourceType.Widget));

        // The same version again is refused; a newer one replaces it.
        Assert.Throws<PackageRejectedException>(() => database.Packages.Install(path));
        var newer = database.Packages.Install(Package("retro-2.plpack", Manifest(version: "1.1.0")));
        Assert.Equal("1.1.0", newer.Manifest.Version);
        Assert.False(Directory.Exists(installed.Folder + ".previous"));

        database.Packages.Uninstall("studio.retro-pack");
        Assert.Empty(database.Packages.List());
        Assert.False(Directory.Exists(installed.Folder));
    }

    [Fact]
    public void ResourcesResolveOnlyInsideEnabledPackages()
    {
        var database = new LauncherDatabase(Local("data.sqlite"));
        var package = database.Packages.Install(Package("retro.plpack", Manifest()));
        string reference = PackageStore.Reference(package.Id, "widgets/clock.json");
        Assert.Equal(Path.Combine(package.Folder, "widgets", "clock.json"), database.Packages.Resolve(reference));
        Assert.NotNull(database.Packages.Resolve(PackageStore.Reference(package.Id, "art/stars.png")));
        Assert.Null(database.Packages.Resolve(PackageStore.Reference(package.Id, "../data.sqlite")));
        Assert.Null(database.Packages.Resolve(PackageStore.Reference(package.Id, "manifest.json")));
        Assert.Null(database.Packages.Resolve(PackageStore.Reference("someone.else", "art/stars.png")));
        Assert.Null(database.Packages.Resolve("C:/Windows/win.ini"));

        database.Packages.Choose("model:dvd-case", (package.Id, "models/dvd.glb"));
        Assert.Equal(Path.Combine(package.Folder, "models", "dvd.glb"), database.Packages.Chosen("model:dvd-case"));
        Assert.Throws<ArgumentException>(() => database.Packages.Choose("tv", (package.Id, "models/missing.glb")));

        database.Packages.SetEnabled(package.Id, false);
        Assert.Null(database.Packages.Resolve(reference));
        Assert.Null(database.Packages.Chosen("model:dvd-case"));
        Assert.Empty(database.Packages.Resources(PackageResourceType.Widget));
        database.Packages.SetEnabled(package.Id, true);
        Assert.NotNull(database.Packages.Chosen("model:dvd-case"));

        // An update without the chosen model drops the choice; uninstalling drops the rest.
        database.Packages.Choose("tv", (package.Id, "models/tv.glb"));
        database.Packages.Install(Package("retro-2.plpack", Manifest(version: "2.0.0",
            resources: [new PackageResource(PackageResourceType.Television, "Portable", "models/tv.glb")])));
        Assert.False(database.Packages.Choices().ContainsKey("model:dvd-case"));
        Assert.True(database.Packages.Choices().ContainsKey("tv"));
        database.Packages.Uninstall(package.Id);
        Assert.Empty(database.Packages.Choices());
    }

    public static TheoryData<string, string> UnsafePackages => new()
    {
        { "../evil.png", "outside" },
        { "C:/evil.png", "path" },
        { "art/evil.exe", "type" },
        { "art/evil.dll", "type" },
        { "scripts/run.ps1", "type" }
    };

    [Theory]
    [MemberData(nameof(UnsafePackages))]
    public void UnsafeEntriesAreRefused(string entry, string _)
    {
        var database = new LauncherDatabase(Local("data.sqlite"));
        string path = RawPackage(Local("bad.plpack"),
            ("manifest.json", JsonSerializer.SerializeToUtf8Bytes(Manifest(resources: [new PackageResource(PackageResourceType.Decoration, "Stars", "art/stars.png")]))),
            ("art/stars.png", Png), (entry, [1, 2, 3]));
        Assert.Throws<PackageRejectedException>(() => database.Packages.Install(path));
        Assert.Empty(database.Packages.List());
        Assert.False(Directory.Exists(Path.Combine(database.Packages.Folder, "studio.retro-pack")));
    }

    [Fact]
    public void ManifestsAndResourcesAreChecked()
    {
        var database = new LauncherDatabase(Local("data.sqlite"));
        void Refused(PackageManifest manifest, Dictionary<string, byte[]>? files = null, string? because = null)
        {
            var error = Assert.Throws<PackageRejectedException>(() => database.Packages.Install(Package("bad.plpack", manifest, files)));
            if (because is not null)
                Assert.Contains(because, error.Message);
        }
        var decoration = new PackageResource(PackageResourceType.Decoration, "Stars", "art/stars.png");
        Refused(Manifest() with { Id = "Bad Id" }, because: "id");
        Refused(Manifest() with { License = "" }, because: "license");
        Refused(Manifest() with { Version = "one" }, because: "version");
        Refused(Manifest() with { Launcher = "99.0" }, because: "99.0");
        Refused(Manifest() with { Dependencies = [new PackageDependency("studio.base", "1.0")] }, because: "studio.base");
        Refused(Manifest(resources: new PackageResource("script", "Run", "run.json")), because: "unknown resource type");
        Refused(Manifest(resources: decoration with { File = "art/missing.png" }), because: "not in the package");
        Refused(Manifest(resources: decoration), new() { ["art/stars.png"] = Encoding.UTF8.GetBytes("MZ not an image") }, "not a PNG");
        Refused(Manifest(resources: new PackageResource(PackageResourceType.Model, "DVD", "models/dvd.glb", Format: "no-such-format")),
            new() { ["models/dvd.glb"] = Glb() }, "unknown physical format");
        Refused(Manifest(resources: new PackageResource(PackageResourceType.Television, "TV", "models/tv.glb")),
            new() { ["models/tv.glb"] = [1, 2, 3, 4] }, "glTF 2.0");
        Refused(Manifest(resources: new PackageResource(PackageResourceType.Television, "TV", "models/tv.glb")),
            new() { ["models/tv.glb"] = Glb("../../secret.bin") }, "outside the package");
        Refused(Manifest(resources: new PackageResource(PackageResourceType.Television, "TV", "models/tv.glb")),
            new() { ["models/tv.glb"] = Glb("file:///C:/secret.bin") }, "outside the package");
        Refused(Manifest(resources: new PackageResource(PackageResourceType.Material, "Odd", Material: "plasma", Color: "#ffffff")), because: "material");
        Refused(Manifest(resources: new PackageResource(PackageResourceType.Template, "Odd", For: "manual", Color: "#ffffff", TextColor: "#000000")), because: "template");
        Refused(Manifest(resources: new PackageResource(PackageResourceType.Widget, "Odd", "widgets/odd.json")),
            new() { ["widgets/odd.json"] = Encoding.UTF8.GetBytes("""{"name":"Odd","width":256,"height":128,"background":"#000000","elements":[{"type":"script","text":"x"}]}""") },
            "unknown widget element");
        Refused(Manifest(resources: new PackageResource(PackageResourceType.Widget, "Odd", "widgets/odd.json")),
            new() { ["widgets/odd.json"] = Encoding.UTF8.GetBytes("""{"name":"Odd","width":256,"height":128,"background":"#000000","elements":[{"type":"image","file":"art/missing.png"}]}""") },
            "not in the package");
        var missing = Assert.Throws<PackageRejectedException>(() => database.Packages.Install(RawPackage(Local("empty.plpack"), ("readme.txt", [1]))));
        Assert.Equal("manifest.json is missing", missing.Message);
        Assert.Equal("falta manifest.json", missing.Spanish);
        var unsafePath = Assert.Throws<PackageRejectedException>(() => database.Packages.Install(RawPackage(Local("traversal.plpack"), ("../x.png", [1]))));
        Assert.StartsWith("ruta insegura", unsafePath.Spanish);
        File.WriteAllText(Local("text.plpack"), "not a zip");
        Assert.Throws<PackageRejectedException>(() => database.Packages.Install(Local("text.plpack")));
        Assert.Empty(database.Packages.List());
    }

    [Fact]
    public void DependenciesAreRequiredAndProtected()
    {
        var database = new LauncherDatabase(Local("data.sqlite"));
        var decoration = new PackageResource(PackageResourceType.Decoration, "Stars", "art/stars.png");
        var files = new Dictionary<string, byte[]> { ["art/stars.png"] = Png };
        database.Packages.Install(Package("base.plpack", Manifest("studio.base", "1.2.0", decoration), files));
        var extra = Manifest("studio.extra", "1.0.0", decoration) with { Dependencies = [new PackageDependency("studio.base", "1.0")] };
        Assert.Throws<PackageRejectedException>(() => database.Packages.Install(Package("extra-new.plpack", extra with
        {
            Dependencies = [new PackageDependency("studio.base", "2.0")]
        }, files)));
        database.Packages.Install(Package("extra.plpack", extra, files));
        Assert.Throws<InvalidOperationException>(() => database.Packages.Uninstall("studio.base"));
        Assert.Throws<InvalidOperationException>(() => database.Packages.SetEnabled("studio.base", false));
        database.Packages.Uninstall("studio.extra");
        database.Packages.Uninstall("studio.base");
        Assert.Empty(database.Packages.List());
    }

    [Fact]
    public void WidgetsAreDeclarativeAndBounded()
    {
        var widget = WidgetDefinition.Parse(ClockWidget);
        Assert.Equal(3, widget.Elements.Count);
        Assert.Equal("12:30 · Ana · {secret}", WidgetDefinition.Fill("{time} · {profile} · {secret}", new Dictionary<string, string> { ["time"] = "12:30", ["profile"] = "Ana" }));
        Assert.Throws<PackageRejectedException>(() => (widget with { Width = 4000 }).Validated());
        Assert.Throws<PackageRejectedException>(() => (widget with { Background = "red" }).Validated());
        Assert.Throws<PackageRejectedException>(() => (widget with { Elements = [.. Enumerable.Repeat(widget.Elements[0], 33)] }).Validated());
        Assert.Throws<PackageRejectedException>(() => (widget with { Elements = [widget.Elements[1] with { X = 2 }] }).Validated());
        Assert.Throws<PackageRejectedException>(() => (widget with { Elements = [widget.Elements[2] with { File = "../x.png" }] }).Validated());
        Assert.Throws<PackageRejectedException>(() => WidgetDefinition.Parse("""{"name":"Deep","width":100,"height":100,"background":"#000000","elements":[[[[[[[[[[1]]]]]]]]]]}"""));
        Assert.Equal("mi-reloj-grande", PackageStore.SafeId("Mi reloj  ¡grande!"));
    }

    [Fact]
    public void BackupsRestoreWithInstalledPackages()
    {
        var database = new LauncherDatabase(Local("data.sqlite"));
        var package = database.Packages.Install(Package("retro.plpack", Manifest()));
        database.Packages.Choose("tv", (package.Id, "models/tv.glb"));
        string backup = Local("packages.plbackup");
        database.Backups.Export(backup);
        database.Backups.Reset();
        database.Backups.Restore(backup);
        Assert.Single(database.Packages.List());
        Assert.True(database.Packages.Choices().ContainsKey("tv"));
    }

    [Fact]
    public void ResettingKeepsPackagesButForgetsChoices()
    {
        var database = new LauncherDatabase(Local("data.sqlite"));
        var package = database.Packages.Install(Package("retro.plpack", Manifest()));
        database.Packages.Choose("tv", (package.Id, "models/tv.glb"));
        database.Backups.Reset();
        Assert.Single(database.Packages.List());
        Assert.Empty(database.Packages.Choices());
    }
}
