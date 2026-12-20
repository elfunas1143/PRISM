using System.Globalization;
using System.Text.Json;

namespace ProjectLauncher.Core;

public enum GridAnalogStyle
{
    Classic, Minimal, Retro, Elegant, Skeleton, Neon, Pixel, Terminal, Astronomical, Steampunk, Holographic,
    Glass, DayNight, Phantom, PlayStation, GameBoy, DarkHour, Fog, Jewel,
    WorldClock, Complications, MinutePie, RotatingRing, Orbits, Radar, Speedometer, Runes, Vinyl, Bauhaus, PaperCut, Compass
}

public sealed record GridAnalogClock
{
    public GridAnalogStyle Style { get; init; }
    public bool ShowSecondHand { get; init; } = true;
    public bool Sweep { get; init; }
    public bool ShowDate { get; init; } = true;
    public Dictionary<string, string> Options { get; init; } = new(StringComparer.Ordinal);
    public GridClockThemes Themes { get; init; } = new();

    public GridClockTheme? Theme => Style switch
    {
        GridAnalogStyle.DarkHour => GridClockTheme.DarkHour,
        GridAnalogStyle.Fog => GridClockTheme.Fog,
        GridAnalogStyle.Jewel => GridClockTheme.Jewel,
        _ => null
    };

    /// <summary>The designs whose date can be hidden; the rest always show it or have none, and the themes keep their own option.</summary>
    public bool SupportsDate => Style is not (GridAnalogStyle.DayNight or GridAnalogStyle.Phantom or GridAnalogStyle.Terminal
        or GridAnalogStyle.Holographic or GridAnalogStyle.Glass or GridAnalogStyle.GameBoy) && Theme is null;

    public string Colour(string option, string fallback) => GridColors.Valid(Value(option), fallback);
    public bool Toggle(string option, bool fallback = true) => bool.TryParse(Value(option), out bool value) ? value : fallback;
    public int Choice(string option, int fallback, int maximum) => int.TryParse(Value(option), CultureInfo.InvariantCulture, out int value)
        ? Math.Clamp(value, 0, maximum) : fallback;

    public GridAnalogClock With(string option, string value) =>
        this with { Options = new Dictionary<string, string>(Options, StringComparer.Ordinal) { [Key(option)] = value } };

    public GridAnalogClock ResetStyle()
    {
        string prefix = Key("");
        return this with
        {
            Options = Options.Where(pair => !pair.Key.StartsWith(prefix, StringComparison.Ordinal))
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
            Themes = Theme is { } theme ? Themes.Reset(theme) : Themes
        };
    }

    private string? Value(string option) => Options.GetValueOrDefault(Key(option));
    private string Key(string option) => $"{Style}.{option}";

    // Fixed local schedule in minutes since midnight: sunrise 06:00, day 09:00, sunset 18:00, night 21:00.
    private static readonly (int At, int Phase)[] SkySchedule = [(360, 0), (540, 1), (1080, 2), (1260, 3)];

    // The phase belongs to the most recent transition, even after midnight.
    public (int Phase, int Previous, float Blend) Sky(DateTime time, bool smooth)
    {
        var schedule = SkySchedule;
        double at = time.TimeOfDay.TotalMinutes;
        int index = Array.FindLastIndex(schedule, item => item.At <= at);
        if (index < 0)
            index = schedule.Length - 1;
        int previous = (index + schedule.Length - 1) % schedule.Length;
        double elapsed = (at - schedule[index].At + 1440) % 1440;
        int spacing = (schedule[(index + 1) % schedule.Length].At - schedule[index].At + 1440) % 1440;
        double duration = Math.Clamp(spacing, 1, 30);
        return (schedule[index].Phase, schedule[previous].Phase, smooth ? (float)Math.Min(1, elapsed / duration) : 1);
    }

    internal static GridAnalogClock Read(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<GridAnalogClock>(json)?.Normalized() ?? new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    internal GridAnalogClock Normalized() => this with
    {
        Style = Enum.IsDefined(Style) ? Style : GridAnalogStyle.Classic,
        Themes = Themes?.Normalized() ?? new(),
        Options = Options?.Where(pair => pair.Key.Length <= 64 && pair.Value is { Length: <= 16 }).Take(128)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal) ?? new(StringComparer.Ordinal)
    };
}
