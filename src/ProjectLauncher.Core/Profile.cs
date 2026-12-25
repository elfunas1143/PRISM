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
    All = Grid | Shelf | Xmb | Panel | Wii | Spiral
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
        if (StartupInterface is not (LauncherInterface.Grid or LauncherInterface.Shelf or LauncherInterface.Xmb or LauncherInterface.Panel or LauncherInterface.Wii or LauncherInterface.Spiral)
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
