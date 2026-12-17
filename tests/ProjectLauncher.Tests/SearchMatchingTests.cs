using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

/// <summary>
/// The title comparison shared by LaunchBox, SteamGridDB and the manuals, the song chosen for a game's focus music and
/// where that song is kept (instrucción del usuario, 2026-12-17). The names come from the user's own library.
/// </summary>
public sealed class SearchMatchingTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-search-test-");

    public void Dispose() => _temp.Delete(true);

    [Theory]
    [InlineData("Fatal Frame 3", "Fatal Frame III: The Tormented")]
    [InlineData("SH Shattered Memories", "Silent Hill: Shattered Memories")]
    [InlineData("Spongebob Squarepants The Movie", "The SpongeBob SquarePants Movie")]
    [InlineData("Silent Hill Origins", "Silent Hill: Origins")]
    [InlineData("Marvel’s Spider-Man Remastered", "Marvel's Spider-Man Remastered")]
    [InlineData("METAL GEAR SOLID - Master Collection Version", "METAL GEAR SOLID: MASTER COLLECTION Vol.1 METAL GEAR SOLID")]
    public void TheSameGameWrittenOtherwiseMatches(string title, string name) => Assert.True(GameTitleMatch.Score(title, name) >= 60);

    [Theory]
    [InlineData("Silent Hill 2", "Silent Hill 3")]
    [InlineData("God of War", "God of War II")]
    [InlineData("Silent Hill", "Silent Hill 2")]
    [InlineData("Crash Twinsanity", "Crash Bandicoot")]
    public void AnotherGameOfTheSeriesDoesNotMatch(string title, string name) => Assert.True(GameTitleMatch.Score(title, name) < 60);

    [Fact]
    public void TheCollectionVolumeBeatsAnotherGameOfTheCollection()
    {
        const string title = "METAL GEAR SOLID - Master Collection Version";
        Assert.True(GameTitleMatch.Score(title, "METAL GEAR SOLID: MASTER COLLECTION Vol.1 METAL GEAR SOLID")
            > GameTitleMatch.Score(title, "Metal Gear Solid: Peace Walker - Master Collection Version"));
    }

    [Fact]
    public void AlternativesDropTheAbbreviationAndTheSubtitle()
    {
        Assert.Contains("Shattered Memories", GameTitleMatch.Alternatives("SH Shattered Memories"));
        Assert.Contains("Fatal Frame III", GameTitleMatch.Alternatives("Fatal Frame 3"));
        Assert.Contains("METAL GEAR SOLID", GameTitleMatch.Alternatives("METAL GEAR SOLID - Master Collection Version"));
    }

    [Fact]
    public void ManualTitlesLoseWhatTheCollectionsAdd()
    {
        Assert.Equal("Silent Hill 2", InternetArchiveManualProvider.Clean("XBOX Manual: Silent Hill 2").Trim());
        Assert.Contains("ps2", InternetArchiveManualProvider.PlatformWords("PlayStation 2"));
    }

    [Fact]
    public void TheFocusSongIsTheMainThemeAndNeverTheCredits()
    {
        MusicTrackProposal Song(string title, long ms = 120_000) => new("youtube:AAAAAAAAAAA", title, "", 1, 1, ms);
        Assert.Equal(2, GameThemeStore.Pick([Song("Opening Jingle", 8_000), Song("God of War End Title"), Song("Main Theme")]));
        Assert.Equal(1, GameThemeStore.Pick([Song("God of War End Title"), Song("The Vengeful Spartan")]));
        Assert.Equal(1, GameThemeStore.Pick([Song("Intro", 5_000), Song("Battle")]));
        Assert.Equal(-1, GameThemeStore.Pick([]));
    }

    [Fact]
    public void ASequelSoundtrackRanksBelowTheGamesOwn()
    {
        var own = new SoundtrackCandidate("a", "OCTOPATH TRAVELER Original Soundtrack", "", SoundtrackSource.YouTubeMusicAlbum, null);
        var sequel = own with { Url = "b", Title = "OCTOPATH TRAVELER II Original Soundtrack" };
        Assert.True(SoundtrackSearch.Score(own, "OCTOPATH TRAVELER") > SoundtrackSearch.Score(sequel, "OCTOPATH TRAVELER"));
    }

    [Fact]
    public void AGameKeepsOneYouTubeSongUntilItIsRemoved()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        using (var connection = database.Open())
        using (var insert = new Microsoft.Data.Sqlite.SqliteCommand("""
            INSERT INTO games(id, source, location, location_key, title, title_key, platform, platform_key, edition, edition_key)
                VALUES(5, 2, 'C:/gow.iso', 'c:/gow.iso', 'God of War', 'god of war', 'PlayStation 2', 'playstation2', '', '');
            """, connection))
            insert.ExecuteNonQuery();
        Assert.Null(database.Themes.Get(5));
        database.Themes.Set(5, "LqEvah2aDus", "The Vengeful Spartan", "https://music.youtube.com/playlist?list=OLAK5uy_x", "God of War OST");
        database.Themes.Set(5, "qpBktP4DIyw", "God of War End Title", "https://music.youtube.com/playlist?list=OLAK5uy_x", "God of War OST");
        Assert.Equal("qpBktP4DIyw", database.Themes.Get(5)!.VideoId);
        Assert.Throws<ArgumentException>(() => database.Themes.Set(5, "not a video", "x", "", ""));
        database.Themes.Clear(5);
        Assert.Null(database.Themes.Get(5));
        // Removing the game removes its song.
        database.Themes.Set(5, "LqEvah2aDus", "The Vengeful Spartan", "", "");
        using (var connection = database.Open())
        using (var remove = new Microsoft.Data.Sqlite.SqliteCommand("PRAGMA foreign_keys = ON; DELETE FROM games WHERE id=5;", connection))
            remove.ExecuteNonQuery();
        Assert.Null(database.Themes.Get(5));
    }
}
