using System.Globalization;
using System.Text.Json;

namespace ProjectLauncher.Core;

/// <summary>
/// The design chosen for a last game, random game, image, application or music widget, and its options (2026-12-20).
/// Clocks and time played keep their own records.
/// </summary>
public sealed record GridWidgetLook
{
    public int Style { get; init; }
    public Dictionary<string, string> Options { get; init; } = new(StringComparer.Ordinal);

    /// <summary>How many designs each kind offers.</summary>
    public static int Count(GridWidgetKind kind) => kind switch
    {
        GridWidgetKind.LastGame => 12,
        GridWidgetKind.RandomGame or GridWidgetKind.Image or GridWidgetKind.App or GridWidgetKind.Music => 6,
        _ => 0
    };

    public static bool Supports(GridWidgetKind kind) => Count(kind) > 0;

    public string Colour(string option, string fallback) => GridColors.Valid(Value(option), fallback);
    public bool Toggle(string option, bool fallback = true) => bool.TryParse(Value(option), out bool value) ? value : fallback;
    public int Choice(string option, int fallback, int maximum) => int.TryParse(Value(option), CultureInfo.InvariantCulture, out int value)
        ? Math.Clamp(value, 0, maximum) : fallback;
    public string Text(string option) => Value(option) ?? "";

    public GridWidgetLook With(string option, string value) =>
        this with { Options = new Dictionary<string, string>(Options, StringComparer.Ordinal) { [option] = value } };

    private string? Value(string option) => Options.GetValueOrDefault(option);

    internal GridWidgetLook Normalized(GridWidgetKind kind) => this with
    {
        Style = Math.Clamp(Style, 0, Math.Max(0, Count(kind) - 1)),
        Options = Options?.Where(pair => pair.Key.Length <= 32 && pair.Value is { Length: <= 80 }).Take(32)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal) ?? new(StringComparer.Ordinal)
    };

    internal static GridWidgetLook Read(string json, GridWidgetKind kind)
    {
        try
        {
            return JsonSerializer.Deserialize<GridWidgetLook>(json)?.Normalized(kind) ?? new();
        }
        catch (JsonException)
        {
            return new();
        }
    }
}
