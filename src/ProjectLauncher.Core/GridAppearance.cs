using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProjectLauncher.Core;

/// <summary>The two Grid distributions: a presentation of the selected game above the grid, or the grid alone.</summary>
public enum GridDistribution { Presentation = 0, Full = 1 }

public enum GridBackgroundKind { Solid = 0, Gradient = 1, Image = 2, Game = 3 }

/// <summary>How a game icon is drawn: the best available artwork, the full image, or the logo over a background.</summary>
public enum GridIconStyle { Auto = 0, Image = 1, Logo = 2 }

public enum GridIconBackgroundKind { Solid = 0, Gradient = 1, Image = 2 }

/// <summary>Where a trailer started from the Grid plays.</summary>
public enum GridTrailerMode { Presentation = 0, Window = 1, FullScreen = 2 }

/// <summary>How a folder opens: expanded inside the grid, in a floating window, or full screen.</summary>
public enum GridFolderOpen { Inline = 0, Window = 1, FullScreen = 2 }

/// <summary>How a folder cell looks: thumbnails of its games, a custom image, or a console-style folder.</summary>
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
    public GridBackgroundKind Background { get; init; } = GridBackgroundKind.Gradient;
    public string Color { get; init; } = "f3f5fa";
    public string Color2 { get; init; } = "dfe6f1";
    public string? BackgroundImage { get; init; }
    /// <summary>A soft dot pattern over colour and gradient backgrounds, as in handheld console menus.</summary>
    public bool Dots { get; init; } = true;
    public GridIconStyle IconStyle { get; init; } = GridIconStyle.Auto;
    public GridIconBackground LogoBackground { get; init; } = new();
    public GridFolderOpen FolderOpen { get; init; } = GridFolderOpen.Inline;
    public GridTrailerMode Trailer { get; init; } = GridTrailerMode.Presentation;
    public bool Sounds { get; init; } = true;
    public bool Indicators { get; init; } = true;

    public static GridAppearance Default { get; } = new();

    public GridAppearance Validated() => this with
    {
        Distribution = Enum.IsDefined(Distribution) ? Distribution : GridDistribution.Presentation,
        PresentationHeight = Math.Clamp(PresentationHeight, MinimumPresentation, MaximumPresentation),
        Background = Enum.IsDefined(Background) ? Background : GridBackgroundKind.Gradient,
        Color = GridColors.Valid(Color, "f3f5fa"),
        Color2 = GridColors.Valid(Color2, "dfe6f1"),
        BackgroundImage = GridColors.IsMediaName(BackgroundImage) ? BackgroundImage : null,
        IconStyle = Enum.IsDefined(IconStyle) ? IconStyle : GridIconStyle.Auto,
        LogoBackground = (LogoBackground ?? new()).Validated(),
        FolderOpen = Enum.IsDefined(FolderOpen) ? FolderOpen : GridFolderOpen.Inline,
        Trailer = Enum.IsDefined(Trailer) ? Trailer : GridTrailerMode.Presentation
    };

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
