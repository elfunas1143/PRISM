using System.Globalization;
using System.Text.Json;

namespace ProjectLauncher.Core;

public enum GridClockStyle { Default, Minimal, Flip, Led, Circular, Vertical, DarkHour, Fog, Jewel }
public enum GridClockTypeface { Sans, Serif, Monospace }

public sealed record GridClock
{
    public GridClockStyle Style { get; init; }
    public bool? Use24Hour { get; init; }
    public bool ShowSeconds { get; init; }
    public bool HideDefaultDate { get; init; }
    public bool HideMinimalDate { get; init; }
    public bool MinimalDark { get; init; }
    public bool CircularLight { get; init; }
    public string DefaultColor { get; init; } = "3a6fe0";
    public string RingColor { get; init; } = "54d8ef";
    public string VerticalBackground { get; init; } = "151823";
    public string VerticalInk { get; init; } = "ffffff";
    public GridClockTypeface Typeface { get; init; }
    public GridClockThemes Themes { get; init; } = new();

    public GridClockTheme? Theme => Style switch
    {
        GridClockStyle.DarkHour => GridClockTheme.DarkHour,
        GridClockStyle.Fog => GridClockTheme.Fog,
        GridClockStyle.Jewel => GridClockTheme.Jewel,
        _ => null
    };

    public bool HasSeconds => ShowSeconds && Style != GridClockStyle.Vertical;
    public bool Is24Hour(CultureInfo culture) => Use24Hour ?? !culture.DateTimeFormat.ShortTimePattern.Contains('t');
    public string Digits(DateTime time, CultureInfo culture) =>
        time.ToString((Is24Hour(culture) ? "HH:mm" : "hh:mm") + (HasSeconds ? ":ss" : ""), CultureInfo.InvariantCulture);
    public string Period(DateTime time, CultureInfo culture) =>
        Is24Hour(culture) ? "" : time.ToString("tt", culture);

    public GridClock ResetStyle()
    {
        var defaults = new GridClock();
        return Style switch
        {
            GridClockStyle.Default => this with { HideDefaultDate = defaults.HideDefaultDate, DefaultColor = defaults.DefaultColor },
            GridClockStyle.Minimal => this with { HideMinimalDate = defaults.HideMinimalDate, MinimalDark = defaults.MinimalDark },
            GridClockStyle.Circular => this with { CircularLight = defaults.CircularLight, RingColor = defaults.RingColor },
            GridClockStyle.Vertical => this with
            {
                VerticalBackground = defaults.VerticalBackground, VerticalInk = defaults.VerticalInk, Typeface = defaults.Typeface
            },
            _ when Theme is { } theme => this with { Themes = Themes.Reset(theme) },
            _ => this
        };
    }

    internal static GridClock Read(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<GridClock>(json)?.Normalized() ?? new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    internal GridClock Normalized() => this with
    {
        Style = Enum.IsDefined(Style) ? Style : GridClockStyle.Default,
        Themes = Themes?.Normalized() ?? new(),
        Typeface = Enum.IsDefined(Typeface) ? Typeface : GridClockTypeface.Sans,
        DefaultColor = GridColors.Valid(DefaultColor, "3a6fe0"),
        RingColor = GridColors.Valid(RingColor, "54d8ef"),
        VerticalBackground = GridColors.Valid(VerticalBackground, "151823"),
        VerticalInk = GridColors.Valid(VerticalInk, "ffffff")
    };
}
