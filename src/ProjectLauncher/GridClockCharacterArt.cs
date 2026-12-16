using Godot;

/// <summary>Personal cutouts for the two illustrated Precious Jewel designs.</summary>
internal static class GridClockCharacterArt
{
    internal const string Chibi = "biboo-chibi";
    private const string PartyPebble = "pebble-party-a";

    private static readonly Dictionary<string, Texture2D?> Cache = new(StringComparer.Ordinal);
    private static readonly string[] Pebbles = ["pebble-official", "pebble-simple", PartyPebble, "pebble-party-b"];

    internal static string DirectoryPath => OS.HasFeature("editor")
        ? Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "build", "personal-clock-art"))
        : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "personal-clock-art");

    internal static string Pebble(int index, bool reaction) => reaction ? PartyPebble : Pebbles[index % Pebbles.Length];

    internal static bool HasCompleteTransparentSet()
    {
        bool complete = true;
        foreach (string name in Pebbles.Prepend(Chibi))
        {
            using var picture = Texture(name)?.GetImage();
            if (picture is { } && !picture.IsEmpty() && picture.DetectAlpha() != Image.AlphaMode.None)
                continue;
            GD.PushWarning($"The clock character PNG needs transparency: {name}.png");
            complete = false;
        }
        return complete;
    }

    internal static Texture2D? Texture(string name)
    {
        if (Cache.TryGetValue(name, out var cached))
            return cached;
        string path = Path.Combine(DirectoryPath, name + ".png");
        using var image = new Image();
        if (!File.Exists(path) || image.Load(path) != Error.Ok || image.IsEmpty())
        {
            GD.PushWarning($"Clock character art unavailable: {name}.png");
            Cache[name] = null;
            return null;
        }
        const int limit = 1024;
        int side = Math.Max(image.GetWidth(), image.GetHeight());
        if (side > limit)
            image.Resize(Math.Max(1, image.GetWidth() * limit / side), Math.Max(1, image.GetHeight() * limit / side), Image.Interpolation.Lanczos);
        image.GenerateMipmaps();
        var texture = ImageTexture.CreateFromImage(image);
        Cache[name] = texture;
        return texture;
    }
}
