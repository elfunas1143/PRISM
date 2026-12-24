using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class ManualLanguageTests
{
    [Theory]
    [InlineData("Crash Twinsanity (En,Fr,De)", null, "en,fr,de")]
    [InlineData("Shadow Manual Spanish", null, "es")]
    [InlineData("Handbuch - Spielanleitung", null, "de")]
    [InlineData("Shogun Total War Japan", null, "")]
    [InlineData("Final Quest (Japan)", null, "ja")]
    [InlineData("Final Quest (USA)", null, "en")]
    [InlineData("Final Quest", "eng", "en")]
    [InlineData("Final Quest", null, "")]
    public void TheLanguageComesFromTheTitleThenThePageThenTheCountry(string title, string? declared, string expected) =>
        Assert.Equal(expected, string.Join(",", ManualLanguage.Of(title, declared is null ? null : [declared])));

    [Fact]
    public void OnlyAFilterOfPlatformsAloneRepeatsAPlatform()
    {
        Assert.True(new GameFilter { Platforms = ["Windows"] }.PlatformsOnly);
        Assert.False(new GameFilter { Platforms = ["Windows"], FavoritesOnly = true }.PlatformsOnly);
        Assert.False(GameFilter.All.PlatformsOnly);
    }
}
