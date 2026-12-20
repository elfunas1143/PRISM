using System.Globalization;

namespace ProjectLauncher.Core;

public enum GridClockTheme { DarkHour, Fog, Jewel }

/// <summary>Decoration settings shared by the two editors, stored separately for each clock and theme.</summary>
public sealed record GridClockThemes
{
    private static readonly HashSet<string> RetiredOptions =
    [
        "DarkHour.auto", "DarkHour.start", "DarkHour.end", "Fog.auto", "Fog.start", "Fog.end", "Fog.radio",
        "Jewel.dayCharacters", "Jewel.outfit", "Jewel.expression"
    ];

    public Dictionary<string, string> Values { get; init; } = new(StringComparer.Ordinal);

    public GridClockThemeOptions For(GridClockTheme theme) => new(this, theme);

    internal GridClockThemes Reset(GridClockTheme theme)
    {
        string prefix = theme + ".";
        return this with
        {
            Values = Values.Where(pair => !pair.Key.StartsWith(prefix, StringComparison.Ordinal))
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)
        };
    }

    public bool Equals(GridClockThemes? other) => other is not null && Values.Count == other.Values.Count
        && Values.All(pair => other.Values.TryGetValue(pair.Key, out string? value) && pair.Value == value);

    public override int GetHashCode() => Values.Aggregate(0, (hash, pair) => hash ^ HashCode.Combine(pair.Key, pair.Value));

    internal GridClockThemes Normalized() => this with
    {
        Values = Values?.Where(pair => !RetiredOptions.Contains(pair.Key) && pair.Key.Length <= 64 && pair.Value is { Length: <= 16 }).Take(128)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal) ?? new(StringComparer.Ordinal)
    };
}

public readonly record struct GridClockThemeOptions(GridClockThemes Store, GridClockTheme Theme)
{
    /// <summary>The design of the analog clock, and of the digital one in the first four designs every theme shares.</summary>
    public int Selected => Choice("variant", 0, 3);
    /// <summary>The digital Precious Jewel clock adds four designs of its own.</summary>
    public int SelectedDigital => Choice("variant", 0, Theme == GridClockTheme.Jewel ? 7 : 3);

    public bool Enabled(string key, bool fallback = true) => bool.TryParse(Value(key), out bool value) ? value : fallback;
    public int Choice(string key, int fallback, int maximum) => int.TryParse(Value(key), CultureInfo.InvariantCulture, out int value)
        ? Math.Clamp(value, 0, maximum) : fallback;

    public string Colour(string key, string fallback) => GridColors.Valid(Value(key), fallback);
    public GridClockThemes Set(string key, string value) =>
        Store with { Values = new Dictionary<string, string>(Store.Values, StringComparer.Ordinal) { [Key(key)] = value } };

    private string? Value(string key) => Store.Values.GetValueOrDefault(Key(key));
    private string Key(string key) => $"{Theme}.{key}";
}
