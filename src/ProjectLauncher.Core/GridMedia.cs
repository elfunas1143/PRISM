using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>
/// Managed copies of the images and GIFs placed in Grid cells, named by their SHA-256 so identical files are stored
/// once. Like other managed resources, backups keep the reference and exclude the bytes.
/// </summary>
public sealed class GridMedia
{
    public const long SizeLimit = 20L * 1024 * 1024;
    public static readonly string[] Extensions = [".png", ".jpg", ".jpeg", ".jpe", ".jfif", ".webp", ".bmp", ".gif", ".svg", ".tga"];
    private readonly LauncherDatabase _database;

    internal GridMedia(LauncherDatabase database) => _database = database;

    public string Folder => Path.Combine(Path.GetDirectoryName(_database.FilePath)!, "grid-media");

    /// <summary>Copies a local image into managed storage and returns its stored name.</summary>
    public string Import(string source)
    {
        source = Path.GetFullPath(source.Trim().Trim('"'));
        string extension = Path.GetExtension(source).ToLowerInvariant();
        if (!Extensions.Contains(extension))
            throw new InvalidDataException("Unsupported image format.");
        var info = new FileInfo(source);
        if (!info.Exists)
            throw new FileNotFoundException("The image was not found.", source);
        if (info.Length is 0 or > SizeLimit)
            throw new InvalidDataException("Unsupported image size.");
        return ImportBytes(File.ReadAllBytes(source), extension);
    }

    /// <summary>Stores image bytes, such as artwork embedded in an audio file, and returns the stored name.</summary>
    public string ImportBytes(byte[] bytes, string extension)
    {
        extension = extension.ToLowerInvariant();
        if (!Extensions.Contains(extension))
            throw new InvalidDataException("Unsupported image format.");
        if (bytes.Length is 0 or > (int)SizeLimit)
            throw new InvalidDataException("Unsupported image size.");
        if (extension == ".gif")
            GifDecoder.Decode(bytes);
        string name = Convert.ToHexStringLower(SHA256.HashData(bytes)) + (extension is ".jpeg" or ".jpe" or ".jfif" ? ".jpg" : extension);
        Directory.CreateDirectory(Folder);
        string target = Path.Combine(Folder, name);
        if (!File.Exists(target))
        {
            string staged = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(staged, bytes);
                File.Move(staged, target, overwrite: false);
            }
            catch (IOException) when (File.Exists(target)) { }
            finally
            {
                File.Delete(staged);
            }
        }
        return name;
    }

    /// <summary>The full path of a stored image, or null when the name is not a managed file.</summary>
    public string? PathOf(string name)
    {
        if (name.Length < 65 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Contains("..", StringComparison.Ordinal)
            || !Extensions.Contains(Path.GetExtension(name)))
            return null;
        string path = Path.Combine(Folder, name);
        return File.Exists(path) ? path : null;
    }

    /// <summary>Deletes stored images that no widget, folder, Grid background or icon, base decoration, shelf texture or XMB background references any more.</summary>
    public int PruneUnused()
    {
        if (!Directory.Exists(Folder))
            return 0;
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var connection = _database.Open())
        {
            using (var command = new SqliteCommand("""
                SELECT media FROM grid_widgets WHERE media IS NOT NULL
                UNION SELECT media FROM shelf_decorations WHERE media IS NOT NULL
                UNION SELECT media FROM shelf_logos
                UNION SELECT cover FROM music_albums WHERE cover IS NOT NULL
                UNION SELECT back FROM music_albums WHERE back IS NOT NULL
                UNION SELECT vinyl FROM music_albums WHERE vinyl IS NOT NULL
                UNION SELECT cd FROM music_albums WHERE cd IS NOT NULL
                UNION SELECT image FROM grid_folders WHERE image IS NOT NULL
                UNION SELECT image FROM music_playlists WHERE image IS NOT NULL;
                """, connection))
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                    used.Add(reader.GetString(0));
            }
            // Shelf textures and the XMB background live in the preferences; an unreadable entry keeps every file rather
            // than risk losing one.
            using (var settings = new SqliteCommand("SELECT settings FROM shelf_preferences;", connection))
            using (var rows = settings.ExecuteReader())
            {
                while (rows.Read())
                {
                    try
                    {
                        if (System.Text.Json.JsonSerializer.Deserialize<ShelfPreferences>(rows.GetString(0)) is { } preferences)
                            used.UnionWith(preferences.Textures);
                    }
                    catch (System.Text.Json.JsonException)
                    {
                        return 0;
                    }
                }
            }
            using (var settings = new SqliteCommand("SELECT settings FROM music_preferences;", connection))
            using (var rows = settings.ExecuteReader())
            {
                while (rows.Read())
                {
                    try
                    {
                        if (System.Text.Json.JsonSerializer.Deserialize<MusicPreferences>(rows.GetString(0))?.Cabinet?.Texture is { } texture)
                            used.Add(texture);
                    }
                    catch (System.Text.Json.JsonException)
                    {
                        return 0;
                    }
                }
            }
            // The Grid background and logo backgrounds; an unreadable appearance falls back to the defaults and is
            // checked for media names directly so a damaged entry never loses a file.
            using (var settings = new SqliteCommand("SELECT appearance FROM grid_preferences UNION ALL SELECT background FROM grid_game_icons WHERE background IS NOT NULL;",
                connection))
            using (var rows = settings.ExecuteReader())
            {
                while (rows.Read())
                {
                    string text = rows.GetString(0);
                    foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(text, "[0-9a-f]{64}\\.[a-z]{3,4}"))
                        used.Add(match.Value);
                }
            }
            // The television unit of the Shelf keeps its texture in the video preferences.
            using (var settings = new SqliteCommand("SELECT settings FROM video_preferences;", connection))
            using (var rows = settings.ExecuteReader())
            {
                while (rows.Read())
                {
                    try
                    {
                        if (System.Text.Json.JsonSerializer.Deserialize<VideoPreferences>(rows.GetString(0))?.Stand?.Texture is { } texture)
                            used.Add(texture);
                    }
                    catch (System.Text.Json.JsonException)
                    {
                        return 0;
                    }
                }
            }
            using (var settings = new SqliteCommand("SELECT settings FROM xmb_preferences;", connection))
            using (var rows = settings.ExecuteReader())
            {
                while (rows.Read())
                {
                    try
                    {
                        if (System.Text.Json.JsonSerializer.Deserialize<XmbPreferences>(rows.GetString(0))?.BackgroundImage is { } image)
                            used.Add(image);
                    }
                    catch (System.Text.Json.JsonException)
                    {
                        return 0;
                    }
                }
            }
        }
        int removed = 0;
        foreach (string file in Directory.EnumerateFiles(Folder))
        {
            if (used.Contains(Path.GetFileName(file)) || file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                continue;
            try
            {
                File.Delete(file);
                removed++;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return removed;
    }
}
