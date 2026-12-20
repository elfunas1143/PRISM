using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Personal illustrations for the Precious Jewel clocks and the play-time widget (replaced 2026-12-18). They live in
/// build/personal-clock-art in the editor and in personal-clock-art next to the program.
/// </summary>
internal static class GridClockCharacterArt
{
    /// <summary>Bijou in full, arms open.</summary>
    internal const string Chibi = "biboo-abrazo";
    /// <summary>Bijou's head, smiling.</summary>
    internal const string Face = "biboo-cara";
    internal const string Stage = "biboo-escenario";
    internal const string Beach = "biboo-playa";
    /// <summary>Bijou with a hood, on her own dark background.</summary>
    internal const string Hooded = "biboo-sigilo";
    internal const string Hanya = "sticker-hanya";
    internal const string KiraKira = "sticker-kirakira";
    internal const string RockIn = "sticker-rockin";
    internal const string Bonbijou = "sticker-bonbijou";
    /// <summary>The smug chibi, an animated GIF.</summary>
    internal const string Smug = "biboo-presumida";
    private const string OnePebble = "pebble";

    /// <summary>Cutouts that must have transparency; the scenes, the hooded icon and the GIF have their own background.</summary>
    internal static readonly string[] Cutouts = [Chibi, Face, OnePebble, Hanya, KiraKira, RockIn, Bonbijou];

    private static readonly Dictionary<string, Texture2D?> Cache = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (Texture2D[] Frames, double[] Delays)?> Animations = new(StringComparer.Ordinal);

    internal static string DirectoryPath => OS.HasFeature("editor")
        ? Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "build", "personal-clock-art"))
        : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "personal-clock-art");

    /// <summary>Every Pebble uses the same illustration; the index and reaction are kept for the designs that animate them.</summary>
    internal static string Pebble(int index, bool reaction) => OnePebble;

    internal static bool HasCompleteTransparentSet()
    {
        bool complete = true;
        foreach (string name in Cutouts)
        {
            using var picture = Texture(name)?.GetImage();
            if (picture is { } && !picture.IsEmpty() && picture.DetectAlpha() != Image.AlphaMode.None)
                continue;
            GD.PushWarning($"The clock character PNG needs transparency: {name}.png");
            complete = false;
        }
        if (Animation(Smug) is not { Frames.Length: > 1 })
        {
            GD.PushWarning($"The clock animation is unavailable: {Smug}.gif");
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

    /// <summary>The frames of a GIF and how long each lasts, in seconds.</summary>
    internal static (Texture2D[] Frames, double[] Delays)? Animation(string name)
    {
        if (Animations.TryGetValue(name, out var cached))
            return cached;
        (Texture2D[], double[])? result = null;
        string path = Path.Combine(DirectoryPath, name + ".gif");
        try
        {
            var bytes = File.Exists(path) ? File.ReadAllBytes(path) : [];
            if (GifDecoder.IsGif(bytes))
            {
                var gif = GifDecoder.Decode(bytes);
                var frames = gif.Frames.Select(frame =>
                {
                    var image = Image.CreateFromData(gif.Width, gif.Height, false, Image.Format.Rgba8, frame.Rgba);
                    image.GenerateMipmaps();
                    return (Texture2D)ImageTexture.CreateFromImage(image);
                }).ToArray();
                // Browsers treat very short delays as a tenth of a second.
                result = (frames, gif.Frames.Select(frame => frame.DelayMilliseconds < 20 ? 0.1 : frame.DelayMilliseconds / 1000.0).ToArray());
            }
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Clock animation unreadable: {name}.gif ({error.Message})");
        }
        if (result is null)
            GD.PushWarning($"Clock animation unavailable: {name}.gif");
        Animations[name] = result;
        return result;
    }
}
