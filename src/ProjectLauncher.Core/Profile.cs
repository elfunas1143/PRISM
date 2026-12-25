using System.Globalization;

namespace ProjectLauncher.Core;

[Flags]
public enum LauncherInterface
{
    Grid = 1,
    Shelf = 2,
    Xmb = 4,
    /// <summary>The panel in the manner of the first Xbox: an orb, wire mesh and one screen per section.</summary>
    Panel = 8,
    /// <summary>The menu of channels in the manner of the Wii: twelve moving squares a page and a pointing hand.</summary>
    Wii = 16,
    /// <summary>«Espiral», in the manner of the Dreamcast: floating icons over a sky and a memory card with a screen.</summary>
    Spiral = 32,
    /// <summary>«Espectro», in the manner of the first PlayStation: ragged rainbows over a dark blue, or its grey tiles.</summary>
    Spectrum = 64,
    /// <summary>«Torres», in the manner of the PlayStation 2: a black menu with a ring of lights and a city of hours played.</summary>
    Towers = 128,
    /// <summary>«Plaza», in the manner of the Wii U: a light grid of icons and a square with people around the games.</summary>
    Plaza = 256,
    /// <summary>«Cubo», in the manner of the GameCube: a glass cube with four faces and a calendar of sessions.</summary>
    Cube = 512,
    /// <summary>«Nave», in the manner of the Saturn: the dashboard of a ship, and games that are planets.</summary>
    Ship = 1024,
    /// <summary>«Burbujas», in the manner of the PlayStation Vita: bubbles over waves and windows that peel off.</summary>
    Bubbles = 2048,
    All = Grid | Shelf | Xmb | Panel | Wii | Spiral | Spectrum | Towers | Plaza | Cube | Ship | Bubbles
}

public static class LauncherInterfaces
{
    /// <summary>The six that share one frame (2026-12-25).</summary>
    public static readonly LauncherInterface[] Consoles = [LauncherInterface.Spectrum, LauncherInterface.Towers, LauncherInterface.Cube, LauncherInterface.Plaza, LauncherInterface.Ship, LauncherInterface.Bubbles];
    public static bool IsConsole(this LauncherInterface type) => Array.IndexOf(Consoles, type) >= 0;
}

public enum LauncherLanguage
{
    Spanish = 1,
    English = 2
}

public enum ResourceDownloadMode { OnDemand, Prefetch }

public sealed record ResourcePreferences(int Kinds = ResourcePreferences.AllKinds, ResourceDownloadMode Mode = ResourceDownloadMode.OnDemand)
{
    public const int AllKinds = (1 << 14) - 1;
    public static ResourcePreferences Default { get; } = new();

    public bool Includes(ResourceKind kind) => (Kinds & Bit(kind)) != 0;
    public bool Allows(LauncherInterface interfaces, ResourceKind kind) => Includes(kind) && ResourceStore.Uses(interfaces, kind);
    public static int Bit(ResourceKind kind) => 1 << ((int)kind - 1);

    internal void Validate()
    {
        if ((Kinds & ~AllKinds) != 0 || !Enum.IsDefined(Mode))
            throw new ArgumentException("Invalid resource preferences.");
    }
}

public sealed record ProfileSettings(LauncherLanguage Language, LauncherInterface Interfaces, LauncherInterface StartupInterface)
{
    public DisplayPreferences Display { get; init; } = DisplayPreferences.Default;
    public ResourcePreferences Resources { get; init; } = ResourcePreferences.Default;
    /// <summary>The start of each console is seen on arriving at its interface.</summary>
    public bool Intros { get; init; } = true;
    public static LauncherLanguage DetectLanguage(CultureInfo culture) =>
        culture.TwoLetterISOLanguageName == "es" ? LauncherLanguage.Spanish : LauncherLanguage.English;

    internal void Validate()
    {
        Display.Validate();
        Resources.Validate();
        if (!Enum.IsDefined(Language))
            throw new ArgumentOutOfRangeException(nameof(Language));
        if (Interfaces == 0 || (Interfaces & ~LauncherInterface.All) != 0)
            throw new ArgumentOutOfRangeException(nameof(Interfaces));
        if (!StartupInterface.IsConsole() && StartupInterface is not (LauncherInterface.Grid or LauncherInterface.Shelf or LauncherInterface.Xmb or LauncherInterface.Panel or LauncherInterface.Wii or LauncherInterface.Spiral)
            || !Interfaces.HasFlag(StartupInterface))
            throw new ArgumentOutOfRangeException(nameof(StartupInterface));
    }
}

public sealed record LauncherProfile(long Id, string Name, ProfileSettings Settings);

/// <summary>R15: a profile's avatar: one of the launcher's own (by key), a PNG picture of the user's, or neither.</summary>
public sealed record ProfileAvatar(string? Preset, byte[]? Image)
{
    public static ProfileAvatar Initial { get; } = new(null, null);

    public static bool IsPresetKey(string key) =>
        key.Length is >= 1 and <= 32 && key.All(letter => letter is >= 'a' and <= 'z' or >= '0' and <= '9' or '-');

    public static bool IsPng(byte[] image) => image.Length is >= 8 and <= ProfileStore.MaxAvatarBytes
        && image.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
}
