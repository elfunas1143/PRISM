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

/// <summary>The frame round each icon: white, the selection colour, or none (Personalizar Cuadrícula, 2026-12-20).</summary>
public enum GridIconFrame { White = 0, Colour = 1, None = 2 }

/// <summary>When a game's name shows under its icon.</summary>
public enum GridNameMode { Never = 0, OnSelect = 1, Always = 2 }

/// <summary>How the selected icon is marked: the glowing outline, a plain ring, lifted, or a soft pulse.</summary>
public enum GridSelectionStyle { Glow = 0, Ring = 1, Lift = 2, Pulse = 3 }

/// <summary>The lettering of the Grid: rounded, classic (with serifs) or condensed.</summary>
public enum GridTypography { Rounded = 0, Classic = 1, Condensed = 2 }

/// <summary>The stick button that jumps out of the library (L3 by default).</summary>
public enum GridJumpButton { L3 = 0, R3 = 1, None = 2 }

/// <summary>The buttons around the library that can be hidden.</summary>
[Flags]
public enum GridChrome
{
    None = 0, Profile = 1, Collection = 2, Search = 4, Music = 8, Videos = 16, Clock = 32, Song = 64, Hints = 128, Tabs = 256
}

/// <summary>What the presentation of the selected game shows.</summary>
[Flags]
public enum GridDetails
{
    None = 0, Platform = 1, PlayTime = 2, LastPlayed = 4, Year = 8, Genre = 16, Installed = 32, Rating = 64,
    Default = Platform | PlayTime | LastPlayed | Year | Genre
}

