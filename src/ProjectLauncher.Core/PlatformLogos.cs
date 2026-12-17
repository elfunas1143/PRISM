using System.Net;
using System.Text.Json;

namespace ProjectLauncher.Core;

/// <summary>An original platform logo on Wikimedia Commons, with the names of the platforms it stands for.</summary>
public sealed record PlatformLogo(string File, string License, string[] Aliases)
{
    public Uri Page => new("https://commons.wikimedia.org/wiki/" + Uri.EscapeDataString(File.Replace(' ', '_')).Replace("%3A", ":"));
}

/// <summary>
/// The original platform logos the XMB uses as category icons (R6-03). The user authorised them for their personal
/// installation (P-PLAN-03): they are downloaded on request from Wikimedia Commons into the user's data. Since 2026-12-17
/// the same files also ship inside the program for the Shelf's plaques (PlatformLogos/, scripts/PlatformLogoAssets.ps1). Commons marks most of them as public domain (too simple for copyright), but they remain
/// trademarks of their owners; see docs/LICENSING.md before any public distribution.
/// </summary>
public static class PlatformLogos
{
    private const string Pd = "Public domain (PD-textlogo); trademark of its owner";

    public static IReadOnlyList<PlatformLogo> All { get; } =
    [
        new("File:PlayStation logo.svg", Pd, ["playstation", "ps1", "psx", "psone", "playstation1", "sonyplaystation"]),
        new("File:PlayStation 2 logo.svg", Pd, ["playstation2", "ps2", "sonyplaystation2"]),
        new("File:PlayStation 3 logo (2009).svg", Pd, ["playstation3", "ps3", "sonyplaystation3"]),
        new("File:PlayStation 4 logo and wordmark.svg", Pd, ["playstation4", "ps4", "sonyplaystation4"]),
        new("File:PlayStation 5 logo and wordmark.svg", Pd, ["playstation5", "ps5", "sonyplaystation5"]),
        new("File:PSP Logo.svg", Pd, ["playstationportable", "psp", "sonypsp"]),
        new("File:PlayStation Vita logo.svg", Pd, ["playstationvita", "psvita", "vita", "sonyplaystationvita"]),
        new("File:NES logo.svg", Pd, ["nes", "nintendoentertainmentsystem", "famicom"]),
        new("File:SNES logo.svg", Pd, ["snes", "supernintendo", "supernintendoentertainmentsystem", "superfamicom", "sfc"]),
        new("File:Nintendo 64 wordmark.svg", Pd, ["nintendo64", "n64"]),
        new("File:Nintendo GameCube Official Logo.svg", Pd, ["gamecube", "nintendogamecube", "ngc", "gc"]),
        new("File:Wii.svg", Pd, ["wii", "nintendowii"]),
        new("File:WiiU.svg", Pd, ["wiiu", "nintendowiiu"]),
        new("File:Nintendo Switch Logo.svg", Pd, ["nintendoswitch", "switch"]),
        new("File:Nintendo Switch 2 logo.svg", Pd, ["nintendoswitch2", "switch2"]),
        new("File:Nintendo Game Boy Logo.svg", Pd, ["gameboy", "gb", "nintendogameboy"]),
        new("File:Game Boy Color logo.svg", Pd, ["gameboycolor", "gbc", "nintendogameboycolor"]),
        new("File:Game Boy Advance logo.svg", Pd, ["gameboyadvance", "gba", "nintendogameboyadvance"]),
        new("File:Nintendo DS Logo.svg", Pd, ["nintendods", "ds", "nds"]),
        new("File:Nintendo 3DS logo.svg", Pd, ["nintendo3ds", "3ds", "new3ds", "newnintendo3ds"]),
        new("File:Master System Logo.svg", Pd, ["mastersystem", "segamastersystem", "sms"]),
        new("File:Sega genesis logo.svg", Pd, ["genesis", "segagenesis"]),
        new("File:MegaDriveJPLogo.svg", Pd, ["megadrive", "segamegadrive", "md"]),
        new("File:Sega Saturn USA logo.svg", Pd, ["saturn", "segasaturn"]),
        new("File:Dreamcast logo.svg", Pd, ["dreamcast", "segadreamcast", "dc"]),
        new("File:Game gear us-jp logo.svg", Pd, ["gamegear", "segagamegear", "gg"]),
        new("File:Xbox Logo 2001.svg", Pd, ["xbox", "microsoftxbox"]),
        new("File:Xbox 360 wordmark.svg", Pd, ["xbox360", "microsoftxbox360"]),
        new("File:Xbox One logo wordmark.svg", Pd, ["xboxone", "microsoftxboxone"]),
        new("File:Xbox Series X Logo.svg", "CC BY-SA 4.0; trademark of its owner",
            ["xboxseriesx", "xboxseriess", "xboxseriesxs", "xboxseries"]),
        new("File:Atari 2600 logo.svg", Pd, ["atari2600", "2600", "atarivcs", "vcs"]),
        new("File:Neo Geo logo.svg", Pd, ["neogeo", "snkneogeo", "neogeoaes", "neogeomvs"]),
        new("File:Windows logo - 2021.svg", Pd, ["windows", "pc", "microsoftwindows", "windowspc"]),
        new("File:Steam icon logo.svg", Pd, ["steam"]),
        new("File:Epic Games logo.svg", Pd, ["epic", "epicgames", "epicgamesstore"])
    ];

