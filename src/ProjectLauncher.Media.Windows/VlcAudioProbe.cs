using LibVLCSharp.Shared;
using ProjectLauncher.Core;

namespace ProjectLauncher.Vlc;

/// <summary>Reads the tags and the embedded cover of local audio files with LibVLC, without network access.</summary>
public sealed class VlcAudioProbe : IAudioProbe
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public AudioTags? Read(string path)
    {
        try
        {
            using var media = new LibVLCSharp.Shared.Media(VlcEngine.Instance, path, FromType.FromPath);
            var status = media.Parse(MediaParseOptions.ParseLocal | MediaParseOptions.FetchLocal, (int)Timeout.TotalMilliseconds)
                .WaitAsync(Timeout + TimeSpan.FromSeconds(2)).GetAwaiter().GetResult();
            if (status != MediaParsedStatus.Done)
                return null;
            string? Meta(MetadataType type) => media.Meta(type) is { Length: > 0 } value ? value : null;
            int Number(MetadataType type)
            {
                string? text = Meta(type);
                if (text is null)
                    return 0;
                // "3/12" means the third of twelve.
                int slash = text.IndexOf('/');
                return int.TryParse(slash > 0 ? text[..slash] : text, out int value) ? value : 0;
            }
            byte[]? artwork = null;
            string? extension = null;
            if (Meta(MetadataType.ArtworkURL) is { } url && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.IsFile && File.Exists(uri.LocalPath))
            {
                var info = new FileInfo(uri.LocalPath);
                if (info.Length is > 0 and <= GridMedia.SizeLimit)
                {
                    artwork = File.ReadAllBytes(uri.LocalPath);
                    extension = Sniff(artwork);
                    if (extension is null)
                        artwork = null;
                }
            }
            // Without a title tag LibVLC reports the file name; the library derives a cleaner one from it instead.
            string? title = Meta(MetadataType.Title);
            if (title is not null && (title == Path.GetFileName(path) || title == Path.GetFileNameWithoutExtension(path)))
                title = null;
            return new AudioTags(title, Meta(MetadataType.Artist), Meta(MetadataType.AlbumArtist), Meta(MetadataType.Album),
                Meta(MetadataType.Genre), Meta(MetadataType.Date), Number(MetadataType.TrackNumber), Number(MetadataType.DiscNumber),
                Math.Max(0, media.Duration), artwork, extension);
        }
        catch (Exception error) when (error is TimeoutException or VLCException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string? Sniff(byte[] bytes) => bytes switch
    {
        [0x89, 0x50, 0x4E, 0x47, ..] => ".png",
        [0xFF, 0xD8, 0xFF, ..] => ".jpg",
        [0x42, 0x4D, ..] => ".bmp",
        [0x47, 0x49, 0x46, ..] => ".gif",
        [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..] => ".webp",
        _ => null
    };
}