/// <summary>A whole look of the Grid saved with a name, to switch from one to another.</summary>
public sealed record GridSavedTheme(string Name, string Look);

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

    // Personalizar Cuadrícula (2026-12-20). The defaults keep the Grid as it looked before.
    /// <summary>Blur of the background image, 0 to 100.</summary>
    public int BackgroundBlur { get; init; }
    /// <summary>Darkens (below 0) or lightens (above 0) the background, -50 to 50.</summary>
    public int BackgroundShade { get; init; }
    public bool Particles { get; init; }
    /// <summary>The background's colours drift slowly.</summary>
    public bool AnimatedBackground { get; init; }
    /// <summary>Corner roundness of the icons: 0 square, 2 the usual, 4 a circle.</summary>
    public int IconCorners { get; init; } = 2;
    public GridIconFrame IconFrame { get; init; } = GridIconFrame.White;
    public GridNameMode Names { get; init; } = GridNameMode.OnSelect;
    public bool IconShadow { get; init; } = true;
    /// <summary>Space between icons, as a percentage of the usual space (50 to 200).</summary>
    public int Spacing { get; init; } = 100;
    public GridSelectionStyle Selection { get; init; } = GridSelectionStyle.Glow;
    /// <summary>The selection colour; empty for the usual cyan and violet.</summary>
    public string SelectionColor { get; init; } = "";
    /// <summary>Size of the selected icon, 100 to 115 percent.</summary>
    public int SelectionScale { get; init; } = 100;
    public GridJumpButton Jump { get; init; } = GridJumpButton.L3;
    public GridChrome Hidden { get; init; }
    public GridTypography Typography { get; init; } = GridTypography.Rounded;
    /// <summary>The presentation shows the game's logo when it has one; off, its name.</summary>
    public bool TitleLogo { get; init; } = true;
    public GridDetails Details { get; init; } = GridDetails.Default;
    /// <summary>Volume of the navigation sounds, 0 to 100.</summary>
    public int SoundVolume { get; init; } = 100;
    public IReadOnlyList<GridSavedTheme> Themes { get; init; } = [];
    /// <summary>Saved themes used by day (07:00 to 19:59) and by night; empty when the look does not change with the hour.</summary>
    public string DayTheme { get; init; } = "";
    public string NightTheme { get; init; } = "";
    /// <summary>A saved theme per collection (the collection's id as text).</summary>
    public IReadOnlyDictionary<string, string> CollectionThemes { get; init; } = new Dictionary<string, string>();
    /// <summary>The last searches made over the Grid, newest first (the search shows them before typing).</summary>
    public IReadOnlyList<string> RecentSearches { get; init; } = [];

    /// <summary>Whether the selected look shows the item: true unless it was hidden.</summary>
    public bool Shows(GridChrome item) => (Hidden & item) == 0;

    /// <summary>The look without the saved themes and their rules, as a theme stores it.</summary>
    public GridAppearance Look() => this with
    {
        Themes = [], DayTheme = "", NightTheme = "", CollectionThemes = new Dictionary<string, string>(), RecentSearches = []
    };

    /// <summary>
    /// The look in use now: a collection's theme first, then the day or night theme, otherwise this one. The saved
    /// themes and rules stay as they are.
    /// </summary>
    public GridAppearance Effective(long? collectionId, DateTime now)
    {
        string? name = collectionId is { } id && CollectionThemes.TryGetValue(id.ToString(CultureInfo.InvariantCulture), out var chosen) ? chosen
            : DayTheme.Length > 0 && NightTheme.Length > 0 ? now.Hour is >= 7 and < 20 ? DayTheme : NightTheme : null;
        var theme = name is null ? null : Themes.FirstOrDefault(item => item.Name == name);
        if (theme is null)
            return this;
        var look = FromJson(theme.Look);
        return look with { Themes = Themes, DayTheme = DayTheme, NightTheme = NightTheme, CollectionThemes = CollectionThemes, RecentSearches = RecentSearches };
    }

    /// <summary>Saves the current look under <paramref name="name"/>, replacing a theme of the same name.</summary>
    public GridAppearance SaveTheme(string name)
    {
        name = name.Trim();
        if (name.Length == 0)
            return this;
        var themes = Themes.Where(item => !string.Equals(item.Name, name, StringComparison.CurrentCultureIgnoreCase)).ToList();
        themes.Add(new GridSavedTheme(name, Look().ToJson()));
        return this with { Themes = themes };
    }

    /// <summary>Takes a saved theme's look, keeping the saved themes and their rules.</summary>
    public GridAppearance UseTheme(string name)
    {
        var theme = Themes.FirstOrDefault(item => item.Name == name);
        return theme is null ? this : FromJson(theme.Look) with
        {
            Themes = Themes, DayTheme = DayTheme, NightTheme = NightTheme, CollectionThemes = CollectionThemes, RecentSearches = RecentSearches
        };
    }

    public GridAppearance DeleteTheme(string name)
    {
        var themes = Themes.Where(item => item.Name != name).ToList();
        return this with
        {
            Themes = themes,
            DayTheme = DayTheme == name ? "" : DayTheme,
            NightTheme = NightTheme == name ? "" : NightTheme,
            CollectionThemes = CollectionThemes.Where(pair => pair.Value != name).ToDictionary(pair => pair.Key, pair => pair.Value)
        };
    }

    public static GridAppearance Default { get; } = new();

    /// <summary>Two looks are equal when they save the same: the theme lists compare by content, not by reference.</summary>
    public bool Equals(GridAppearance? other) => other is not null && (ReferenceEquals(this, other) || ToJson() == other.ToJson());

    public override int GetHashCode() => ToJson().GetHashCode(StringComparison.Ordinal);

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
            FolderOpen = Enum.IsDefined(FolderOpen) ? FolderOpen : GridFolderOpen.Inline,
            BackgroundBlur = Math.Clamp(BackgroundBlur, 0, 100),
            BackgroundShade = Math.Clamp(BackgroundShade, -50, 50),
            IconCorners = Math.Clamp(IconCorners, 0, 4),
            IconFrame = Enum.IsDefined(IconFrame) ? IconFrame : GridIconFrame.White,
            Names = Enum.IsDefined(Names) ? Names : GridNameMode.OnSelect,
            Spacing = Math.Clamp(Spacing, 50, 200),
            Selection = Enum.IsDefined(Selection) ? Selection : GridSelectionStyle.Glow,
            SelectionColor = string.IsNullOrEmpty(SelectionColor) ? "" : GridColors.Valid(SelectionColor, ""),
            SelectionScale = Math.Clamp(SelectionScale, 100, 115),
            Jump = Enum.IsDefined(Jump) ? Jump : GridJumpButton.L3,
            Hidden = Hidden & (GridChrome.Profile | GridChrome.Collection | GridChrome.Search | GridChrome.Music | GridChrome.Videos
                | GridChrome.Clock | GridChrome.Song | GridChrome.Hints | GridChrome.Tabs),
            Typography = Enum.IsDefined(Typography) ? Typography : GridTypography.Rounded,
            Details = Details & GridDetails.Default | Details & (GridDetails.Installed | GridDetails.Rating),
            SoundVolume = Math.Clamp(SoundVolume, 0, 100),
            Themes = (Themes ?? []).Where(theme => theme is { Name.Length: > 0 and <= 40, Look.Length: > 0 }).Take(24).ToList(),
            DayTheme = DayTheme ?? "",
            NightTheme = NightTheme ?? "",
            CollectionThemes = CollectionThemes ?? new Dictionary<string, string>(),
            RecentSearches = (RecentSearches ?? []).Where(text => text is { Length: > 0 and <= 160 }).Take(6).ToList()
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

/// <summary>Four ready looks of Personalizar Cuadrícula › Temas (2026-12-20): background, icons and selection together.</summary>
public static class GridLooks
{
    public static readonly (string Spanish, string English, GridAppearance Look)[] Presets =
    [
        ("Nube", "Cloud", GridAppearance.Default),
        ("Noche", "Night", GridAppearance.Default with
        {
            Background = GridBackgroundKind.Theme, Color = "1e2a45", Color2 = "0c111f", Particles = true, SelectionColor = "7fa8ff"
        }),
        ("Neón", "Neon", GridAppearance.Default with
        {
            Background = GridBackgroundKind.Gradient, Color = "3a0d5e", Color2 = "a3166e", Dots = false, IconFrame = GridIconFrame.Colour,
            Selection = GridSelectionStyle.Pulse, SelectionColor = "ff4fd8", IconCorners = 3
        }),
        ("Papel", "Paper", GridAppearance.Default with
        {
            Background = GridBackgroundKind.Gradient, Color = "f7f0e1", Color2 = "e6d8bb", Selection = GridSelectionStyle.Ring, SelectionColor = "8a6a3a",
            Typography = GridTypography.Classic, IconShadow = false, IconCorners = 1
        })
    ];
}
