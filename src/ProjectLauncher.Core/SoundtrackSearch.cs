using System.Globalization;
using System.Text;
using System.Text.Json;

namespace ProjectLauncher.Core;

public enum SoundtrackSource { YouTubeMusicAlbum, YouTubePlaylist }

/// <summary>
/// One soundtrack found for a game. Counts, duration and songs are known when the provider read the list; otherwise
/// they stay null until <see cref="ISoundtrackProvider.ReadAsync"/> loads it.
/// <see cref="Official"/> is set only with evidence: an album YouTube Music generated from a distributor's delivery
/// whose songs (at least four in five) come from artists' "… - Topic" channels or the album artist's own channel. Official does not mean
/// original: arrangements released officially by other artists are official too, and <see cref="Variants"/> marks them.
/// </summary>
public sealed record SoundtrackCandidate(string Url, string Title, string Artist, SoundtrackSource Source, string? Thumbnail,
    int? TrackCount = null, long? DurationMs = null, bool Official = false, MusicAlbumProposal? Album = null, IReadOnlyList<string>? Thumbnails = null)
{
    /// <summary>The cover links to try, largest first.</summary>
    public IReadOnlyList<string> Covers => Thumbnails ?? (Thumbnail is null ? [] : [Thumbnail]);

    public double Score { get; init; }
    /// <summary>Words that mark an alternative version: arrangements, extended or remastered editions, compilations.</summary>
    public IReadOnlyList<string> Variants => SoundtrackQueries.VariantsOf(Title);
}

/// <summary>A place to look for soundtracks; more providers can be added next to YouTube.</summary>
public interface ISoundtrackProvider
{
    string Name { get; }
    Task<IReadOnlyList<SoundtrackCandidate>> SearchAsync(string query, int limit, IProgress<string>? progress, CancellationToken cancellation);
    /// <summary>The full album with its songs, ready for the classification and the import.</summary>
    Task<MusicAlbumProposal> ReadAsync(SoundtrackCandidate candidate, CancellationToken cancellation);
}

/// <summary>Builds the searches for a game from its title, original title, edition and franchise.</summary>
public static class SoundtrackQueries
{
    private static readonly string[] Editions = ["remastered", "remaster", "definitive edition", "complete edition", "game of the year edition",
        "goty edition", "deluxe edition", "hd remaster", "hd", "remake", "director's cut", "enhanced edition", "special edition", "collector's edition"];
    private static readonly string[] VariantWords = ["arrange", "arranged", "arrangement", "orchestral", "orchestra", "piano", "remix", "remixes",
        "cover", "covers", "extended", "1 hour", "10 hours", "remastered", "remaster", "medley", "compilation", "best of", "selections", "tribute", "acoustic",
        "lofi", "lo-fi", "synthesized", "symphonic"];

