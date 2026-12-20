using System.Globalization;
using System.Text.Json;

namespace ProjectLauncher.Core;

public enum PlayTimeStyle { Mechanical, Led, Flip, ArcadeTicket, Newspaper, GameBoy, Crt, Synthwave, Steampunk, PhantomThief, DarkHour, Fog, Jewel,
    Goal, Chart, Calendar, Hourglass, Medals, Comparison }
public enum PlayTimePeriod { Total, Today, Week, Month, Year }
public enum PlayTimeFormat { Hours, Minutes, Seconds }

public sealed record GridPlayTime
{
    public PlayTimeStyle Style { get; init; }
    public PlayTimePeriod Period { get; init; }
    public PlayTimeFormat Format { get; init; } = PlayTimeFormat.Minutes;
    public bool Specific { get; init; }
    public long? GameId { get; init; }
    public bool ShowTitle { get; init; } = true;
    public bool ShowPeriod { get; init; } = true;
    public bool ShowName { get; init; } = true;
    public bool ShowImage { get; init; } = true;
    public bool UseLogo { get; init; }
    public Dictionary<PlayTimeStyle, Dictionary<string, string>> Designs { get; init; } = [];

    public string Value(string key, string fallback) =>
        Designs.GetValueOrDefault(Style)?.GetValueOrDefault(key) ?? fallback;

    public int Choice(string key, int fallback, int max) =>
        int.TryParse(Value(key, ""), CultureInfo.InvariantCulture, out int value) ? Math.Clamp(value, 0, max) : fallback;

    public bool Enabled(string key, bool fallback = true) => bool.TryParse(Value(key, ""), out bool value) ? value : fallback;
    public string Colour(string key, string fallback) => GridColors.Valid(Value(key, fallback), fallback);

    public GridPlayTime Set(string key, string value)
    {
        Dictionary<string, string> design = Designs.GetValueOrDefault(Style) is { } previous ? new(previous) : [];
        design[key] = value;
        return this with { Designs = new(Designs) { [Style] = design } };
    }

    public GridPlayTime ResetStyle()
    {
        var designs = new Dictionary<PlayTimeStyle, Dictionary<string, string>>(Designs);
        designs.Remove(Style);
        return this with { Designs = designs, ShowTitle = true, ShowPeriod = true, ShowName = true, ShowImage = true, UseLogo = false };
    }

    public string Digits(TimeSpan time, bool withUnits)
    {
        long hours = Math.Max(0, time.Ticks / TimeSpan.TicksPerHour);
        string count = hours.ToString(CultureInfo.InvariantCulture);
        if (Format == PlayTimeFormat.Hours)
            return count + (withUnits ? "h" : "");
        string minutes = time.Minutes.ToString("00", CultureInfo.InvariantCulture);
        string seconds = time.Seconds.ToString("00", CultureInfo.InvariantCulture);
        return withUnits
            ? $"{count}h {minutes}m" + (Format == PlayTimeFormat.Seconds ? $" {seconds}s" : "")
            : $"{count}:{minutes}" + (Format == PlayTimeFormat.Seconds ? $":{seconds}" : "");
    }

    public DateTimeOffset? Start(DateTimeOffset now, TimeZoneInfo zone)
    {
        var day = TimeZoneInfo.ConvertTime(now, zone).Date;
        DateTime? start = Period switch
        {
            PlayTimePeriod.Today => day,
            PlayTimePeriod.Week => day.AddDays(-((int)day.DayOfWeek + 6) % 7),
            PlayTimePeriod.Month => new DateTime(day.Year, day.Month, 1),
            PlayTimePeriod.Year => new DateTime(day.Year, 1, 1),
            _ => null
        };
        if (start is null)
            return null;
        var local = start.Value;
        while (zone.IsInvalidTime(local))
            local = local.AddMinutes(1);
        var offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset);
    }

    internal GridPlayTime Normalized() => this with
    {
        Style = Enum.IsDefined(Style) ? Style : PlayTimeStyle.Mechanical,
        Period = Enum.IsDefined(Period) ? Period : PlayTimePeriod.Total,
        Format = Enum.IsDefined(Format) ? Format : PlayTimeFormat.Minutes,
        GameId = GameId > 0 ? GameId : null,
        Designs = Designs?.Where(pair => Enum.IsDefined(pair.Key) && pair.Value is not null)
            .ToDictionary(pair => pair.Key, pair => pair.Value) ?? []
    };

    internal static GridPlayTime Read(string json)
    {
        try { return JsonSerializer.Deserialize<GridPlayTime>(json)?.Normalized() ?? new(); }
        catch (JsonException) { return new(); }
    }
}
