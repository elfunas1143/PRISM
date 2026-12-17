using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The original platform logos included with the program (instrucción del usuario, 2026-12-17), embedded in the assembly
/// so Godot never imports them, one per entry of <see cref="PlatformLogos"/>. The Shelf's plaques show them until the
/// user chooses another logo for the shelf. They are trademarks of their owners: see docs/LICENSING.md.
/// </summary>
public static class PlatformLogoAssets
{
    private static readonly Dictionary<string, ImageTexture?> Loaded = [];

    /// <summary>The included logo of a platform name, or null when there is none.</summary>
    public static ImageTexture? For(string platform)
    {
        if (PlatformLogos.For(platform) is not { } logo)
            return null;
        string name = logo.Aliases[0];
        if (Loaded.TryGetValue(name, out var cached) && (cached is null || GodotObject.IsInstanceValid(cached)))
            return cached;
        ImageTexture? texture = null;
        using (var stream = typeof(PlatformLogoAssets).Assembly.GetManifestResourceStream($"PlatformLogos.{name}.png"))
        {
            if (stream is not null)
            {
                using var memory = new MemoryStream();
                stream.CopyTo(memory);
                var image = new Image();
                if (image.LoadPngFromBuffer(memory.ToArray()) == Error.Ok)
                {
                    image.GenerateMipmaps();
                    texture = ImageTexture.CreateFromImage(image);
                }
            }
        }
        Loaded[name] = texture;
        return texture;
    }

    /// <summary>Whether a platform has a logo included with the program.</summary>
    public static bool Includes(string platform) =>
        PlatformLogos.For(platform) is { } logo && typeof(PlatformLogoAssets).Assembly.GetManifestResourceInfo($"PlatformLogos.{logo.Aliases[0]}.png") is not null;
}
