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

public sealed record ProfileSettings(LauncherLanguage Language, LauncherInterface Interfaces, LauncherInterface StartupInterface)
{
    public DisplayPreferences Display { get; init; } = DisplayPreferences.Default;
    public static LauncherLanguage DetectLanguage(CultureInfo culture) =>
        culture.TwoLetterISOLanguageName == "es" ? LauncherLanguage.Spanish : LauncherLanguage.English;

    internal void Validate()
    {
        Display.Validate();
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
