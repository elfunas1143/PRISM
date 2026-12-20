using System.Globalization;

namespace ProjectLauncher.Core;

/// <summary>The cities of the two-time-zone clock, with their Windows time zone.</summary>
public static class GridClockZones
{
    public sealed record City(string Spanish, string English, string Zone);

    public static IReadOnlyList<City> Cities { get; } =
    [
        new("Tokio", "Tokyo", "Tokyo Standard Time"),
        new("Nueva York", "New York", "Eastern Standard Time"),
        new("Los Ángeles", "Los Angeles", "Pacific Standard Time"),
        new("Ciudad de México", "Mexico City", "Central Standard Time (Mexico)"),
        new("Bogotá", "Bogotá", "SA Pacific Standard Time"),
        new("Buenos Aires", "Buenos Aires", "Argentina Standard Time"),
        new("Madrid", "Madrid", "Romance Standard Time"),
        new("Londres", "London", "GMT Standard Time"),
        new("Seúl", "Seoul", "Korea Standard Time"),
        new("Sídney", "Sydney", "AUS Eastern Standard Time")
    ];

    /// <summary>The time in the city, or UTC when Windows does not know its zone.</summary>
    public static DateTime Time(int city, DateTime local)
    {
        try
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(Cities[Math.Clamp(city, 0, Cities.Count - 1)].Zone);
            return TimeZoneInfo.ConvertTime(local, TimeZoneInfo.Local, zone);
        }
        catch (Exception error) when (error is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return local.ToUniversalTime();
        }
    }

    /// <summary>"+8 h", "−6 h" or "+5,5 h": how far ahead the other time is.</summary>
    public static string Difference(DateTime local, DateTime other, CultureInfo culture)
    {
        double hours = Math.Round((other - local).TotalHours * 2, MidpointRounding.AwayFromZero) / 2;
        string sign = hours < 0 ? "−" : "+";
        return sign + Math.Abs(hours).ToString("0.#", culture) + " h";
    }
}

/// <summary>Sunrise and sunset without a connection, from a place near the Windows time zone.</summary>
public static class GridClockSun
{
    // Approximate latitude and longitude of the main city of each zone; others use the zone's offset.
    private static readonly Dictionary<string, (double Latitude, double Longitude)> Places = new(StringComparer.Ordinal)
    {
        ["Central Standard Time (Mexico)"] = (19.43, -99.13), ["Mountain Standard Time (Mexico)"] = (23.2, -106.4),
        ["Pacific Standard Time (Mexico)"] = (32.5, -117.0), ["Eastern Standard Time (Mexico)"] = (21.16, -86.85),
        ["Romance Standard Time"] = (40.42, -3.70), ["W. Europe Standard Time"] = (52.52, 13.40), ["GMT Standard Time"] = (51.51, -0.13),
        ["Central Europe Standard Time"] = (50.08, 14.44), ["Central European Standard Time"] = (52.23, 21.01),
        ["E. Europe Standard Time"] = (44.43, 26.10), ["Canary Standard Time"] = (28.12, -15.43),
        ["SA Pacific Standard Time"] = (4.71, -74.07), ["Argentina Standard Time"] = (-34.60, -58.38),
        ["Pacific SA Standard Time"] = (-33.45, -70.67), ["SA Western Standard Time"] = (10.48, -66.90),
        ["Venezuela Standard Time"] = (10.48, -66.90), ["E. South America Standard Time"] = (-23.55, -46.63),
        ["Central America Standard Time"] = (14.63, -90.51), ["Montevideo Standard Time"] = (-34.90, -56.16),
        ["Paraguay Standard Time"] = (-25.26, -57.58), ["Bolivia Standard Time"] = (-16.50, -68.15),
        ["Cuba Standard Time"] = (23.11, -82.37), ["Eastern Standard Time"] = (40.71, -74.01),
        ["Central Standard Time"] = (41.88, -87.63), ["Mountain Standard Time"] = (39.74, -104.99),
        ["Pacific Standard Time"] = (34.05, -118.24), ["Tokyo Standard Time"] = (35.68, 139.69),
        ["Korea Standard Time"] = (37.57, 126.98), ["China Standard Time"] = (39.90, 116.40),
        ["AUS Eastern Standard Time"] = (-33.87, 151.21), ["India Standard Time"] = (28.61, 77.21)
    };

