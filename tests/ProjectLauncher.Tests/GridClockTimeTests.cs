using System.Globalization;
using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class GridClockTimeTests
{
    private static string Spelled(DateTime time, bool spanish)
    {
        var grid = spanish ? GridClockWords.SpanishGrid : GridClockWords.EnglishGrid;
        return string.Join(" ", GridClockWords.Lit(time, spanish).OrderBy(cell => cell.Row).ThenBy(cell => cell.Column)
            .GroupBy(cell => cell.Row).Select(row => new string(row.Select(cell => grid[cell.Row][cell.Column]).ToArray())));
    }

    [Fact]
    public void WordsClockReadsTheTimeInBothLanguages()
    {
        Assert.Equal(("Son las diez", "y cuarto"), GridClockWords.Sentence(new DateTime(2026, 1, 1, 10, 17, 0), true));
        Assert.Equal(("Es la una", "menos veinte"), GridClockWords.Sentence(new DateTime(2026, 1, 1, 0, 40, 0), true));
        Assert.Equal(("It's three", "o'clock"), GridClockWords.Sentence(new DateTime(2026, 1, 1, 15, 2, 0), false));
        Assert.Equal(("Half past", "seven"), GridClockWords.Sentence(new DateTime(2026, 1, 1, 7, 34, 0), false));

        Assert.Equal("SONLAS DIEZ Y CUARTO", Spelled(new DateTime(2026, 1, 1, 10, 15, 0), true).Replace("SON LAS", "SONLAS"));
        Assert.Equal("ESLAUNA", Spelled(new DateTime(2026, 1, 1, 13, 0, 0), true).Replace(" ", ""));
        Assert.Contains("MENOS", Spelled(new DateTime(2026, 1, 1, 4, 50, 0), true));
        Assert.Contains("CINCO", Spelled(new DateTime(2026, 1, 1, 4, 50, 0), true));
        Assert.Equal("ITIS HALF PAST SEVEN", Spelled(new DateTime(2026, 1, 1, 7, 30, 0), false));
        Assert.Equal("ITIS TWELVE OCLOCK", Spelled(new DateTime(2026, 1, 1, 0, 3, 0), false));
    }

    [Fact]
    public void SunTimesFollowTheSeasonsAndThePlace()
    {
        var (riseJune, setJune) = GridClockSun.Times(new DateTime(2026, 6, 21), 40.42, -3.70, 2)!.Value;
        var (riseDecember, setDecember) = GridClockSun.Times(new DateTime(2026, 12, 21), 40.42, -3.70, 1)!.Value;
        Assert.InRange(riseJune.TotalHours, 6.5, 7.2);
        Assert.InRange(setJune.TotalHours, 21.5, 22.1);
        Assert.True(setJune - riseJune > setDecember - riseDecember + TimeSpan.FromHours(5));
        Assert.Null(GridClockSun.Times(new DateTime(2026, 6, 21), 80, 15, 2));
        Assert.Equal((40, 15), GridClockSun.Place(TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(1), "Test", "Test")));
    }

    [Fact]
    public void MoonPhaseCyclesFromNewToFull()
    {
        Assert.Equal(0, GridClockSun.MoonPhase(new DateTime(2000, 1, 6, 18, 14, 0, DateTimeKind.Utc)));
        Assert.Equal(4, GridClockSun.MoonPhase(new DateTime(2000, 1, 21, 12, 0, 0, DateTimeKind.Utc)));
        Assert.InRange(GridClockSun.MoonAge(new DateTime(2026, 3, 3, 12, 0, 0, DateTimeKind.Utc)), 13, 16);
    }

    [Fact]
    public void OtherZoneDifferenceIsSigned()
    {
        var culture = CultureInfo.GetCultureInfo("es-ES");
        var local = new DateTime(2026, 1, 1, 10, 0, 0);
        Assert.Equal("+8 h", GridClockZones.Difference(local, local.AddHours(8), culture));
        Assert.Equal("−5,5 h", GridClockZones.Difference(local, local.AddHours(-5.5), culture));
        Assert.Equal(10, GridClockZones.Cities.Count);
        Assert.All(GridClockZones.Cities, city => Assert.NotNull(TimeZoneInfo.FindSystemTimeZoneById(city.Zone)));
    }
}
