using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>The volume categories of R16: interface sounds, ambient music, music, game music and trailers.</summary>
public enum AudioCategory { Interface, Ambient, Music, GameMusic, Trailers }

/// <summary>The interface sound pack: the designed one, a softer and lower one, or the user's own files.</summary>
public enum SoundPack { Standard, Soft, Custom }

/// <summary>
/// Per profile sound settings (R16). The music and trailer volumes stay in <see cref="MusicPreferences"/> and
/// <see cref="VideoPreferences"/>, where they already were; these are the new categories.
/// </summary>
public sealed record SoundPreferences
{
    public static SoundPreferences Default { get; } = new();

    public int InterfaceVolume { get; init; } = 70;
    public bool Ambient { get; init; } = true;
    public int AmbientVolume { get; init; } = 30;
    public int GameMusicVolume { get; init; } = 80;
    public SoundPack Pack { get; init; } = SoundPack.Standard;

    public SoundPreferences Validated() => this with
    {
        InterfaceVolume = Math.Clamp(InterfaceVolume, 0, 100),
        AmbientVolume = Math.Clamp(AmbientVolume, 0, 100),
        GameMusicVolume = Math.Clamp(GameMusicVolume, 0, 100),
        Pack = Enum.IsDefined(Pack) ? Pack : SoundPack.Standard
    };
}

public static class SoundPreferencesStore
{
    public static SoundPreferences GetSoundPreferences(this LauncherDatabase database, long profileId)
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("SELECT settings FROM sound_preferences WHERE profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        if (command.ExecuteScalar() is not string json)
            return SoundPreferences.Default;
        try
        {
            return (JsonSerializer.Deserialize<SoundPreferences>(json) ?? SoundPreferences.Default).Validated();
        }
        catch (Exception error) when (error is JsonException or ArgumentException or NotSupportedException)
        {
            return SoundPreferences.Default;
        }
    }

    public static void SaveSoundPreferences(this LauncherDatabase database, long profileId, SoundPreferences preferences)
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("""
            INSERT INTO sound_preferences(profile_id, settings) VALUES($profile, $settings)
            ON CONFLICT(profile_id) DO UPDATE SET settings=excluded.settings;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$settings", JsonSerializer.Serialize(preferences.Validated()));
        command.ExecuteNonQuery();
    }
}

/// <summary>What is sounding or happening at a moment, for <see cref="AudioPriority"/>.</summary>
public sealed record AudioState(bool GameRunning, bool TrailerPlaying, bool MusicPlaying, bool AmbientEnabled, bool InterfaceInFront);

/// <summary>The decision: whether the ambient music sounds and whether the music has to wait.</summary>
public sealed record AudioPlan(bool Ambient, bool PauseMusic);

/// <summary>
/// One source at a time (R16): a running game silences everything of the launcher; a trailer goes before the music
/// (which pauses and resumes after it) and the music before the ambient music, which only plays over an interface
/// when nothing else sounds. Interface sounds are short and never wait.
/// </summary>
public static class AudioPriority
{
    public static AudioPlan Resolve(AudioState state)
    {
        if (state.GameRunning)
            return new AudioPlan(false, false);
        bool ambient = state.AmbientEnabled && state.InterfaceInFront && !state.TrailerPlaying && !state.MusicPlaying;
        return new AudioPlan(ambient, state.TrailerPlaying && state.MusicPlaying);
    }

    /// <summary>A volume of 0 to 100 as decibels for a player: silence at 0, the same loudness curve everywhere.</summary>
    public static float Decibels(int percent) => percent <= 0 ? -80f : (float)(20 * Math.Log10(Math.Clamp(percent, 0, 100) / 100.0));
}

/// <summary>A notification card: small, at the top right, for <see cref="NotificationQueue.Seconds"/>.</summary>
public sealed record LauncherNotification(string Name, string Icon, string Title, string Text);

/// <summary>
/// The notifications of R16: up to three cards at a time, each for five seconds; a newer one with the same name replaces
/// the older one; none while a game runs (they are dropped, not kept: there is no history).
/// </summary>
public sealed class NotificationQueue
{
    public const double Seconds = 5;
    public const int MaxVisible = 3;
    private readonly List<(LauncherNotification Notification, DateTimeOffset Shown)> _visible = [];

    /// <summary>True while a game runs: every new notification is dropped.</summary>
    public bool Suppressed { get; set; }

    /// <summary>Shows a notification; false when it was dropped.</summary>
    public bool Post(LauncherNotification notification, DateTimeOffset now)
    {
        if (Suppressed)
            return false;
        Expire(now);
        _visible.RemoveAll(entry => entry.Notification.Name == notification.Name);
        _visible.Add((notification, now));
        while (_visible.Count > MaxVisible)
            _visible.RemoveAt(0);
        return true;
    }

    /// <summary>The cards still shown, oldest first.</summary>
    public IReadOnlyList<LauncherNotification> Visible(DateTimeOffset now)
    {
        Expire(now);
        return _visible.Select(entry => entry.Notification).ToList();
    }

    public void Clear() => _visible.Clear();

    private void Expire(DateTimeOffset now) => _visible.RemoveAll(entry => (now - entry.Shown).TotalSeconds >= Seconds);
}
