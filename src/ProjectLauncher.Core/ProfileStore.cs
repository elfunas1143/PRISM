using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public sealed class ProfileStore
{
    private readonly LauncherDatabase _database;

    public ProfileStore(string path) : this(new LauncherDatabase(path)) { }

    internal ProfileStore(LauncherDatabase database) => _database = database;

    public LauncherProfile? GetActiveProfile()
    {
        using var connection = _database.Open();
        return GetActiveProfile(connection, null);
    }

    internal static LauncherProfile? GetActiveProfile(SqliteConnection connection, SqliteTransaction? transaction)
    {
        using var command = Command(connection, """
            SELECT p.id, p.name, p.language, coalesce(p.interface_every, p.interface_all, p.interface_set, p.interfaces), coalesce(p.interface_lead, p.interface_first, p.interface_startup, p.startup), p.text_percent, p.high_contrast, p.reduce_motion, p.fps,
                p.resource_kinds, p.resource_download_mode, p.intros
            FROM profiles p JOIN app_state s ON s.active_profile = p.id
            WHERE s.id = 1;
            """, transaction);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadProfile(reader) : null;
    }

    public IReadOnlyList<LauncherProfile> ListProfiles()
    {
        using var connection = _database.Open();
        return ListProfiles(connection, null);
    }

    private static List<LauncherProfile> ListProfiles(SqliteConnection connection, SqliteTransaction? transaction)
    {
        using var command = Command(connection, """
            SELECT id, name, language, coalesce(interface_every, interface_all, interface_set, interfaces), coalesce(interface_lead, interface_first, interface_startup, startup), text_percent, high_contrast, reduce_motion, fps,
                resource_kinds, resource_download_mode, intros
            FROM profiles ORDER BY id;
            """, transaction);
        using var reader = command.ExecuteReader();
        var profiles = new List<LauncherProfile>();
        while (reader.Read())
            profiles.Add(ReadProfile(reader));
        return profiles;
    }

    public long CreateAndActivate(string name, ProfileSettings settings, MetadataMode? metadataMode = null,
        MetadataPreferences? metadataPreferences = null)
    {
        name = name.Trim();
        if (name.Length is < 1 or > 64)
            throw new ArgumentOutOfRangeException(nameof(name));
        settings.Validate();

        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        using var insert = Command(connection, """
            INSERT INTO profiles(name, language, interfaces, startup, interface_set, interface_startup, interface_all, interface_first, interface_every, interface_lead, text_percent, high_contrast, reduce_motion, fps,
                resource_kinds, resource_download_mode, intros)
            VALUES($name, $language, $interfaces, $startup, $interfaceSet, $interfaceStartup, $interfaceAll, $interfaceFirst, $interfaceEvery, $interfaceLead, $textPercent, $contrast, $motion, $fps, $kinds, $mode, $intros)
            RETURNING id;
            """, transaction);
        insert.Parameters.AddWithValue("$name", name);
        BindSettings(insert, settings);
        long id = (long)insert.ExecuteScalar()!;
        SetActive(connection, id, transaction);
        if (metadataPreferences is not null)
            MetadataStore.SavePreferences(connection, transaction, metadataPreferences);
        else if (metadataMode is { } mode)
            MetadataStore.SaveMode(connection, transaction, mode);
        transaction.Commit();
        return id;
    }

    public void Activate(long id)
    {
        using var connection = _database.Open();
        SetActive(connection, id, null);
    }

    /// <summary>R15: largest picture accepted as a profile's own avatar.</summary>
    public const int MaxAvatarBytes = 512 * 1024;

    /// <summary>R15: a profile's avatar. Both empty means the default (its initial on a colour).</summary>
    public ProfileAvatar GetAvatar(long profileId)
    {
        using var connection = _database.Open();
        using var command = Command(connection, "SELECT avatar_preset, avatar_image FROM profiles WHERE id=$id;", null);
        command.Parameters.AddWithValue("$id", profileId);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            throw new KeyNotFoundException("Unknown profile.");
        return new ProfileAvatar(reader.IsDBNull(0) ? null : reader.GetString(0), reader.IsDBNull(1) ? null : (byte[])reader.GetValue(1));
    }

    /// <summary>R15: sets a default avatar by key, the user's own PNG picture, or neither (the initial).</summary>
    public void SetAvatar(long profileId, ProfileAvatar avatar)
    {
        if (avatar.Preset is not null && avatar.Image is not null)
            throw new ArgumentException("An avatar is either a default one or a picture.", nameof(avatar));
        if (avatar.Preset is { } key && !ProfileAvatar.IsPresetKey(key))
            throw new ArgumentException("Invalid avatar key.", nameof(avatar));
        if (avatar.Image is { } image && !ProfileAvatar.IsPng(image))
            throw new ArgumentException("The avatar picture must be a PNG of at most 512 KiB.", nameof(avatar));
        using var connection = _database.Open();
        using var command = Command(connection, "UPDATE profiles SET avatar_preset=$preset, avatar_image=$image WHERE id=$id;", null);
        command.Parameters.AddWithValue("$id", profileId);
        command.Parameters.AddWithValue("$preset", (object?)avatar.Preset ?? DBNull.Value);
        command.Parameters.Add("$image", SqliteType.Blob).Value = (object?)avatar.Image ?? DBNull.Value;
        if (command.ExecuteNonQuery() != 1)
            throw new KeyNotFoundException("Unknown profile.");
    }

    public bool HasCompletedTutorial(long profileId, LauncherInterface launcherInterface)
    {
        using var connection = _database.Open();
        using var command = TutorialCommand(connection, profileId, launcherInterface, """
            SELECT 1 FROM interface_tutorials WHERE profile_id=$profile AND interface=$interface;
            """, "SELECT 1 FROM profiles WHERE id=$profile AND {0}=1;");
        return command.ExecuteScalar() is not null;
    }

    public void CompleteTutorial(long profileId, LauncherInterface launcherInterface)
    {
        using var connection = _database.Open();
        using var command = TutorialCommand(connection, profileId, launcherInterface, """
            INSERT INTO interface_tutorials(profile_id, interface) VALUES($profile, $interface) ON CONFLICT DO NOTHING;
            """, "UPDATE profiles SET {0}=1 WHERE id=$profile;");
        command.ExecuteNonQuery();
    }

    private static SqliteCommand TutorialCommand(SqliteConnection connection, long profileId, LauncherInterface launcherInterface, string sql, string own)
    {
        if (!launcherInterface.IsConsole() && launcherInterface is not (LauncherInterface.Grid or LauncherInterface.Shelf or LauncherInterface.Xmb or LauncherInterface.Panel or LauncherInterface.Wii or LauncherInterface.Spiral))
            throw new ArgumentOutOfRangeException(nameof(launcherInterface));
        // The table of tutorials only accepts the first three interfaces; the newer ones have a column each.
        string? column = launcherInterface switch { LauncherInterface.Panel => "panel_tutorial", LauncherInterface.Wii => "wii_tutorial", LauncherInterface.Spiral => "spiral_tutorial", _ => null };
        if (launcherInterface.IsConsole())
            sql = sql.Replace("interface_tutorials", "console_tutorials", StringComparison.Ordinal);
        var command = new SqliteCommand(column is null ? sql : string.Format(System.Globalization.CultureInfo.InvariantCulture, own, column), connection);
        command.Parameters.AddWithValue("$profile", profileId);
        if (column is null)
            command.Parameters.AddWithValue("$interface", (int)launcherInterface);
        return command;
    }

    public void UpdateSettings(long id, ProfileSettings settings, bool cleanDisabledResources = false,
        MetadataMode? metadataMode = null, MetadataPreferences? metadataPreferences = null)
    {
        settings.Validate();
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var before = cleanDisabledResources ? ListProfiles(connection, transaction) : null;
        using var command = Command(connection, """
            UPDATE profiles SET language=$language, interfaces=$interfaces, startup=$startup,
                interface_set=$interfaceSet, interface_startup=$interfaceStartup, interface_all=$interfaceAll, interface_first=$interfaceFirst, interface_every=$interfaceEvery, interface_lead=$interfaceLead, text_percent=$textPercent,
                high_contrast=$contrast, reduce_motion=$motion, fps=$fps,
                resource_kinds=$kinds, resource_download_mode=$mode, intros=$intros WHERE id=$id;
            """, transaction);
        command.Parameters.AddWithValue("$id", id);
        BindSettings(command, settings);
        if (command.ExecuteNonQuery() != 1)
            throw new KeyNotFoundException();
        if (before is not null)
        {
            var previous = before.Single(profile => profile.Id == id).Settings;
            foreach (var kind in Enum.GetValues<ResourceKind>())
            {
                if (!previous.Resources.Allows(previous.Interfaces, kind)
                    || settings.Resources.Allows(settings.Interfaces, kind)
                    || before.Any(profile => profile.Id != id && profile.Settings.Resources.Allows(profile.Settings.Interfaces, kind)))
                    continue;
                using var remove = Command(connection, "DELETE FROM game_media WHERE kind=$kind;", transaction);
                remove.Parameters.AddWithValue("$kind", (int)kind);
                remove.ExecuteNonQuery();
            }
        }
        if (metadataPreferences is not null)
            MetadataStore.SavePreferences(connection, transaction, metadataPreferences);
        else if (metadataMode is { } mode)
            MetadataStore.SaveMode(connection, transaction, mode);
        transaction.Commit();
        if (cleanDisabledResources)
            _database.Resources.PruneAfterWrite();
    }

    private static void SetActive(SqliteConnection connection, long id, SqliteTransaction? transaction)
    {
        using var command = Command(connection, """
            INSERT INTO app_state(id, active_profile)
            SELECT 1, id FROM profiles WHERE id = $profile
            ON CONFLICT(id) DO UPDATE SET active_profile = excluded.active_profile;
            """, transaction);
        command.Parameters.AddWithValue("$profile", id);
        if (command.ExecuteNonQuery() != 1)
            throw new KeyNotFoundException();
    }

    private static SqliteCommand Command(SqliteConnection connection, string sql, SqliteTransaction? transaction = null) =>
        new(sql, connection, transaction);

    private static void BindSettings(SqliteCommand command, ProfileSettings settings)
    {
        command.Parameters.AddWithValue("$language", (int)settings.Language);
        // The first columns only accept the first three interfaces, and rebuilding the table would drop everything that
        // hangs from a profile: they keep a valid value and the newer pair is the one that counts.
        const LauncherInterface first = LauncherInterface.Grid | LauncherInterface.Shelf | LauncherInterface.Xmb;
        var known = settings.Interfaces & first;
        if (known == 0)
            known = LauncherInterface.Grid;
        var startup = known.HasFlag(settings.StartupInterface) ? settings.StartupInterface
            : new[] { LauncherInterface.Grid, LauncherInterface.Shelf, LauncherInterface.Xmb }.First(type => known.HasFlag(type));
        command.Parameters.AddWithValue("$interfaces", (int)known);
        command.Parameters.AddWithValue("$startup", (int)startup);
        // The second pair of columns knows four; the third, all of them.
        var four = settings.Interfaces & (first | LauncherInterface.Panel);
        if (four == 0)
            four = LauncherInterface.Grid;
        command.Parameters.AddWithValue("$interfaceSet", (int)four);
        command.Parameters.AddWithValue("$interfaceStartup", (int)(four.HasFlag(settings.StartupInterface) ? settings.StartupInterface
            : new[] { LauncherInterface.Grid, LauncherInterface.Shelf, LauncherInterface.Xmb, LauncherInterface.Panel }.First(type => four.HasFlag(type))));
        // The third, up to Espiral; the fourth, all of them.
        const LauncherInterface six = (LauncherInterface)63;
        var some = settings.Interfaces & six;
        command.Parameters.AddWithValue("$interfaceAll", some == 0 ? DBNull.Value : (int)some);
        command.Parameters.AddWithValue("$interfaceFirst", some.HasFlag(settings.StartupInterface) ? (int)settings.StartupInterface : DBNull.Value);
        command.Parameters.AddWithValue("$interfaceEvery", (int)settings.Interfaces);
        command.Parameters.AddWithValue("$interfaceLead", (int)settings.StartupInterface);
        command.Parameters.AddWithValue("$textPercent", settings.Display.TextPercent);
        command.Parameters.AddWithValue("$contrast", settings.Display.HighContrast);
        command.Parameters.AddWithValue("$motion", settings.Display.ReduceMotion);
        command.Parameters.AddWithValue("$fps", settings.Display.Fps);
        command.Parameters.AddWithValue("$kinds", settings.Resources.Kinds);
        command.Parameters.AddWithValue("$mode", (int)settings.Resources.Mode);
        command.Parameters.AddWithValue("$intros", settings.Intros);
    }

    private static LauncherProfile ReadProfile(SqliteDataReader reader) => new(
        reader.GetInt64(0),
        reader.GetString(1),
        new ProfileSettings((LauncherLanguage)reader.GetInt32(2), (LauncherInterface)reader.GetInt32(3),
            (LauncherInterface)reader.GetInt32(4))
        {
            Display = new DisplayPreferences(reader.GetInt32(5), reader.GetBoolean(6), reader.GetBoolean(7), reader.GetInt32(8)),
            Resources = new ResourcePreferences(reader.GetInt32(9), (ResourceDownloadMode)reader.GetInt32(10)),
            Intros = reader.GetBoolean(11)
        });
}
