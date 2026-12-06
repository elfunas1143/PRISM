using System.Globalization;

namespace ProjectLauncher.Core;

public sealed record SteamArtworkCandidate(ResourceKind Kind, string Path, ArtworkRegion Region = ArtworkRegion.Any);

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

    private static readonly (ArtworkRegion Region, string Suffix)[] Localizations =
        [(ArtworkRegion.LatinAmerica, "latam"), (ArtworkRegion.Spain, "spanish"), (ArtworkRegion.Brazil, "brazilian"),
            (ArtworkRegion.Japan, "japanese"), (ArtworkRegion.SouthKorea, "koreana")];

    public static IReadOnlyList<SteamArtworkCandidate> Find(string clientFolder, uint appId, ArtworkRegion preferred = ArtworkRegion.Any)
    {
        if (appId == 0 || !SteamScanner.IsLocalPath(clientFolder) || !Enum.IsDefined(preferred))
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

        return Assets.SelectMany(asset =>
        {
            var ranked = Localizations.Append((Region: ArtworkRegion.Any, Suffix: ""))
                .OrderBy(entry => entry.Region == preferred ? 0 : entry.Region == ArtworkRegion.Any ? 1 : 2);
            return ranked.SelectMany(entry =>
            {
                string[] names = entry.Suffix.Length == 0 ? asset.Names : asset.Names.SelectMany(name => Localized(name, entry.Suffix)).Distinct().ToArray();
                return folders.SelectMany(folder => names.Select(name => Path.Combine(folder, name)))
                    .Concat(names.Select(name => Path.Combine(cache, $"{id}_{name}")))
                    .Where(IsUsable).Select(path => new SteamArtworkCandidate(asset.Kind, path, entry.Region));
            }).Take(6);
        }).ToArray();
    }

    private static IEnumerable<string> Localized(string name, string suffix)
    {
        string stem = Path.GetFileNameWithoutExtension(name);
        string extension = Path.GetExtension(name);
        if (stem.EndsWith("_2x", StringComparison.Ordinal))
            yield return $"{stem[..^3]}_{suffix}_2x{extension}";
        yield return $"{stem}_{suffix}{extension}";
    }

    private static bool IsUsable(string path)
    {
        var file = new FileInfo(path);
        return file.Exists && !IsLink(file) && file.Length is > 0 and <= ResourceStore.MaxPresentationImageBytes;
    }

    private static bool IsLink(FileSystemInfo item) => item.Attributes.HasFlag(FileAttributes.ReparsePoint);
    private static bool IsAssetHash(string name) => name.Length == 40 && name.All(Uri.IsHexDigit);
}
