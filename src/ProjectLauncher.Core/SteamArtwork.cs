using System.Globalization;

namespace ProjectLauncher.Core;

public sealed record SteamArtworkCandidate(ResourceKind Kind, string Path);

public static class SteamArtwork
{
    private static readonly (ResourceKind Kind, string[] Names)[] Assets =
    [
        (ResourceKind.Icon, ["icon.png", "icon.jpg"]),
        (ResourceKind.Logo, ["logo_2x.png", "logo.png"]),
        (ResourceKind.Card, ["header.jpg", "library_header.jpg"]),
        (ResourceKind.Background, ["library_hero_2x.jpg", "library_hero.jpg"]),
        (ResourceKind.FrontCover, ["library_600x900_2x.jpg", "library_600x900.jpg"])
    ];

    public static IReadOnlyList<SteamArtworkCandidate> Find(string clientFolder, uint appId)
    {
        if (appId == 0 || !SteamScanner.IsLocalPath(clientFolder))
            throw new ArgumentException("Expected a local Steam installation and app ID.");
        string root = Path.GetFullPath(clientFolder);
        string cache = Path.Combine(root, "appcache", "librarycache");
        string id = appId.ToString(CultureInfo.InvariantCulture);
        string game = Path.Combine(cache, id);
        foreach (string directory in new[] { root, Path.GetDirectoryName(cache)!, cache, game })
            if (Directory.Exists(directory) && IsLink(new DirectoryInfo(directory)))
                throw new IOException("Unexpected link in the Steam cache.");
        var folders = Directory.Exists(game)
            ? new DirectoryInfo(game).EnumerateDirectories().Where(folder => !IsLink(folder) && IsAssetHash(folder.Name))
                .OrderByDescending(folder => folder.LastWriteTimeUtc).ThenBy(folder => folder.Name, StringComparer.Ordinal)
                .Take(24).Select(folder => folder.FullName).Prepend(game).ToArray()
            : [];

        return Assets.SelectMany(asset => folders.SelectMany(folder => asset.Names.Select(name => Path.Combine(folder, name)))
            .Concat(asset.Names.Select(name => Path.Combine(cache, $"{id}_{name}")))
            .Where(IsUsable).Take(6).Select(path => new SteamArtworkCandidate(asset.Kind, path))).ToArray();
    }

    private static bool IsUsable(string path)
    {
        var file = new FileInfo(path);
        return file.Exists && !IsLink(file) && file.Length is > 0 and <= ResourceStore.MaxPresentationImageBytes;
    }

    private static bool IsLink(FileSystemInfo item) => item.Attributes.HasFlag(FileAttributes.ReparsePoint);
    private static bool IsAssetHash(string name) => name.Length == 40 && name.All(Uri.IsHexDigit);
}
