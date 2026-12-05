using System.Globalization;

namespace ProjectLauncher.Core;

[Flags]
public enum LauncherInterface
{
    Grid = 1,
    Shelf = 2,
    Xmb = 4,
    All = Grid | Shelf | Xmb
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
        if (StartupInterface is not (LauncherInterface.Grid or LauncherInterface.Shelf or LauncherInterface.Xmb)
            || !Interfaces.HasFlag(StartupInterface))
            throw new ArgumentOutOfRangeException(nameof(StartupInterface));
    }
}

public sealed record LauncherProfile(long Id, string Name, ProfileSettings Settings);
