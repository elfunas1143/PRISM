using System.Globalization;
using System.Text.Json;

namespace ProjectLauncher.Core;

public enum GridAnalogStyle
{
    Classic, Minimal, Retro, Elegant, Skeleton, Neon, Pixel, Terminal, Astronomical, Steampunk, Holographic,
    Glass, DayNight, Phantom, PlayStation, GameBoy, DarkHour, Fog, Jewel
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

    public bool SupportsDate => Style is GridAnalogStyle.Elegant or GridAnalogStyle.Phantom or GridAnalogStyle.DarkHour;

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

    // Local minutes since midnight. The phase belongs to the most recent transition, even after midnight.
    public (int Phase, int Previous, float Blend) Sky(DateTime time, bool smooth)
    {
        (int At, int Phase)[] schedule =
        [
            (Choice("dawn", 360, 1439), 0), (Choice("day", 540, 1439), 1),
            (Choice("sunset", 1080, 1439), 2), (Choice("night", 1260, 1439), 3)
        ];
        Array.Sort(schedule, (left, right) => (left.At, left.Phase).CompareTo((right.At, right.Phase)));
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
