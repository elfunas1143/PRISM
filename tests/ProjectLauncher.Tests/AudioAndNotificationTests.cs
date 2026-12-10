using Microsoft.Data.Sqlite;
using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class AudioAndNotificationTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("project-launcher-audio-");

    [Fact]
    public void AGameSilencesTheLauncherATrailerGoesBeforeTheMusicAndTheMusicBeforeTheAmbient()
    {
        // Nothing else sounds: the ambient music of the interface plays.
        Assert.Equal(new AudioPlan(true, false), AudioPriority.Resolve(new AudioState(false, false, false, true, true)));
        // Music playing: no ambient.
        Assert.Equal(new AudioPlan(false, false), AudioPriority.Resolve(new AudioState(false, false, true, true, true)));
        // A trailer over the music: the music waits and there is no ambient.
        Assert.Equal(new AudioPlan(false, true), AudioPriority.Resolve(new AudioState(false, true, true, true, true)));
        Assert.Equal(new AudioPlan(false, false), AudioPriority.Resolve(new AudioState(false, true, false, true, true)));
        // A running game silences everything of the launcher.
        Assert.Equal(new AudioPlan(false, false), AudioPriority.Resolve(new AudioState(true, false, false, true, true)));
        // The ambient music is off when disabled or when no interface is in front (a full screen, the selector).
        Assert.False(AudioPriority.Resolve(new AudioState(false, false, false, false, true)).Ambient);
        Assert.False(AudioPriority.Resolve(new AudioState(false, false, false, true, false)).Ambient);
    }

    [Fact]
    public void VolumesAreDecibelsWithSilenceAtZero()
    {
        Assert.Equal(0f, AudioPriority.Decibels(100), 3);
        Assert.Equal(-6.02f, AudioPriority.Decibels(50), 2);
        Assert.Equal(-80f, AudioPriority.Decibels(0));
        Assert.Equal(0f, AudioPriority.Decibels(140), 3);
    }

    [Fact]
    public void SoundSettingsArePerProfileValidatedAndTravelWithBackups()
    {
        var database = new LauncherDatabase(Path.Combine(_directory.FullName, "data.sqlite"));
        var settings = new ProfileSettings(LauncherLanguage.Spanish, LauncherInterface.All, LauncherInterface.Grid);
        long ana = database.Profiles.CreateAndActivate("Ana", settings);
        long lee = database.Profiles.CreateAndActivate("Lee", settings);
        Assert.Equal(SoundPreferences.Default, database.GetSoundPreferences(ana));
        database.SaveSoundPreferences(ana, new SoundPreferences { InterfaceVolume = 130, Ambient = false, AmbientVolume = -5, GameMusicVolume = 40, Pack = SoundPack.Soft });
        var saved = database.GetSoundPreferences(ana);
        Assert.Equal(new SoundPreferences { InterfaceVolume = 100, Ambient = false, AmbientVolume = 0, GameMusicVolume = 40, Pack = SoundPack.Soft }, saved);
        Assert.Equal(SoundPreferences.Default, database.GetSoundPreferences(lee));

        string backup = Path.Combine(_directory.FullName, "sound.plbackup");
        database.Backups.Export(backup);
        database.Backups.Reset();
        database.Backups.Restore(backup);
        Assert.Equal(saved, database.GetSoundPreferences(ana));
        SqliteConnection.ClearAllPools();
    }

    [Fact]
    public void NotificationsLastFiveSecondsReplaceTheirNamesakeKeepNoHistoryAndAreDroppedDuringAGame()
    {
        var queue = new NotificationQueue();
        var start = DateTimeOffset.UnixEpoch;
        Assert.True(queue.Post(new("Music", "music", "Song 1", ""), start));
        Assert.True(queue.Post(new("Music", "music", "Song 2", ""), start.AddSeconds(1)));
        Assert.Equal(["Song 2"], queue.Visible(start.AddSeconds(1)).Select(item => item.Title));
        queue.Post(new("Download", "download", "A", ""), start.AddSeconds(2));
        queue.Post(new("Controller", "controller", "B", ""), start.AddSeconds(2));
        queue.Post(new("Import", "library", "C", ""), start.AddSeconds(2));
        Assert.Equal(["A", "B", "C"], queue.Visible(start.AddSeconds(2)).Select(item => item.Title));
        Assert.Empty(queue.Visible(start.AddSeconds(7)));

        queue.Suppressed = true;
        Assert.False(queue.Post(new("Download", "download", "During the game", ""), start.AddSeconds(8)));
        queue.Suppressed = false;
        // Nothing posted during the game appears afterwards: there is no history.
        Assert.Empty(queue.Visible(start.AddSeconds(9)));
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
