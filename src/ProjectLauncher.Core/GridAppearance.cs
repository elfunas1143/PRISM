using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProjectLauncher.Core;

/// <summary>The two Grid distributions: a presentation of the selected game above the grid, or the grid alone.</summary>
/// <summary>A: showcase with the presentation; B: the full grid with a floating bar; C: a side rail; D: handheld (2026-12-20).</summary>
public enum GridDistribution { Presentation = 0, Full = 1, Panel = 2, Handheld = 3 }

/// <summary>
/// The colour behind the Grid: one of the themes, a gradient of two free colours or one solid colour. Image and Game are
/// the values saved before 2026-12-15 and are read as <see cref="GridBackgroundImage"/>.
/// </summary>
public enum GridBackgroundKind { Solid = 0, Gradient = 1, Image = 2, Game = 3, Theme = 4 }

/// <summary>An image over the background colour: none, the user's own image or the selected game's artwork.</summary>
public enum GridBackgroundImage { None = 0, Custom = 1, Game = 2 }

/// <summary>How a game icon is drawn: the best available artwork, the full image, or the logo over the game's screenshot.</summary>
public enum GridIconStyle { Auto = 0, Image = 1, Logo = 2 }

public enum GridIconBackgroundKind { Solid = 0, Gradient = 1, Image = 2 }

/// <summary>How a folder opens: expanded inside the grid, in a floating window, or full screen.</summary>
public enum GridFolderOpen { Inline = 0, Window = 1, FullScreen = 2 }

/// <summary>How a folder cell looks: thumbnails of its games or a custom image. Platform is an old value, shown as thumbnails.</summary>
public enum GridFolderLook { Thumbnails = 0, Image = 1, Platform = 2 }

public static class GridTileSizes
{
    /// <summary>The five presets from the smallest to the largest. Stored values keep the three original sizes.</summary>
    public static readonly GridTileSize[] Ordered =
        [GridTileSize.ExtraSmall, GridTileSize.Small, GridTileSize.Medium, GridTileSize.Large, GridTileSize.ExtraLarge];

    /// <summary>The icon side, in pixels, for a 1080-pixel-high window. Larger windows scale it.</summary>
    public static int NominalSide(GridTileSize size) => size switch
    {
        GridTileSize.ExtraSmall => 112,
        GridTileSize.Small => 140,
        GridTileSize.Large => 228,
        GridTileSize.ExtraLarge => 300,
        _ => 176
    };
}

/// <summary>The background behind a logo icon: a colour, a gradient or a managed image.</summary>
public sealed record GridIconBackground(GridIconBackgroundKind Kind = GridIconBackgroundKind.Gradient, string Color = "3a4a6b",
    string Color2 = "1d2537", string? Image = null)
{
    public GridIconBackground Validated() => this with
    {
        Kind = Enum.IsDefined(Kind) ? Kind : GridIconBackgroundKind.Gradient,
        Color = GridColors.Valid(Color, "3a4a6b"),
        Color2 = GridColors.Valid(Color2, "1d2537"),
        Image = Kind == GridIconBackgroundKind.Image && GridColors.IsMediaName(Image) ? Image : null
    };
}

/// <summary>
/// The appearance of a profile's Grid. Stored as JSON so later phases can add options without new columns; unknown or
/// invalid values fall back to the defaults.
/// </summary>
public sealed record GridAppearance
{
    public const int MinimumPresentation = 25;
    public const int MaximumPresentation = 65;

    public GridDistribution Distribution { get; init; } = GridDistribution.Presentation;
    /// <summary>Height of the presentation, as a percentage of the window.</summary>
    public int PresentationHeight { get; init; } = 44;
    public bool ShowCases { get; init; } = true;
    public GridBackgroundKind Background { get; init; } = GridBackgroundKind.Theme;
    public string Color { get; init; } = "f3f5fa";
    public string Color2 { get; init; } = "dfe6f1";
    /// <summary>An image over the background; its colours tint it.</summary>
    public GridBackgroundImage ImageMode { get; init; } = GridBackgroundImage.None;
    public string? BackgroundImage { get; init; }
    /// <summary>A soft dot pattern over colour and gradient backgrounds, as in handheld console menus.</summary>
    public bool Dots { get; init; } = true;
    public GridIconStyle IconStyle { get; init; } = GridIconStyle.Auto;
    /// <summary>How every folder opens.</summary>
    public GridFolderOpen FolderOpen { get; init; } = GridFolderOpen.Inline;
    public bool Sounds { get; init; } = true;
    public bool Indicators { get; init; } = true;

