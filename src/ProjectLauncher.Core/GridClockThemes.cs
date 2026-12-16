using System.Globalization;

namespace ProjectLauncher.Core;

public enum GridClockTheme { DarkHour, Fog, Jewel }

/// <summary>Decoration settings shared by the two editors, stored separately for each clock and theme.</summary>
public sealed record GridClockThemes
{
    public Dictionary<string, string> Values { get; init; } = new(StringComparer.Ordinal);

    public GridClockThemeOptions For(GridClockTheme theme) => new(this, theme);

    public bool Equals(GridClockThemes? other) => other is not null && Values.Count == other.Values.Count
        && Values.All(pair => other.Values.TryGetValue(pair.Key, out string? value) && pair.Value == value);

    public override int GetHashCode() => Values.Aggregate(0, (hash, pair) => hash ^ HashCode.Combine(pair.Key, pair.Value));

    internal GridClockThemes Normalized() => this with
    {
        Values = Values?.Where(pair => pair.Key.Length <= 64 && pair.Value is { Length: <= 16 }).Take(128)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal) ?? new(StringComparer.Ordinal)
    };
}

public readonly record struct GridClockThemeOptions(GridClockThemes Store, GridClockTheme Theme)
{
    public int Selected => Choice("variant", 0, 3);
    public bool Scheduled => Theme != GridClockTheme.Jewel && Enabled("auto", false);
    public bool Radio => Theme == GridClockTheme.Fog && Enabled("radio", false);
    public int Start => Choice("start", Theme == GridClockTheme.Fog ? 1320 : 0, 1439);
    public int End => Choice("end", Theme == GridClockTheme.Fog ? 360 : 60, 1439);

    public int Variant(DateTime now) => Scheduled && InPeriod(now) ? 1 : Selected;

    public bool InPeriod(DateTime now)
    {
        int start = Start;
        int end = End;
        int minute = now.Hour * 60 + now.Minute;
        return start != end && (start < end ? minute >= start && minute < end : minute >= start || minute < end);
    }

    public bool Enabled(string key, bool fallback = true) => bool.TryParse(Value(key), out bool value) ? value : fallback;
    public int Choice(string key, int fallback, int maximum) => int.TryParse(Value(key), CultureInfo.InvariantCulture, out int value)
        ? Math.Clamp(value, 0, maximum) : fallback;

    public string Colour(string key, string fallback) => GridColors.Valid(Value(key), fallback);
    public GridClockThemes Set(string key, string value) =>
        Store with { Values = new Dictionary<string, string>(Store.Values, StringComparer.Ordinal) { [Key(key)] = value } };

    private string? Value(string key) => Store.Values.GetValueOrDefault(Key(key));
    private string Key(string key) => $"{Theme}.{key}";
}