    public static IReadOnlyList<string> For(GameEntry game, GameDetails details)
    {
        var queries = new List<string>();
        void Add(string? title, string suffix)
        {
            title = Clean(title);
            if (title.Length == 0)
                return;
            string query = $"{title} {suffix}".Trim();
            if (!queries.Contains(query, StringComparer.OrdinalIgnoreCase))
                queries.Add(query);
        }
        string title = game.Title;
        string baseTitle = WithoutEdition(title);
        Add(title, "original soundtrack");
        Add(title, "OST");
        if (!baseTitle.Equals(Clean(title), StringComparison.OrdinalIgnoreCase))
            Add(baseTitle, "original soundtrack");
        if (game.Edition.Trim().Length > 0)
            Add($"{baseTitle} {game.Edition}", "soundtrack");
        if (details.OriginalTitle.Trim().Length > 0 && !details.OriginalTitle.Trim().Equals(title.Trim(), StringComparison.OrdinalIgnoreCase))
            Add(details.OriginalTitle, HasCjk(details.OriginalTitle) ? "サウンドトラック" : "soundtrack");
        int colon = baseTitle.IndexOfAny([':', '–', '—']);
        if (colon > 3)
            Add(baseTitle[..colon], "soundtrack");
        foreach (string franchise in details.Franchise.Split([',', ';', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(1))
            if (!baseTitle.Contains(franchise, StringComparison.OrdinalIgnoreCase))
                Add($"{franchise} {baseTitle}", "soundtrack");
        return queries;
    }

    public static string WithoutEdition(string title)
    {
        string clean = Clean(title);
        foreach (string edition in Editions)
        {
            foreach (string form in new[] { $" ({edition})", $" - {edition}", $": {edition}", $" {edition}" })
                if (clean.EndsWith(form, StringComparison.OrdinalIgnoreCase))
                    return clean[..^form.Length].Trim();
        }
        return clean;
    }

    public static IReadOnlyList<string> VariantsOf(string title)
    {
        string text = " " + Normalize(title) + " ";
        return VariantWords.Where(word => text.Contains(" " + word + " ", StringComparison.Ordinal)).ToArray();
    }

    /// <summary>Lower case without accents or symbols, for comparing titles.</summary>
    public static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (char character in text.Normalize(NormalizationForm.FormD))
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(character);
            if (category == UnicodeCategory.NonSpacingMark)
                continue;
            builder.Append(char.IsLetterOrDigit(character) ? char.ToLowerInvariant(character) : ' ');
        }
        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static string Clean(string? text) => string.Join(' ', (text ?? "").Replace('™', ' ').Replace('®', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static bool HasCjk(string text) => text.Any(character => character is >= '぀' and <= 'ヿ' or >= '一' and <= '鿿' or >= '가' and <= '힯');
}

/// <summary>Runs every provider, removes repeated lists and puts the most likely complete official soundtracks first.</summary>
public sealed class SoundtrackSearch(IReadOnlyList<ISoundtrackProvider> providers)
{
    public IReadOnlyList<ISoundtrackProvider> Providers => providers;

    public async Task<IReadOnlyList<SoundtrackCandidate>> SearchAsync(string query, string gameTitle, int limit = 8, IProgress<string>? progress = null,
        CancellationToken cancellation = default)
    {
        query = query.Trim();
        if (query.Length == 0)
            throw new ArgumentException("The search is empty.", nameof(query));
        var found = new List<SoundtrackCandidate>();
        var errors = new List<Exception>();
        foreach (var provider in providers)
        {
            cancellation.ThrowIfCancellationRequested();
            try { found.AddRange(await provider.SearchAsync(query, limit, progress, cancellation).ConfigureAwait(false)); }
            catch (OperationCanceledException) { throw; }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or JsonException
                or System.ComponentModel.Win32Exception or HttpRequestException)
            {
                errors.Add(error);
            }
        }
        if (found.Count == 0 && errors.Count > 0)
            throw new YouTubeException(errors[0].Message);
        return found.GroupBy(candidate => YouTubeLinks.SourceOf(candidate.Url) ?? candidate.Url, StringComparer.Ordinal)
            .Select(group => group.OrderByDescending(candidate => candidate.Album is not null).First())
            .Select(candidate => candidate with { Score = Score(candidate, gameTitle) })
            .OrderByDescending(candidate => candidate.Score).ThenBy(candidate => candidate.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    /// <summary>
    /// Higher for lists that name the game and say they are its soundtrack, for YouTube Music albums and for verified
    /// official releases. Alternative versions are kept, just after the complete soundtracks.
    /// </summary>
    public static double Score(SoundtrackCandidate candidate, string gameTitle)
    {
        string title = " " + SoundtrackQueries.Normalize(candidate.Title) + " ";
        var words = SoundtrackQueries.Normalize(SoundtrackQueries.WithoutEdition(gameTitle)).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(word => word.Length > 1 || char.IsDigit(word[0])).ToArray();
        int matched = words.Count(word => title.Contains(" " + word + " ", StringComparison.Ordinal));
        // Every word of the game's name counts; a list that misses one (another game of the saga) drops clearly.
        double score = words.Length == 0 ? 0 : 6.0 * matched / words.Length - (matched < words.Length ? 3 : 0);
        if (new[] { " soundtrack ", " ost ", " original sound ", " banda sonora ", " サウンドトラック ", " score ", " music " }.Any(word => title.Contains(word, StringComparison.Ordinal)))
            score += 2;
        if (candidate.Source == SoundtrackSource.YouTubeMusicAlbum)
            score += 1.5;
        if (candidate.Official)
            score += 2;
        if (candidate.TrackCount is >= 8)
            score += 0.5;
        score -= 2.5 * Math.Min(2, candidate.Variants.Count);
        return Math.Round(score, 3);
    }
}

/// <summary>
/// Searches YouTube Music albums and YouTube playlists with yt-dlp, which needs no API key. Albums are read at once
/// (title, songs, length and cover); playlists only when previewed, to keep the search quick.
/// </summary>
public sealed class YouTubeSoundtrackProvider(IYouTubeBackend backend, int albumReads = 6) : ISoundtrackProvider
{
    public string Name => "YouTube";

    public static string AlbumSearchUrl(string query) => $"https://music.youtube.com/search?q={Uri.EscapeDataString(query)}#albums";
    /// <summary>The playlist filter of YouTube's own search page.</summary>
    public static string PlaylistSearchUrl(string query) => $"https://www.youtube.com/results?search_query={Uri.EscapeDataString(query)}&sp=EgIQAw%253D%253D";

    public async Task<IReadOnlyList<SoundtrackCandidate>> SearchAsync(string query, int limit, IProgress<string>? progress, CancellationToken cancellation)
    {
        var candidates = new List<SoundtrackCandidate>();
        Exception? failure = null;
        progress?.Report("albums");
        try
        {
            var albumLinks = Links(await backend.ListAsync(AlbumSearchUrl(query), Math.Min(limit, albumReads), cancellation).ConfigureAwait(false));
            using var gate = new SemaphoreSlim(3);
            int read = 0;
            var albums = await Task.WhenAll(albumLinks.Select(async link =>
            {
                await gate.WaitAsync(cancellation).ConfigureAwait(false);
                try
                {
                    string json = await backend.ReadAsync(link.Url, cancellation).ConfigureAwait(false);
                    progress?.Report($"album {Interlocked.Increment(ref read)}/{albumLinks.Count}");
                    return FromAlbum(json, link.Url);
                }
                catch (YouTubeException) { return null; }
                finally { gate.Release(); }
            })).ConfigureAwait(false);
            candidates.AddRange(albums.OfType<SoundtrackCandidate>());
        }
        catch (Exception error) when (error is YouTubeException or JsonException)
        {
            failure = error;
        }
        progress?.Report("playlists");
        try
        {
            string json = await backend.ListAsync(PlaylistSearchUrl(query), limit, cancellation).ConfigureAwait(false);
            candidates.AddRange(Links(json).Where(link => link.Title.Length > 0).Select(link =>
                new SoundtrackCandidate(link.Url, link.Title, link.Channel, SoundtrackSource.YouTubePlaylist, link.Thumbnail, link.Count)));
        }
        catch (Exception error) when (error is YouTubeException or JsonException)
        {
            failure ??= error;
        }
        if (candidates.Count == 0 && failure is not null)
            throw new YouTubeException(failure.Message);
        return candidates;
    }

    public async Task<MusicAlbumProposal> ReadAsync(SoundtrackCandidate candidate, CancellationToken cancellation)
    {
        if (candidate.Album is { } album)
            return await YouTubeMusic.WithCover(backend, album, candidate.Covers, cancellation).ConfigureAwait(false);
        string json = await backend.ReadAsync(candidate.Url, cancellation).ConfigureAwait(false);
        var (proposal, _) = YouTubeMusic.Parse(json, candidate.Url);
        return await YouTubeMusic.WithCover(backend, proposal, YouTubeMusic.Thumbnails(json).Concat(candidate.Covers), cancellation).ConfigureAwait(false);
    }

    /// <summary>Reads a YouTube Music album answer into a candidate with its songs.</summary>
    public static SoundtrackCandidate? FromAlbum(string json, string url)
    {
        MusicAlbumProposal proposal;
        string? thumbnail;
        try { (proposal, thumbnail) = YouTubeMusic.Parse(json, url); }
        catch (YouTubeException) { return null; }
        // Evidence of an official release: the album is one YouTube Music generates from a distributor's delivery
        // (an "OLAK5uy_" list) and every song comes from an artist's "… - Topic" channel or the album artist's own channel.
        // An official release can still be an arrangement by another artist; Variants marks that.
        bool official;
        using (var document = JsonDocument.Parse(json))
        {
            var entries = document.RootElement.TryGetProperty("entries", out var list) && list.ValueKind == JsonValueKind.Array
                ? list.EnumerateArray().ToArray() : [];
            string artist = proposal.Artist;
            // YouTube sometimes links a few songs to an artist's official channel instead of its "- Topic" channel,
            // so the album needs at least four in five songs on such channels.
            int fromArtists = entries.Count(entry => entry.ValueKind == JsonValueKind.Object
                && entry.TryGetProperty("channel", out var channel) && channel.ValueKind == JsonValueKind.String
                && (channel.GetString() ?? "") is { Length: > 0 } name
                && (name.EndsWith(" - Topic", StringComparison.Ordinal) || name.Trim().Equals(artist, StringComparison.OrdinalIgnoreCase)));
            official = proposal.Folder.Contains("list=OLAK5uy_", StringComparison.Ordinal) && entries.Length > 0 && fromArtists * 5 >= entries.Length * 4;
        }
        long duration = proposal.Tracks.Sum(track => track.DurationMs);
        return new SoundtrackCandidate(proposal.Folder, proposal.Title, proposal.Artist, SoundtrackSource.YouTubeMusicAlbum, thumbnail,
            proposal.Tracks.Count, duration > 0 ? duration : null, official, proposal, YouTubeMusic.Thumbnails(json));
    }

    private sealed record Link(string Url, string Title, string Channel, string? Thumbnail, int? Count);

    private static IReadOnlyList<Link> Links(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("entries", out var entries) || entries.ValueKind != JsonValueKind.Array)
            return [];
        var links = new List<Link>();
        foreach (var entry in entries.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object || !entry.TryGetProperty("url", out var url) || url.GetString() is not { } link
                || !YouTubeLinks.TryNormalize(link, out string normalized) || normalized.Contains("/watch?", StringComparison.Ordinal))
                continue;
            string Text(string name) => entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";
            string? thumbnail = entry.TryGetProperty("thumbnails", out var thumbs) && thumbs.ValueKind == JsonValueKind.Array
                ? thumbs.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object && item.TryGetProperty("url", out var address)
                    && (address.GetString() ?? "").StartsWith("https://", StringComparison.Ordinal))
                    .OrderByDescending(item => item.TryGetProperty("width", out var width) && width.TryGetInt32(out int pixels) ? pixels : 0)
                    .Select(item => item.GetProperty("url").GetString()).FirstOrDefault()
                : null;
            int? count = entry.TryGetProperty("playlist_count", out var number) && number.ValueKind == JsonValueKind.Number ? number.GetInt32() : null;
            string channel = Text("channel").Length > 0 ? Text("channel") : Text("uploader");
            links.Add(new Link(normalized, Text("title"), channel, thumbnail, count));
        }
        return links;
    }
}