    /// <summary>The logo of a platform name, compared without case, accents, spaces or punctuation.</summary>
    public static PlatformLogo? For(string platform)
    {
        string key = PhysicalFormats.Fold(platform);
        return key.Length == 0 ? null : All.FirstOrDefault(logo => logo.Aliases.Contains(key));
    }

    /// <summary>
    /// Downloads the logo as a PNG rendered by Commons (its SVG drawn at <paramref name="width"/> pixels) into
    /// <paramref name="folder"/>, and returns the file. Only images from Wikimedia's image servers are accepted.
    /// </summary>
    public static async Task<string> DownloadAsync(HttpClient client, PlatformLogo logo, string folder, int width = 640,
        CancellationToken cancellation = default)
    {
        string url = "https://commons.wikimedia.org/w/api.php?action=query&format=json&formatversion=2&prop=imageinfo&iiprop=url%7Cmime"
            + $"&iiurlwidth={Math.Clamp(width, 64, 2048)}&titles={Uri.EscapeDataString(logo.File)}";
        Uri image;
        using (var request = new HttpRequestMessage(HttpMethod.Get, url))
        {
            request.Headers.UserAgent.ParseAdd(CommonsArtwork.UserAgent);
            using var response = await client.SendAsync(request, cancellation).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
                throw new MetadataThrottledException(response.Headers.RetryAfter?.Delta ?? TimeSpan.FromMinutes(1));
            response.EnsureSuccessStatusCode();
            await response.Content.LoadIntoBufferAsync(512 * 1024, cancellation).ConfigureAwait(false);
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false));
            if (!document.RootElement.TryGetProperty("query", out var query) || !query.TryGetProperty("pages", out var pages)
                || pages.GetArrayLength() == 0 || !pages[0].TryGetProperty("imageinfo", out var info) || info.GetArrayLength() == 0)
                throw new InvalidDataException("Commons does not have the logo.");
            var first = info[0];
            string? address = first.TryGetProperty("thumburl", out var thumb) ? thumb.GetString()
                : first.TryGetProperty("url", out var original) ? original.GetString() : null;
            if (!Uri.TryCreate(address, UriKind.Absolute, out image!) || image.Scheme != Uri.UriSchemeHttps || image.Host is not ("upload.wikimedia.org" or "thumb.wikimedia.org"))
                throw new InvalidDataException("Unexpected logo address.");
        }
        byte[] bytes;
        using (var request = new HttpRequestMessage(HttpMethod.Get, image))
        {
            request.Headers.UserAgent.ParseAdd(CommonsArtwork.UserAgent);
            using var response = await client.SendAsync(request, cancellation).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await response.Content.LoadIntoBufferAsync(8 * 1024 * 1024, cancellation).ConfigureAwait(false);
            bytes = await response.Content.ReadAsByteArrayAsync(cancellation).ConfigureAwait(false);
        }
        ReadOnlySpan<byte> png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (bytes.Length < png.Length || !bytes.AsSpan(0, png.Length).SequenceEqual(png))
            throw new InvalidDataException("The logo is not a PNG image.");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, "logo-" + PhysicalFormats.Fold(logo.File) + ".png");
        await File.WriteAllBytesAsync(file, bytes, cancellation).ConfigureAwait(false);
        return file;
    }
}
