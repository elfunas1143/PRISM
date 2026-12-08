using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>How the launcher shares Windows: as a normal window, or as the console that covers the desktop while it runs.</summary>
public enum LauncherMode { Desktop, Console }

/// <summary>What the exit menu can do. Windows decides which of them the computer offers.</summary>
public enum PowerAction { CloseLauncher, Sleep, Hibernate, Restart, ShutDown }

/// <summary>Settings of the launcher on this computer, shared by every profile.</summary>
public sealed record WindowsPreferences(
    LauncherMode Mode = LauncherMode.Desktop,
    bool AutoStart = false,
    int Monitor = -1,
    string AudioDevice = "Default",
    string UpdateFeed = "",
    bool CheckUpdates = true)
{
    public static WindowsPreferences Default { get; } = new();

    public WindowsPreferences Validated() => this with
    {
        Mode = Enum.IsDefined(Mode) ? Mode : LauncherMode.Desktop,
        Monitor = Math.Clamp(Monitor, -1, 15),
        AudioDevice = string.IsNullOrWhiteSpace(AudioDevice) || AudioDevice.Length > 300 ? "Default" : AudioDevice,
        UpdateFeed = UpdateFeed.Length > 1000 ? "" : UpdateFeed.Trim()
    };
}

public static class WindowsPreferenceStore
{
    public static WindowsPreferences GetWindowsPreferences(this LauncherDatabase database)
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("SELECT settings FROM windows_preferences WHERE id=1;", connection);
        if (command.ExecuteScalar() is not string json)
            return WindowsPreferences.Default;
        try
        {
            return (JsonSerializer.Deserialize<WindowsPreferences>(json) ?? WindowsPreferences.Default).Validated();
        }
        catch (Exception error) when (error is JsonException or NotSupportedException or ArgumentException)
        {
            return WindowsPreferences.Default;
        }
    }

    public static void SaveWindowsPreferences(this LauncherDatabase database, WindowsPreferences preferences)
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("""
            INSERT INTO windows_preferences(id, settings) VALUES(1, $settings)
            ON CONFLICT(id) DO UPDATE SET settings=excluded.settings;
            """, connection);
        command.Parameters.AddWithValue("$settings", JsonSerializer.Serialize(preferences.Validated()));
        command.ExecuteNonQuery();
    }
}

/// <summary>A program added by hand to the applications section, apart from the game library.</summary>
public sealed record ExternalApp(long Id, string Name, string Path, string Arguments, DateTimeOffset Added);

public sealed class ExternalAppStore(LauncherDatabase database)
{
    public const int NameLimit = 120, PathLimit = 1000, ArgumentLimit = 2000;

    public long Add(string name, string path, string arguments = "")
    {
        name = name.Trim();
        path = path.Trim().Trim('"');
        arguments = arguments.Trim();
        if (name.Length is 0 or > NameLimit)
            name = System.IO.Path.GetFileNameWithoutExtension(path);
        if (name.Length is 0 or > NameLimit || path.Length is 0 or > PathLimit || arguments.Length > ArgumentLimit
            || !System.IO.Path.IsPathFullyQualified(path))
            throw new ArgumentException("The application needs a name and a full path.");
        using var connection = database.Open();
        using var command = new SqliteCommand("""
            INSERT INTO external_apps(name, path, arguments, added) VALUES($name, $path, $arguments, $added)
            RETURNING id;
            """, connection);
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$path", path);
        command.Parameters.AddWithValue("$arguments", arguments);
        command.Parameters.AddWithValue("$added", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        return (long)command.ExecuteScalar()!;
    }

    public IReadOnlyList<ExternalApp> List()
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("SELECT id, name, path, arguments, added FROM external_apps ORDER BY name COLLATE NOCASE, id;", connection);
        using var rows = command.ExecuteReader();
        var apps = new List<ExternalApp>();
        while (rows.Read())
            apps.Add(new ExternalApp(rows.GetInt64(0), rows.GetString(1), rows.GetString(2), rows.GetString(3),
                DateTimeOffset.FromUnixTimeMilliseconds(rows.GetInt64(4))));
        return apps;
    }

    public ExternalApp? Get(long id) => List().FirstOrDefault(app => app.Id == id);

    public void Update(long id, string name, string arguments)
    {
        name = name.Trim();
        arguments = arguments.Trim();
        if (name.Length is 0 or > NameLimit || arguments.Length > ArgumentLimit)
            throw new ArgumentException("Invalid application.");
        using var connection = database.Open();
        using var command = new SqliteCommand("UPDATE external_apps SET name=$name, arguments=$arguments WHERE id=$id;", connection);
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$arguments", arguments);
        command.ExecuteNonQuery();
    }

    public void Remove(long id)
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("DELETE FROM external_apps WHERE id=$id;", connection);
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }
}

/// <summary>A Windows power plan, as <c>powercfg /list</c> shows it.</summary>
public sealed record PowerPlan(Guid Id, string Name, bool Active);

public static partial class PowerPlans
{
    /// <summary>Reads the plans from <c>powercfg /list</c> in any language: a GUID, the name in brackets and an asterisk on the active one.</summary>
    public static IReadOnlyList<PowerPlan> Parse(string output)
    {
        var plans = new List<PowerPlan>();
        foreach (string line in output.Split('\n'))
        {
            var match = PlanLine().Match(line);
            if (match.Success && Guid.TryParse(match.Groups["id"].Value, out var id) && plans.All(plan => plan.Id != id))
                plans.Add(new PowerPlan(id, match.Groups["name"].Value.Trim(), match.Groups["active"].Success));
        }
        return plans;
    }

    [GeneratedRegex(@"(?<id>[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\s*\((?<name>[^)]*)\)\s*(?<active>\*)?")]
    private static partial Regex PlanLine();
}

/// <summary>A snapshot of the computer for the performance section.</summary>
public sealed record SystemSnapshot(double CpuPercent, long MemoryUsed, long MemoryTotal, int? BatteryPercent, bool? Charging, DateTimeOffset Taken)
{
    public double MemoryPercent => MemoryTotal <= 0 ? 0 : 100.0 * MemoryUsed / MemoryTotal;
}

/// <summary>
/// An application that plays sound now, with its own volume in the Windows mixer. The volume is null when Windows
/// does not let another program change it; the Windows mixer is offered then.
/// </summary>
public sealed record AudioSession(int ProcessId, string Name, float? Volume, bool? Muted)
{
    public bool Controllable => Volume is not null;
}

/// <summary>A sound output the launcher can use.</summary>
public sealed record AudioDevice(string Id, string Name);

public static class LauncherVersion
{
    /// <summary>The version of this build, compared with the one an update offers.</summary>
    public static Version Current { get; } = new(0, 12, 0);

    public static string Text => Current.ToString(3);

    public static bool IsNewer(string offered) =>
        Version.TryParse(offered, out var version) && version > Current;
}

internal static class CultureFree
{
    public static string Format(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
}
