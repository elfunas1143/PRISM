using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>What a package can bring. Nothing in a package is ever executed.</summary>
public static class PackageResourceType
{
    public const string Model = "model", Television = "tv-model", Turntable = "turntable-model", Template = "template",
        Widget = "widget", Material = "material", Decoration = "decoration";

    public static readonly IReadOnlySet<string> All = new HashSet<string> { Model, Television, Turntable, Template, Widget, Material, Decoration };
}

public sealed record PackageDependency([property: JsonPropertyName("id")] string Id, [property: JsonPropertyName("version")] string Version);

public sealed record PackageResource(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("name")] string? Name = null,
    [property: JsonPropertyName("file")] string? File = null,
    [property: JsonPropertyName("format")] string? Format = null,
    [property: JsonPropertyName("for")] string? For = null,
    [property: JsonPropertyName("color")] string? Color = null,
    [property: JsonPropertyName("textColor")] string? TextColor = null,
    [property: JsonPropertyName("material")] string? Material = null,
    [property: JsonPropertyName("texture")] string? Texture = null)
{
    /// <summary>What a choice remembers of the resource: its file, or its name when it has none (a template without background).</summary>
    [JsonIgnore]
    public string Key => File ?? Name ?? "";

    /// <summary>The files of the package this resource uses.</summary>
    [JsonIgnore]
    public IEnumerable<string> Files => new[] { File, Texture }.OfType<string>();
}

public sealed record PackageManifest(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("author")] string Author,
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("license")] string License,
    [property: JsonPropertyName("resources")] IReadOnlyList<PackageResource> Resources,
    [property: JsonPropertyName("attribution")] string? Attribution = null,
    [property: JsonPropertyName("description")] string? Description = null,
    [property: JsonPropertyName("launcher")] string? Launcher = null,
    [property: JsonPropertyName("dependencies")] IReadOnlyList<PackageDependency>? Dependencies = null);

public sealed record InstalledPackage(PackageManifest Manifest, string Folder, bool Enabled, bool Official, DateTimeOffset Installed)
{
    public string Id => Manifest.Id;
}

/// <summary>Why a package was refused, in English (the message) and in Spanish.</summary>
public sealed class PackageRejectedException(string reason, string? spanish = null) : Exception(reason)
{
    public string Spanish { get; } = spanish ?? reason;
}

/// <summary>
/// Local community packages: a ZIP with <c>manifest.json</c> and its resources (3D models, templates, declarative
/// widgets, materials and decorations). Installing validates everything first: the archive (paths, sizes, ratio and
/// file types, with <see cref="SafeArchive"/>), the manifest, every referenced file and its format, compatibility and
/// dependencies. Packages never run code and never change the program's files: they live in <c>data/packages</c>.
/// </summary>
public sealed partial class PackageStore(LauncherDatabase database)
{
    public const string Extension = ".plpack";
    public const string MediaPrefix = "package:";
    public const long FileLimit = 64L * 1024 * 1024, PackageLimit = 256L * 1024 * 1024;

    public static readonly ArchiveLimits Limits = new(2000, FileLimit, PackageLimit, 100,
        new HashSet<string> { ".json", ".glb", ".gltf", ".bin", ".png", ".jpg", ".jpeg", ".webp", ".gif", ".txt", ".md" });

    private static readonly IReadOnlySet<string> ImageExtensions = new HashSet<string> { ".png", ".jpg", ".jpeg", ".webp", ".gif" };
    private static readonly IReadOnlySet<string> ModelTypes = new HashSet<string> { PackageResourceType.Model, PackageResourceType.Television, PackageResourceType.Turntable };