    public static GridAppearance Default { get; } = new();

    public GridAppearance Validated()
    {
        var background = Enum.IsDefined(Background) ? Background : GridBackgroundKind.Theme;
        var image = Enum.IsDefined(ImageMode) ? ImageMode : GridBackgroundImage.None;
        string color = GridColors.Valid(Color, "f3f5fa"), color2 = GridColors.Valid(Color2, "dfe6f1");
        // Before 2026-12-15 an image was a kind of background: it becomes the image over the same colours.
        if (background is GridBackgroundKind.Image or GridBackgroundKind.Game)
        {
            image = background == GridBackgroundKind.Image ? GridBackgroundImage.Custom : GridBackgroundImage.Game;
            background = GridThemes.IndexOf(color, color2) >= 0 ? GridBackgroundKind.Theme : GridBackgroundKind.Gradient;
        }
        string? media = GridColors.IsMediaName(BackgroundImage) ? BackgroundImage : null;
        if (image == GridBackgroundImage.Custom && media is null)
            image = GridBackgroundImage.None;
        if (background == GridBackgroundKind.Theme && GridThemes.IndexOf(color, color2) < 0)
            (color, color2) = (GridThemes.All[0].First, GridThemes.All[0].Second);
        return this with
        {
            Distribution = Enum.IsDefined(Distribution) ? Distribution : GridDistribution.Presentation,
            PresentationHeight = Math.Clamp(PresentationHeight, MinimumPresentation, MaximumPresentation),
            Background = background,
            Color = color,
            Color2 = color2,
            ImageMode = image,
            BackgroundImage = image == GridBackgroundImage.Custom ? media : null,
            IconStyle = Enum.IsDefined(IconStyle) ? IconStyle : GridIconStyle.Auto,
            FolderOpen = Enum.IsDefined(FolderOpen) ? FolderOpen : GridFolderOpen.Inline
        };
    }

    private static readonly JsonSerializerOptions Options = new() { Converters = { new JsonStringEnumConverter() } };

    public string ToJson() => JsonSerializer.Serialize(Validated(), Options);

    public static GridAppearance FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return Default;
        try
        {
            return (JsonSerializer.Deserialize<GridAppearance>(json, Options) ?? Default).Validated();
        }
        catch (Exception error) when (error is JsonException or NotSupportedException or ArgumentException)
        {
            return Default;
        }
    }

    internal static GridIconBackground? BackgroundFromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try
        {
            return JsonSerializer.Deserialize<GridIconBackground>(json, Options)?.Validated();
        }
        catch (Exception error) when (error is JsonException or NotSupportedException or ArgumentException)
        {
            return null;
        }
    }

    internal static string BackgroundToJson(GridIconBackground background) => JsonSerializer.Serialize(background.Validated(), Options);
}

/// <summary>The icon chosen for one game in a profile's Grid.</summary>
public sealed record GridGameIcon(long GameId, GridIconStyle Style, GridIconBackground? Background);

/// <summary>The background themes of the Grid: two colours each, drawn as a soft gradient.</summary>
public static class GridThemes
{
    public static readonly (string Spanish, string English, string First, string Second)[] All =
    [
        ("Nube", "Cloud", "f3f5fa", "dfe6f1"),
        ("Cielo", "Sky", "eaf5ff", "c8e2fb"),
        ("Menta", "Mint", "ebf8f2", "cdeedf"),
        ("Melocotón", "Peach", "fff2ea", "ffd8c4"),
        ("Lavanda", "Lavender", "f2edff", "dcd1fb"),
        ("Grafito", "Graphite", "2c313c", "15181f"),
        ("Noche", "Night", "1e2a45", "0c111f"),
        ("Bosque", "Forest", "21403a", "0e1f1b")
    ];

    public static int IndexOf(string first, string second) => Array.FindIndex(All, theme => theme.First == first && theme.Second == second);
}

public static class GridColors
{
    /// <summary>A six-digit hexadecimal colour without '#', or the fallback.</summary>
    public static string Valid(string? value, string fallback)
    {
        value = (value ?? "").Trim().TrimStart('#').ToLowerInvariant();
        return value.Length == 6 && int.TryParse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _) ? value : fallback;
    }

    /// <summary>Whether a name looks like a managed Grid media file (SHA-256 plus extension).</summary>
    public static bool IsMediaName(string? name) => name is { Length: >= 65 } && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
        && !name.Contains("..", StringComparison.Ordinal) && GridMedia.Extensions.Contains(Path.GetExtension(name).ToLowerInvariant());
}
