using System.Text.Json;

namespace ProjectLauncher.Core;

public sealed record EpicInstallation(string ProductKey, string Title, string Folder);
public sealed record EpicScan(string ManifestsFolder, IReadOnlyList<EpicInstallation> Games, int OtherApps, int Unreadable)
{
    public bool Complete => Unreadable == 0;
}

public static class EpicScanner
{
    private const long MaxManifestBytes = 2 * 1024 * 1024;

    public static string DefaultFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "Epic", "EpicGamesLauncher", "Data", "Manifests");

    public static EpicScan Scan(string folder)
    {
        if (!IsLocalPath(folder))
            throw new ArgumentException("Provide an absolute local manifests folder.", nameof(folder));
        string directory = Path.GetFullPath(folder);
        if (File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Unexpected link in Epic manifests.");
        var games = new Dictionary<string, EpicInstallation>(StringComparer.OrdinalIgnoreCase);
        var ambiguous = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int other = 0;
        int unreadable = 0;
        foreach (string path in Directory.EnumerateFiles(directory, "*.item"))
        {
            try
            {
                if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                    throw new IOException("Unexpected link in Epic manifests.");
                using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                long length = stream.Length;
                if (length is <= 0 or > MaxManifestBytes)
                    throw new InvalidDataException("Invalid Epic manifest length.");
                var bytes = new byte[(int)length];
                stream.ReadExactly(bytes);
                if (stream.ReadByte() != -1)
                    throw new InvalidDataException("Epic manifest is changing.");
                ReadOnlyMemory<byte> json = bytes;
                if (bytes.AsSpan().StartsWith(new byte[] { 0xef, 0xbb, 0xbf }))
                    json = json[3..];
                using var document = JsonDocument.Parse(json);
                if (ReadGame(document.RootElement) is not { } game)
                {
                    other++;
                    continue;
                }
                if (ambiguous.Contains(game.ProductKey))
                    continue;
                if (!games.TryAdd(game.ProductKey, game) && games[game.ProductKey] != game)
                {
                    ambiguous.Add(game.ProductKey);
                    games.Remove(game.ProductKey);
                    unreadable++;
                }
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException
                or InvalidOperationException or ArgumentException)
            {
                unreadable++;
            }
        }
        return new EpicScan(directory, games.Values.OrderBy(game => game.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(game => game.ProductKey, StringComparer.OrdinalIgnoreCase).ToArray(), other, unreadable);
    }

    private static EpicInstallation? ReadGame(JsonElement entry)
    {
        if (!entry.TryGetProperty("AppCategories", out var categories) || categories.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("Missing Epic category.");
        var categoriesByName = categories.EnumerateArray().Where(category => category.ValueKind == JsonValueKind.String)
            .Select(category => category.GetString()!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!categoriesByName.Contains("games") || categoriesByName.Contains("addons") || categoriesByName.Contains("dlc")
            || entry.TryGetProperty("bIsIncompleteInstall", out var incomplete) && incomplete.ValueKind == JsonValueKind.True)
            return null;

        string app = Text(entry, "AppName");
        string catalog = Text(entry, "CatalogItemId");
        string space = Text(entry, "CatalogNamespace");
        if (app.StartsWith("UE_", StringComparison.OrdinalIgnoreCase)
            || IsDifferent(entry, "MainGameAppName", app)
            || IsDifferent(entry, "MainGameCatalogItemId", catalog)
            || IsDifferent(entry, "MainGameCatalogNamespace", space))
            return null;
        string title = Text(entry, "DisplayName");
        string location = Text(entry, "InstallLocation");
        string executable = Text(entry, "LaunchExecutable");
        if (!IsToken(app) || !IsToken(catalog) || !IsToken(space) || title.Length == 0 || !IsLocalPath(location)
            || executable.Length == 0 || Path.IsPathRooted(executable))
            throw new InvalidDataException("Invalid Epic game manifest.");
        string full = Path.GetFullPath(location);
        string target = Path.GetFullPath(executable, full);
        string relative = Path.GetRelativePath(full, target);
        if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidDataException("Epic launch path is outside its installation.");
        return File.Exists(target) ? new EpicInstallation($"{space}:{catalog}:{app}", LibraryStore.Shorten(title), full) : null;
    }

    private static bool IsDifferent(JsonElement entry, string field, string expected) =>
        Text(entry, field) is { Length: > 0 } value && !value.Equals(expected, StringComparison.OrdinalIgnoreCase);

    private static string Text(JsonElement item, string field) =>
        item.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";

    private static bool IsToken(string token) => token.Length is > 0 and <= 160
        && token.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.');

    private static bool IsLocalPath(string path) => Path.IsPathFullyQualified(path)
        && !path.StartsWith(@"\\", StringComparison.Ordinal) && !path.StartsWith("//", StringComparison.Ordinal);
}