    public string Folder => Path.Combine(Path.GetDirectoryName(database.FilePath)!, "packages");

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]{2,63}$")]
    private static partial Regex IdPattern();

    [GeneratedRegex("^#([0-9a-fA-F]{6}|[0-9a-fA-F]{8})$")]
    private static partial Regex ColorPattern();

    public static bool IsColor(string? value) => value is not null && ColorPattern().IsMatch(value);

    /// <summary>Validates a package file without installing it and returns its manifest.</summary>
    public PackageManifest Inspect(string packagePath)
    {
        using var archive = OpenArchive(packagePath);
        return Validate(archive, out _);
    }

    /// <summary>Installs (or updates to a newer version) a validated package. Nothing changes when it is refused.</summary>
    public InstalledPackage Install(string packagePath, bool official = false)
    {
        using var archive = OpenArchive(packagePath);
        var manifest = Validate(archive, out _);
        if (Get(manifest.Id) is { } existing)
        {
            if (System.Version.Parse(existing.Manifest.Version) >= System.Version.Parse(manifest.Version))
                throw new PackageRejectedException($"{manifest.Id} {existing.Manifest.Version} is already installed", $"{manifest.Id} {existing.Manifest.Version} ya está instalado");
        }
        Directory.CreateDirectory(Folder);
        string target = Path.Combine(Folder, manifest.Id);
        string incoming = target + ".incoming";
        if (Directory.Exists(incoming))
            Directory.Delete(incoming, recursive: true);
        SafeArchive.Extract(archive, incoming, Limits);
        string? previous = null;
        if (Directory.Exists(target))
        {
            previous = target + ".previous";
            if (Directory.Exists(previous))
                Directory.Delete(previous, recursive: true);
            Directory.Move(target, previous);
        }
        Directory.Move(incoming, target);
        try
        {
            using var connection = database.Open();
            using var command = new SqliteCommand("""
                INSERT INTO community_packages(id, manifest, enabled, official, installed) VALUES($id, $manifest, 1, $official, $installed)
                ON CONFLICT(id) DO UPDATE SET manifest=excluded.manifest, official=excluded.official, installed=excluded.installed;
                """, connection);
            command.Parameters.AddWithValue("$id", manifest.Id);
            command.Parameters.AddWithValue("$manifest", JsonSerializer.Serialize(manifest));
            command.Parameters.AddWithValue("$official", official);
            command.Parameters.AddWithValue("$installed", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            command.ExecuteNonQuery();
        }
        catch
        {
            Directory.Delete(target, recursive: true);
            if (previous is not null)
                Directory.Move(previous, target);
            throw;
        }
        if (previous is not null)
            Directory.Delete(previous, recursive: true);
        // Choices that point at resources the new version no longer has are dropped.
        foreach (var (slot, file) in Choices().Where(choice => choice.Value.PackageId == manifest.Id).Select(choice => (choice.Key, choice.Value.File)).ToList())
        {
            if (!manifest.Resources.Any(resource => resource.Key == file))
                Choose(slot, null);
        }
        return Get(manifest.Id)!;
    }

    public IReadOnlyList<InstalledPackage> List()
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("SELECT manifest, enabled, official, installed FROM community_packages ORDER BY id;", connection);
        using var rows = command.ExecuteReader();
        var packages = new List<InstalledPackage>();
        while (rows.Read())
        {
            if (JsonSerializer.Deserialize<PackageManifest>(rows.GetString(0)) is { } manifest)
                packages.Add(new InstalledPackage(manifest, Path.Combine(Folder, manifest.Id), rows.GetBoolean(1), rows.GetBoolean(2),
                    DateTimeOffset.FromUnixTimeMilliseconds(rows.GetInt64(3))));
        }
        return packages;
    }

    public InstalledPackage? Get(string id) => List().FirstOrDefault(package => package.Id == id);

    /// <summary>The packages that need <paramref name="id"/>.</summary>
    public IReadOnlyList<InstalledPackage> Dependents(string id) =>
        List().Where(package => package.Manifest.Dependencies?.Any(dependency => dependency.Id == id) == true).ToList();

    public void SetEnabled(string id, bool enabled)
    {
        if (!enabled && Dependents(id).Any(package => package.Enabled))
            throw new InvalidOperationException("Other enabled packages need it.");
        using var connection = database.Open();
        using var command = new SqliteCommand("UPDATE community_packages SET enabled=$enabled WHERE id=$id;", connection);
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$enabled", enabled);
        command.ExecuteNonQuery();
    }

    /// <summary>Removes a package, its files and the choices that used it; refused while other packages need it.</summary>
    public void Uninstall(string id)
    {
        if (Dependents(id).Count > 0)
            throw new InvalidOperationException("Other packages need it.");
        using (var connection = database.Open())
        using (var command = new SqliteCommand("DELETE FROM community_packages WHERE id=$id;", connection))
        {
            command.Parameters.AddWithValue("$id", id);
            command.ExecuteNonQuery();
        }
        string folder = Path.Combine(Folder, id);
        if (IdPattern().IsMatch(id) && Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    /// <summary>The resource chosen for a slot such as <c>model:dvd-case</c>, <c>tv</c>, <c>turntable</c> or <c>template:virtual-case</c>.</summary>
    public IReadOnlyDictionary<string, (string PackageId, string File)> Choices()
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("SELECT slot, package_id, file FROM package_choices;", connection);
        using var rows = command.ExecuteReader();
        var choices = new Dictionary<string, (string, string)>();
        while (rows.Read())
            choices[rows.GetString(0)] = (rows.GetString(1), rows.GetString(2));
        return choices;
    }

    public void Choose(string slot, (string PackageId, string File)? choice)
    {
        using var connection = database.Open();
        using var command = new SqliteCommand(choice is null ? "DELETE FROM package_choices WHERE slot=$slot;" : """
            INSERT INTO package_choices(slot, package_id, file) VALUES($slot, $package, $file)
            ON CONFLICT(slot) DO UPDATE SET package_id=excluded.package_id, file=excluded.file;
            """, connection);
        command.Parameters.AddWithValue("$slot", slot);
        if (choice is { } value)
        {
            if (Get(value.PackageId) is not { } package || !package.Manifest.Resources.Any(resource => resource.Key == value.File))
                throw new ArgumentException("Unknown package resource.");
            command.Parameters.AddWithValue("$package", value.PackageId);
            command.Parameters.AddWithValue("$file", value.File);
        }
        command.ExecuteNonQuery();
    }

    /// <summary>The file chosen for a slot, when its package is installed and enabled.</summary>
    public string? Chosen(string slot) =>
        Choices().TryGetValue(slot, out var choice) ? Resolve(Reference(choice.PackageId, choice.File)) : null;

    public static string Reference(string packageId, string file) => MediaPrefix + packageId + "/" + file;

    /// <summary>
    /// The media a widget or decoration keeps: a package widget stays a reference, so it follows the package and
    /// disappears with it; any image, from a package or not, is copied into <see cref="GridMedia"/>.
    /// </summary>
    public string StoreMedia(string image)
    {
        if (!image.StartsWith(MediaPrefix, StringComparison.Ordinal))
            return database.GridMedia.Import(image);
        string path = Resolve(image) ?? throw new FileNotFoundException("The package resource is not available.", image);
        return path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? image : database.GridMedia.Import(path);
    }

    /// <summary>
    /// The file a <c>package:&lt;id&gt;/&lt;path&gt;</c> reference points to, only when the package is installed and
    /// enabled, the path is one of its declared files and it stays inside the package folder.
    /// </summary>
    public string? Resolve(string reference)
    {
        if (!reference.StartsWith(MediaPrefix, StringComparison.Ordinal))
            return null;
        string rest = reference[MediaPrefix.Length..];
        int slash = rest.IndexOf('/');
        if (slash <= 0)
            return null;
        string id = rest[..slash], file = rest[(slash + 1)..];
        if (Get(id) is not { Enabled: true } package)
            return null;
        if (!package.Manifest.Resources.Any(resource => resource.Files.Contains(file))
            && !package.Manifest.Resources.Where(resource => resource.Type == PackageResourceType.Widget && resource.File is not null)
                .Any(resource => WidgetFiles(package, resource.File!).Contains(file)))
            return null;
        string root = Path.GetFullPath(package.Folder) + Path.DirectorySeparatorChar;
        string path = Path.GetFullPath(Path.Combine(package.Folder, file.Replace('/', Path.DirectorySeparatorChar)));
        return path.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(path) ? path : null;
    }

    private static IEnumerable<string> WidgetFiles(InstalledPackage package, string widgetFile)
    {
        try
        {
            string path = Path.Combine(package.Folder, widgetFile.Replace('/', Path.DirectorySeparatorChar));
            return WidgetDefinition.Parse(File.ReadAllText(path)).Elements.Select(element => element.File).OfType<string>();
        }
        catch (Exception error) when (error is IOException or PackageRejectedException or JsonException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>The installed resources of a type, with their packages, for choosing them.</summary>
    public IReadOnlyList<(InstalledPackage Package, PackageResource Resource)> Resources(string type) =>
        List().Where(package => package.Enabled)
            .SelectMany(package => package.Manifest.Resources.Where(resource => resource.Type == type).Select(resource => (package, resource)))
            .ToList();

    private static ZipArchive OpenArchive(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists)
            throw new FileNotFoundException("The package was not found.", path);
        if (file.Length > PackageLimit)
            throw new PackageRejectedException("the package is too large", "el paquete es demasiado grande");
        try
        {
            return new ZipArchive(File.OpenRead(path), ZipArchiveMode.Read);
        }
        catch (InvalidDataException)
        {
            throw new PackageRejectedException("the file is not a package (ZIP)", "el archivo no es un paquete (ZIP)");
        }
    }

    private PackageManifest Validate(ZipArchive archive, out IReadOnlyDictionary<string, ZipArchiveEntry> files)
    {
        IReadOnlyList<(ZipArchiveEntry Entry, string Path)> entries;
        try
        {
            entries = SafeArchive.Inspect(archive, Limits);
        }
        catch (ArchiveRejectedException error)
        {
            throw new PackageRejectedException(error.Message, error.Spanish);
        }
        var byPath = entries.ToDictionary(entry => entry.Path, entry => entry.Entry, StringComparer.Ordinal);
        files = byPath;
        if (!byPath.TryGetValue("manifest.json", out var manifestEntry) || manifestEntry.Length > 64 * 1024)
            throw new PackageRejectedException("manifest.json is missing", "falta manifest.json");
        PackageManifest? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<PackageManifest>(Read(manifestEntry, 64 * 1024));
        }
        catch (JsonException error)
        {
            throw new PackageRejectedException($"manifest.json is not valid ({error.Message})", $"manifest.json no es válido ({error.Message})");
        }
        if (manifest is null)
            throw new PackageRejectedException("manifest.json is empty", "manifest.json está vacío");
        if (manifest.Id is null || !IdPattern().IsMatch(manifest.Id))
            throw new PackageRejectedException("the package id must use lowercase letters, digits, dots and hyphens (3 to 64)", "el id del paquete debe usar minúsculas, cifras, puntos y guiones (de 3 a 64)");
        if (string.IsNullOrWhiteSpace(manifest.Name) || manifest.Name.Length > 80 || string.IsNullOrWhiteSpace(manifest.Author) || manifest.Author.Length > 80)
            throw new PackageRejectedException("the package needs a name and an author", "el paquete necesita un nombre y un autor");
        if (!System.Version.TryParse(manifest.Version, out _))
            throw new PackageRejectedException("the version is not valid", "la versión no es válida");
        if (string.IsNullOrWhiteSpace(manifest.License) || manifest.License.Length > 100)
            throw new PackageRejectedException("the package must state its license", "el paquete debe indicar su licencia");
        if (manifest.Attribution is { Length: > 2000 } || manifest.Description is { Length: > 2000 })
            throw new PackageRejectedException("the description or attribution is too long", "la descripción o la atribución es demasiado larga");
        if (manifest.Launcher is { } launcher && (!System.Version.TryParse(launcher, out var needed) || needed > LauncherVersion.Current))
            throw new PackageRejectedException($"it needs Project Launcher {launcher} or later", $"necesita Project Launcher {launcher} o posterior");
        foreach (var dependency in manifest.Dependencies ?? [])
        {
            if (!System.Version.TryParse(dependency.Version, out var minimum) || dependency.Id == manifest.Id)
                throw new PackageRejectedException("a dependency is not valid", "una dependencia no es válida");
            if (Get(dependency.Id) is not { } installed || System.Version.Parse(installed.Manifest.Version) < minimum)
                throw new PackageRejectedException($"it needs the package {dependency.Id} {dependency.Version}", $"necesita el paquete {dependency.Id} {dependency.Version}");
        }
        if (manifest.Resources is null || manifest.Resources.Count is 0 or > 200)
            throw new PackageRejectedException("the package declares no resources", "el paquete no declara recursos");
        foreach (var resource in manifest.Resources)
            ValidateResource(resource, byPath);
        return manifest;
    }

    private static void ValidateResource(PackageResource resource, IReadOnlyDictionary<string, ZipArchiveEntry> files)
    {
        if (resource.Type is null || !PackageResourceType.All.Contains(resource.Type))
            throw new PackageRejectedException($"unknown resource type: {resource.Type}", $"tipo de recurso desconocido: {resource.Type}");
        if (resource.Name is { Length: > 80 })
            throw new PackageRejectedException("a resource name is too long", "el nombre de un recurso es demasiado largo");
        foreach (string file in resource.Files)
        {
            string normalized;
            try
            {
                normalized = SafeArchive.NormalizeEntry(file);
            }
            catch (ArchiveRejectedException error)
            {
                throw new PackageRejectedException(error.Message, error.Spanish);
            }
            if (normalized != file || !files.ContainsKey(file))
                throw new PackageRejectedException($"the file {file} is not in the package", $"el archivo {file} no está en el paquete");
        }
        foreach (string color in new[] { resource.Color, resource.TextColor }.OfType<string>())
        {
            if (!IsColor(color))
                throw new PackageRejectedException($"not a colour: {color}", $"no es un color: {color}");
        }
        string extension = Path.GetExtension(resource.File ?? "").ToLowerInvariant();
        switch (resource.Type)
        {
            case var type when ModelTypes.Contains(type):
                if (resource.File is null || extension is not (".glb" or ".gltf"))
                    throw new PackageRejectedException("a model must be a GLB or glTF file", "un modelo debe ser un archivo GLB o glTF");
                if (type == PackageResourceType.Model && (resource.Format is null || PhysicalFormats.Find(resource.Format) is null))
                    throw new PackageRejectedException($"unknown physical format: {resource.Format}", $"formato físico desconocido: {resource.Format}");
                ValidateModel(resource.File, files);
                break;
            case PackageResourceType.Widget:
                if (resource.File is null || extension != ".json")
                    throw new PackageRejectedException("a widget must be a JSON file", "un widget debe ser un archivo JSON");
                var widget = WidgetDefinition.Parse(Read(files[resource.File], 256 * 1024));
                foreach (string image in widget.Elements.Select(element => element.File).OfType<string>())
                {
                    if (!files.TryGetValue(image, out var entry) || !ImageExtensions.Contains(Path.GetExtension(image).ToLowerInvariant()))
                        throw new PackageRejectedException($"the widget image {image} is not in the package", $"la imagen del widget {image} no está en el paquete");
                    ValidateImage(image, entry);
                }
                break;
            case PackageResourceType.Decoration:
                if (resource.File is null || !ImageExtensions.Contains(extension))
                    throw new PackageRejectedException("a decoration must be an image", "una decoración debe ser una imagen");
                ValidateImage(resource.File, files[resource.File]);
                break;
            case PackageResourceType.Material:
                if (resource.Material is null || !Enum.TryParse<ShelfMaterial>(resource.Material, ignoreCase: true, out _) || !IsColor(resource.Color))
                    throw new PackageRejectedException("a material needs a base (wood, painted, lacquer, metal, stone or fabric) and a colour", "un material necesita una base (wood, painted, lacquer, metal, stone o fabric) y un color");
                if (resource.Texture is { } texture)
                {
                    if (!ImageExtensions.Contains(Path.GetExtension(texture).ToLowerInvariant()))
                        throw new PackageRejectedException("a material texture must be an image", "la textura de un material debe ser una imagen");
                    ValidateImage(texture, files[texture]);
                }
                break;
            case PackageResourceType.Template:
                if (resource.For is not ("virtual-case" or "booklet") || !IsColor(resource.Color) || !IsColor(resource.TextColor))
                    throw new PackageRejectedException("a template is for a virtual-case or a booklet and needs a colour and a text colour", "una plantilla es para virtual-case o booklet y necesita un color y un color de texto");
                if (resource.File is { } background)
                {
                    if (!ImageExtensions.Contains(extension))
                        throw new PackageRejectedException("a template background must be an image", "el fondo de una plantilla debe ser una imagen");
                    ValidateImage(background, files[background]);
                }
                break;
        }
    }

    /// <summary>A GLB must be glTF 2.0 and match its declared length; references outside the package are refused.</summary>
    private static void ValidateModel(string file, IReadOnlyDictionary<string, ZipArchiveEntry> files)
    {
        var entry = files[file];
        string json;
        if (file.EndsWith(".glb", StringComparison.OrdinalIgnoreCase))
        {
            byte[] bytes = ReadBytes(entry, FileLimit);
            if (bytes.Length < 20 || BitConverter.ToUInt32(bytes, 0) != 0x46546C67 || BitConverter.ToUInt32(bytes, 4) != 2
                || BitConverter.ToUInt32(bytes, 8) != bytes.Length)
                throw new PackageRejectedException($"{file} is not a glTF 2.0 binary", $"{file} no es un binario glTF 2.0");
            int chunk = (int)BitConverter.ToUInt32(bytes, 12);
            if (BitConverter.ToUInt32(bytes, 16) != 0x4E4F534A || chunk <= 0 || 20 + chunk > bytes.Length)
                throw new PackageRejectedException($"{file} has no glTF JSON", $"{file} no tiene JSON glTF");
            json = Encoding.UTF8.GetString(bytes, 20, chunk);
        }
        else
            json = Read(entry, 16 * 1024 * 1024);
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("asset", out var asset) || asset.GetProperty("version").GetString() != "2.0")
                throw new PackageRejectedException($"{file} is not glTF 2.0", $"{file} no es glTF 2.0");
            string folder = Path.GetDirectoryName(file)?.Replace('\\', '/') ?? "";
            foreach (string list in new[] { "buffers", "images" })
            {
                if (!document.RootElement.TryGetProperty(list, out var items))
                    continue;
                foreach (var item in items.EnumerateArray())
                {
                    if (!item.TryGetProperty("uri", out var uriValue) || uriValue.GetString() is not { } uri)
                        continue;
                    if (uri.StartsWith("data:", StringComparison.Ordinal))
                        continue;
                    string relative = Uri.UnescapeDataString(uri);
                    if (relative.Contains(':') || relative.StartsWith('/') || relative.StartsWith('\\'))
                        throw new PackageRejectedException($"{file} refers to a file outside the package: {uri}", $"{file} apunta a un archivo fuera del paquete: {uri}");
                    string combined = folder.Length == 0 ? relative : folder + "/" + relative;
                    string normalized;
                    try
                    {
                        normalized = SafeArchive.NormalizeEntry(combined);
                    }
                    catch (ArchiveRejectedException)
                    {
                        throw new PackageRejectedException($"{file} refers to a file outside the package: {uri}", $"{file} apunta a un archivo fuera del paquete: {uri}");
                    }
                    if (!files.ContainsKey(normalized))
                        throw new PackageRejectedException($"{file} refers to a missing file: {uri}", $"{file} apunta a un archivo que falta: {uri}");
                }
            }
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new PackageRejectedException($"{file} is not valid glTF", $"{file} no es glTF válido");
        }
    }

    /// <summary>The first bytes of a PNG, JPEG, WebP or GIF.</summary>
    private static void ValidateImage(string file, ZipArchiveEntry entry)
    {
        if (entry.Length > 32L * 1024 * 1024)
            throw new PackageRejectedException($"{file} is too large for an image", $"{file} es demasiado grande para una imagen");
        using var stream = entry.Open();
        var head = new byte[12];
        int read = stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        bool valid = read >= 12 && (
            head.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })
            || head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF
            || Encoding.ASCII.GetString(head, 0, 4) == "RIFF" && Encoding.ASCII.GetString(head, 8, 4) == "WEBP"
            || Encoding.ASCII.GetString(head, 0, 4) is "GIF8");
        if (!valid)
            throw new PackageRejectedException($"{file} is not a PNG, JPEG, WebP or GIF image", $"{file} no es una imagen PNG, JPEG, WebP o GIF");
    }

    private static string Read(ZipArchiveEntry entry, long limit) => Encoding.UTF8.GetString(ReadBytes(entry, limit));

    private static byte[] ReadBytes(ZipArchiveEntry entry, long limit)
    {
        if (entry.Length > limit)
            throw new PackageRejectedException($"{entry.FullName} is too large", $"{entry.FullName} es demasiado grande");
        using var stream = entry.Open();
        using var memory = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (memory.Length + read > Math.Min(limit, entry.Length))
                throw new PackageRejectedException($"{entry.FullName} is larger than declared", $"{entry.FullName} es mayor de lo declarado");
            memory.Write(buffer, 0, read);
        }
        return memory.ToArray();
    }

    /// <summary>Writes a package from files in memory: the widget editor saves and exports with it.</summary>
    public static void Write(string path, PackageManifest manifest, IReadOnlyDictionary<string, byte[]> files)
    {
        string? folder = Path.GetDirectoryName(Path.GetFullPath(path));
        if (folder is not null)
            Directory.CreateDirectory(folder);
        using var stream = File.Create(path);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
        using (var entry = archive.CreateEntry("manifest.json").Open())
            JsonSerializer.Serialize(entry, manifest, new JsonSerializerOptions { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull });
        foreach (var (name, bytes) in files)
        {
            using var entry = archive.CreateEntry(SafeArchive.NormalizeEntry(name)).Open();
            entry.Write(bytes);
        }
    }

    public static string SafeId(string text)
    {
        var builder = new StringBuilder();
        foreach (char character in text.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (char.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
                continue;
            builder.Append(char.IsAsciiLetterOrDigit(character) ? character : '-');
        }
        string id = Regex.Replace(builder.ToString(), "-+", "-").Trim('-');
        return id.Length < 3 ? "widget" : id[..Math.Min(40, id.Length)];
    }
}

