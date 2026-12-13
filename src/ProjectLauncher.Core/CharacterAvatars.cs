using System.Text.Json;

namespace ProjectLauncher.Core;

/// <summary>A row of the character avatar catalogue: its key, its names and its colour (behind transparent pictures).</summary>
public sealed record CharacterAvatarCategory(string Key, string Spanish, string English, string Color);

/// <summary>One character avatar: a picture shipped with the launcher, shown in one or more categories.</summary>
public sealed record CharacterAvatar(string Id, string Name, IReadOnlyList<string> Categories, string Image)
{
    /// <summary>The key a profile keeps for it (<see cref="ProfileAvatar.Preset"/>).</summary>
    public string PresetKey => CharacterAvatarCatalog.PresetPrefix + Id;
}

/// <summary>
/// The catalogue of character avatars installed with the launcher (the avatars folder next to the program): its
/// catalog.json lists the categories, in order, and each avatar with its categories and its picture. A picture can be
/// in several categories without being copied. New avatars only need their picture and their entry in the file.
/// </summary>
public sealed class CharacterAvatarCatalog
{
    /// <summary>Profiles keep a character avatar as this prefix and its id, so they never clash with the default ones.</summary>
    public const string PresetPrefix = "c-";

    public static CharacterAvatarCatalog Empty { get; } = new("", [], []);

    public string Folder { get; }
    public IReadOnlyList<CharacterAvatarCategory> Categories { get; }
    public IReadOnlyList<CharacterAvatar> Avatars { get; }
    private readonly Dictionary<string, CharacterAvatar> _byKey;

    private CharacterAvatarCatalog(string folder, IReadOnlyList<CharacterAvatarCategory> categories, IReadOnlyList<CharacterAvatar> avatars)
    {
        Folder = folder;
        Categories = categories;
        Avatars = avatars;
        _byKey = avatars.ToDictionary(avatar => avatar.PresetKey, StringComparer.Ordinal);
    }

    public static bool IsCharacterKey(string? key) => key is not null && key.StartsWith(PresetPrefix, StringComparison.Ordinal);

    /// <summary>The avatar a profile's key names, or null (another kind of avatar, or one no longer in the catalogue).</summary>
    public CharacterAvatar? Find(string? key) => key is not null && _byKey.TryGetValue(key, out var avatar) ? avatar : null;

    /// <summary>The avatars of a category, in the order of the catalogue.</summary>
    public IEnumerable<CharacterAvatar> In(string category) => Avatars.Where(avatar => avatar.Categories.Contains(category));

    public string ImagePath(CharacterAvatar avatar) => Path.Combine(Folder, avatar.Image);

    /// <summary>
    /// Reads the catalogue of <paramref name="folder"/>. A missing or damaged file gives an empty catalogue, and entries
    /// that cannot be used (a bad id, a picture outside the folder or missing, no known category) are left out.
    /// </summary>
    public static CharacterAvatarCatalog Load(string? folder)
    {
        if (string.IsNullOrEmpty(folder) || !File.Exists(Path.Combine(folder, "catalog.json")))
            return Empty;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "catalog.json")));
            var root = document.RootElement;
            var categories = new List<CharacterAvatarCategory>();
            foreach (var item in root.GetProperty("categories").EnumerateArray())
                if (Text(item, "key") is { Length: > 0 } key && categories.All(category => category.Key != key))
                    categories.Add(new(key, Text(item, "es") ?? key, Text(item, "en") ?? Text(item, "es") ?? key, Text(item, "color") ?? "#6b6f80"));
            var known = categories.Select(category => category.Key).ToHashSet(StringComparer.Ordinal);
            string full = Path.GetFullPath(folder);
            var avatars = new List<CharacterAvatar>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in root.GetProperty("avatars").EnumerateArray())
            {
                string? id = Text(item, "id"), name = Text(item, "name"), image = Text(item, "image");
                if (id is null || name is null || image is null || !ProfileAvatar.IsPresetKey(PresetPrefix + id) || !ids.Add(id))
                    continue;
                string path = Path.GetFullPath(Path.Combine(full, image));
                if (!path.StartsWith(full + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
                    continue;
                var inCategories = item.TryGetProperty("categories", out var list) && list.ValueKind == JsonValueKind.Array
                    ? list.EnumerateArray().Where(value => value.ValueKind == JsonValueKind.String).Select(value => value.GetString()!)
                        .Where(known.Contains).Distinct().ToArray()
                    : [];
                if (inCategories.Length > 0)
                    avatars.Add(new(id, name, inCategories, image));
            }
            return new(full, categories.Where(category => avatars.Any(avatar => avatar.Categories.Contains(category.Key))).ToList(), avatars);
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException or KeyNotFoundException or InvalidOperationException)
        {
            return Empty;
        }
    }

    private static string? Text(JsonElement item, string property) =>
        item.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text ? text : null;
}
