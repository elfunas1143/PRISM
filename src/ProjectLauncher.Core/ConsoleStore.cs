using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>
/// The look of one of the interfaces made after a console (2026-12-25). The three choices are places in the lists that
/// each interface has for itself (its colours, its backgrounds and one more thing of its own).
/// </summary>
public sealed record ConsolePreferences
{
    public const int Most = 11;
    public int Tone { get; init; }
    public int Scene { get; init; }
    public int Detail { get; init; }
    public bool Motion { get; init; } = true;
    public bool Clock24 { get; init; } = true;
    /// <summary>The music of the console's menu, in those that have it.</summary>
    public bool Ambient { get; init; } = true;
    public bool Sounds { get; init; } = true;
    public bool Boot { get; init; } = true;

    public static ConsolePreferences Default { get; } = new();

    public ConsolePreferences Validated() => Tone is >= 0 and <= Most && Scene is >= 0 and <= Most && Detail is >= 0 and <= Most ? this : throw new ArgumentException("Invalid interface preferences.");
}

public sealed class ConsoleStore
{
    private readonly LauncherDatabase _database;

    internal ConsoleStore(LauncherDatabase database) => _database = database;

    public ConsolePreferences GetPreferences(long profileId, LauncherInterface type)
    {
        using var connection = _database.Open();
        using var command = Command(connection, "SELECT settings FROM console_preferences WHERE profile_id=$profile AND interface=$interface;", profileId, type);
        try
        {
            return command.ExecuteScalar() is string json ? (JsonSerializer.Deserialize<ConsolePreferences>(json) ?? ConsolePreferences.Default).Validated() : ConsolePreferences.Default;
        }
        catch (Exception error) when (error is JsonException or ArgumentException or NotSupportedException)
        {
            return ConsolePreferences.Default;
        }
    }

    public void SavePreferences(long profileId, LauncherInterface type, ConsolePreferences preferences)
    {
        string json = JsonSerializer.Serialize(preferences.Validated());
        using var connection = _database.Open();
        using var command = Command(connection, """
            INSERT INTO console_preferences(profile_id, interface, settings) VALUES($profile, $interface, $settings)
            ON CONFLICT(profile_id, interface) DO UPDATE SET settings=excluded.settings;
            """, profileId, type);
        command.Parameters.AddWithValue("$settings", json);
        command.ExecuteNonQuery();
    }

    private static SqliteCommand Command(SqliteConnection connection, string sql, long profileId, LauncherInterface type)
    {
        if (!type.IsConsole())
            throw new ArgumentOutOfRangeException(nameof(type));
        var command = new SqliteCommand(sql, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$interface", (int)type);
        return command;
    }
}