    public static (double Latitude, double Longitude) Place(TimeZoneInfo zone) =>
        Places.TryGetValue(zone.Id, out var place) ? place : (40, zone.BaseUtcOffset.TotalHours * 15);

    /// <summary>
    /// Local sunrise and sunset as times of day, with the NOAA approximation. Where the sun does not rise or set that day,
    /// both are null.
    /// </summary>
    public static (TimeSpan Rise, TimeSpan Set)? Times(DateTime day, double latitude, double longitude, double utcOffsetHours)
    {
        double gamma = 2 * Math.PI / 365 * (day.DayOfYear - 1);
        double equation = 229.18 * (0.000075 + 0.001868 * Math.Cos(gamma) - 0.032077 * Math.Sin(gamma)
            - 0.014615 * Math.Cos(2 * gamma) - 0.040849 * Math.Sin(2 * gamma));
        double declination = 0.006918 - 0.399912 * Math.Cos(gamma) + 0.070257 * Math.Sin(gamma) - 0.006758 * Math.Cos(2 * gamma)
            + 0.000907 * Math.Sin(2 * gamma) - 0.002697 * Math.Cos(3 * gamma) + 0.00148 * Math.Sin(3 * gamma);
        double phi = latitude * Math.PI / 180;
        double cosine = Math.Cos(90.833 * Math.PI / 180) / (Math.Cos(phi) * Math.Cos(declination)) - Math.Tan(phi) * Math.Tan(declination);
        if (cosine is < -1 or > 1)
            return null;
        double angle = Math.Acos(cosine) * 180 / Math.PI;
        double noon = 720 - 4 * longitude - equation + utcOffsetHours * 60;
        return (Minutes(noon - 4 * angle), Minutes(noon + 4 * angle));

        static TimeSpan Minutes(double value) => TimeSpan.FromMinutes(((value % 1440) + 1440) % 1440);
    }

    public static (TimeSpan Rise, TimeSpan Set) Today(DateTime now)
    {
        var zone = TimeZoneInfo.Local;
        var (latitude, longitude) = Place(zone);
        return Times(now.Date, latitude, longitude, zone.GetUtcOffset(now).TotalHours)
            ?? (TimeSpan.FromHours(7), TimeSpan.FromHours(19));
    }

    /// <summary>The age of the moon in days since the last new moon, from a known new moon.</summary>
    public static double MoonAge(DateTime day)
    {
        const double month = 29.530588853;
        double days = (day.ToUniversalTime() - new DateTime(2000, 1, 6, 18, 14, 0, DateTimeKind.Utc)).TotalDays;
        return ((days % month) + month) % month;
    }

    /// <summary>One of eight phases, 0 a new moon and 4 a full moon.</summary>
    public static int MoonPhase(DateTime day) => (int)Math.Floor(MoonAge(day) / 29.530588853 * 8 + 0.5) % 8;
}

/// <summary>The time in words, rounded down to five minutes, as a sentence and as the lit words of a letter grid.</summary>
public static class GridClockWords
{
    public static readonly string[] SpanishGrid =
        ["ESONELASUNA", "DOSITRESORE", "CUATROCINCO", "SEISASIETEN", "OCHONUEVEYO", "LADIEZSONCE", "DOCELYMENOS", "OVEINTEDIEZ", "VEINTICINCO", "MEDIACUARTO"];
    public static readonly string[] EnglishGrid =
        ["ITLISASAMPM", "ACQUARTERDC", "TWENTYFIVEX", "HALFSTENFTO", "PASTERUNINE", "ONESIXTHREE", "FOURFIVETWO", "EIGHTELEVEN", "SEVENTWELVE", "TENSEOCLOCK"];