/// <summary>An element of a declarative widget, positioned in fractions of the widget (0 to 1).</summary>
public sealed record WidgetElement(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("x")] float X = 0,
    [property: JsonPropertyName("y")] float Y = 0,
    [property: JsonPropertyName("w")] float W = 1,
    [property: JsonPropertyName("h")] float H = 1,
    [property: JsonPropertyName("text")] string? Text = null,
    [property: JsonPropertyName("size")] int Size = 32,
    [property: JsonPropertyName("color")] string? Color = null,
    [property: JsonPropertyName("align")] string? Align = null,
    [property: JsonPropertyName("radius")] int Radius = 0,
    [property: JsonPropertyName("file")] string? File = null);

/// <summary>
/// A declarative widget: a background and up to 32 texts, rectangles and images. Texts may show a fixed set of values
/// (<see cref="Bindings"/>); there are no scripts, expressions, network access or files outside the package.
/// </summary>
public sealed record WidgetDefinition(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("width")] int Width,
    [property: JsonPropertyName("height")] int Height,
    [property: JsonPropertyName("background")] string Background,
    [property: JsonPropertyName("elements")] IReadOnlyList<WidgetElement> Elements)
{
    public const int ElementLimit = 32;

    /// <summary>The values a text can show, replaced each second; anything else in braces stays as written.</summary>
    public static readonly IReadOnlyList<string> Bindings = ["time", "date", "weekday", "profile", "last_game", "play_time", "games", "battery", "music"];

    public static WidgetDefinition Parse(string json)
    {
        WidgetDefinition? widget;
        try
        {
            widget = JsonSerializer.Deserialize<WidgetDefinition>(json, new JsonSerializerOptions { MaxDepth = 8 });
        }
        catch (JsonException error)
        {
            throw new PackageRejectedException($"the widget is not valid ({error.Message})", $"el widget no es válido ({error.Message})");
        }
        return (widget ?? throw new PackageRejectedException("the widget is empty", "el widget está vacío")).Validated();
    }

    public WidgetDefinition Validated()
    {
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 80)
            throw new PackageRejectedException("the widget needs a name", "el widget necesita un nombre");
        if (Width is < 64 or > 1024 || Height is < 64 or > 1024)
            throw new PackageRejectedException("the widget size must be between 64 and 1024 pixels", "el tamaño del widget debe estar entre 64 y 1024 píxeles");
        if (!PackageStore.IsColor(Background))
            throw new PackageRejectedException("the widget background must be a colour", "el fondo del widget debe ser un color");
        if (Elements is null || Elements.Count > ElementLimit)
            throw new PackageRejectedException($"a widget has at most {ElementLimit} elements", $"un widget tiene como máximo {ElementLimit} elementos");
        foreach (var element in Elements)
        {
            if (element.Type is not ("text" or "rect" or "image"))
                throw new PackageRejectedException($"unknown widget element: {element.Type}", $"elemento de widget desconocido: {element.Type}");
            if (new[] { element.X, element.Y, element.W, element.H }.Any(value => !float.IsFinite(value) || value < 0 || value > 1))
                throw new PackageRejectedException("widget positions and sizes go from 0 to 1", "las posiciones y tamaños del widget van de 0 a 1");
            if (element.Color is { } color && !PackageStore.IsColor(color))
                throw new PackageRejectedException($"not a colour: {color}", $"no es un color: {color}");
            if (element.Type == "text" && (string.IsNullOrEmpty(element.Text) || element.Text.Length > 200 || element.Size is < 8 or > 160))
                throw new PackageRejectedException("a widget text needs 1 to 200 characters and a size from 8 to 160", "un texto del widget necesita de 1 a 200 caracteres y un tamaño de 8 a 160");
            if (element.Align is not (null or "left" or "center" or "right"))
                throw new PackageRejectedException("text alignment is left, center or right", "la alineación del texto es left, center o right");
            if (element.Radius is < 0 or > 512)
                throw new PackageRejectedException("the corner radius is not valid", "el radio de las esquinas no es válido");
            if (element.Type == "image" && element.File is null)
                throw new PackageRejectedException("a widget image needs its file", "una imagen del widget necesita su archivo");
            if (element.File is { } file)
            {
                try
                {
                    if (SafeArchive.NormalizeEntry(file) != file)
                        throw new PackageRejectedException($"the widget file name is not valid: {file}", $"el nombre de archivo del widget no es válido: {file}");
                }
                catch (ArchiveRejectedException error)
                {
                    throw new PackageRejectedException(error.Message, error.Spanish);
                }
            }
        }
        return this;
    }

    /// <summary>Replaces the known values in a text; unknown names stay as written.</summary>
    public static string Fill(string text, IReadOnlyDictionary<string, string> values) =>
        Regex.Replace(text, @"\{([a-z_]+)\}", match => values.TryGetValue(match.Groups[1].Value, out string? value) ? value : match.Value);

    public string ToJson() => JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull });
}