    private static readonly string[] SpanishHours = ["doce", "una", "dos", "tres", "cuatro", "cinco", "seis", "siete", "ocho", "nueve", "diez", "once"];
    private static readonly string[] EnglishHours = ["twelve", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven"];
    // Row, first column and last column of each word in the grids.
    private static readonly (int Row, int From, int To)[] SpanishHourCells =
        [(6, 0, 3), (0, 8, 10), (1, 0, 2), (1, 4, 7), (2, 0, 5), (2, 6, 10), (3, 0, 3), (3, 5, 9), (4, 0, 3), (4, 4, 8), (5, 2, 5), (5, 7, 10)];
    private static readonly (int Row, int From, int To)[] EnglishHourCells =
        [(8, 5, 10), (5, 0, 2), (6, 8, 10), (5, 6, 10), (6, 0, 3), (6, 4, 7), (5, 3, 5), (8, 0, 4), (7, 0, 4), (4, 7, 10), (9, 0, 2), (7, 5, 10)];

    private static (int Hour, int Minutes, bool Before) Parts(DateTime time)
    {
        int minutes = time.Minute / 5 * 5;
        bool before = minutes > 30;
        return ((time.Hour + (before ? 1 : 0)) % 12, before ? 60 - minutes : minutes, before);
    }

    /// <summary>Two lines: "Son las diez" and "y cuarto", or "Quarter past" and "ten".</summary>
    public static (string First, string Second) Sentence(DateTime time, bool spanish)
    {
        var (hour, minutes, before) = Parts(time);
        if (spanish)
        {
            string start = hour == 1 ? "Es la una" : "Son las " + SpanishHours[hour];
            string rest = minutes switch
            {
                0 => "en punto", 15 => "cuarto", 30 => "media", 5 => "cinco", 10 => "diez", 20 => "veinte", _ => "veinticinco"
            };
            return (start, minutes == 0 ? rest : (before ? "menos " : "y ") + rest);
        }
        if (minutes == 0)
            return ("It's " + EnglishHours[hour], "o'clock");
        string amount = minutes switch { 15 => "Quarter", 30 => "Half", 5 => "Five", 10 => "Ten", 20 => "Twenty", _ => "Twenty-five" };
        return (amount + (before ? " to" : " past"), EnglishHours[hour]);
    }

    /// <summary>The lit letters of the grid, by row and column.</summary>
    public static HashSet<(int Row, int Column)> Lit(DateTime time, bool spanish)
    {
        var (hour, minutes, before) = Parts(time);
        var lit = new HashSet<(int, int)>();
        void Word(int row, int from, int to)
        {
            for (int column = from; column <= to; column++)
                lit.Add((row, column));
        }
        if (spanish)
        {
            if (hour == 1) { Word(0, 0, 1); Word(0, 5, 6); }
            else { Word(0, 1, 3); Word(0, 5, 7); }
            var cell = SpanishHourCells[hour];
            Word(cell.Row, cell.From, cell.To);
            if (minutes > 0)
            {
                if (before) Word(6, 6, 10); else Word(6, 5, 5);
                switch (minutes)
                {
                    case 5: Word(8, 6, 10); break;
                    case 10: Word(7, 7, 10); break;
                    case 15: Word(9, 5, 10); break;
                    case 20: Word(7, 1, 6); break;
                    case 25: Word(8, 0, 10); break;
                    default: Word(9, 0, 4); break;
                }
            }
            return lit;
        }
        Word(0, 0, 1);
        Word(0, 3, 4);
        var english = EnglishHourCells[hour];
        Word(english.Row, english.From, english.To);
        if (minutes == 0)
        {
            Word(9, 5, 10);
            return lit;
        }
        switch (minutes)
        {
            case 5: Word(2, 6, 9); break;
            case 10: Word(3, 5, 7); break;
            case 15: Word(1, 0, 0); Word(1, 2, 8); break;
            case 20: Word(2, 0, 5); break;
            case 25: Word(2, 0, 9); break;
            default: Word(3, 0, 3); break;
        }
        if (before) Word(3, 9, 10); else Word(4, 0, 3);
        return lit;
    }
}
