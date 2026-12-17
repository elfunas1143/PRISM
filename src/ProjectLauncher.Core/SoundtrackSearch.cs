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

/// <summary>
/// The platform of a soundtrack search: games sometimes have a different soundtrack on each console, so the console is
/// added to one of the searches and lists naming it rank higher, while lists naming another console rank lower.
/// </summary>
public static class SoundtrackPlatforms
{
    /// <summary>Platforms whose soundtrack lists never name them: a PC game's music is just the game's.</summary>
    private static readonly string[] Unnamed = ["windows", "pc", "microsoftwindows", "windowspc", "steam", "epic", "epicgames", "epicgamesstore",
        "macos", "linux", "steamos", "dos", "msdos", "cloud", "web", "browser"];
    /// <summary>Aliases too common as ordinary words to be read as a console in a title.</summary>
    private static readonly string[] Ambiguous = ["switch", "genesis", "saturn", "steam", "epic", "windows", "pc", "vita", "ds", "gb", "gc", "md", "dc",
        "gg", "sms", "vcs", "2600", "playstation", "xbox", "wii"];

    /// <summary>The words to add to a search for this platform, or "" when soundtracks are not named after it.</summary>
    public static string QueryName(string platform)
    {
        string key = PhysicalFormats.Fold(platform);
        if (key.Length == 0 || Unnamed.Contains(key) || key.Contains("windows", StringComparison.Ordinal))
            return "";
        return string.Join(' ', platform.Replace('|', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>The folded names a list title may use for the platform: its own name and the known aliases.</summary>
    public static IReadOnlyList<string> Aliases(string platform)
    {
        string key = PhysicalFormats.Fold(platform);
        if (key.Length == 0)
            return [];
        var aliases = new HashSet<string>(StringComparer.Ordinal) { key };
        if (PlatformLogos.For(platform) is { } logo)
            aliases.UnionWith(logo.Aliases);
        aliases.ExceptWith(Ambiguous.Where(word => word != key));
        return [.. aliases];
    }

    /// <summary>The platforms a list title names, as the folded keys of the known platforms.</summary>
    public static IReadOnlySet<string> Named(string title)
    {
        var words = SoundtrackQueries.Normalize(title).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var spans = new HashSet<string>(StringComparer.Ordinal);
        for (int start = 0; start < words.Length; start++)
            for (int length = 1; length <= 3 && start + length <= words.Length; length++)
                spans.Add(string.Concat(words.Skip(start).Take(length)));
        var named = new HashSet<string>(StringComparer.Ordinal);
        foreach (var logo in PlatformLogos.All)
            if (logo.Aliases.Any(alias => !Ambiguous.Contains(alias) && spans.Contains(alias)))
                named.Add(logo.Aliases[0]);
        return named;
    }

    /// <summary>Whether a title names this platform (true), another one (false) or none (null).</summary>
    public static bool? Matches(string title, string platform)
    {
        var named = Named(title);
        if (named.Count == 0 || QueryName(platform).Length == 0)
            return null;
        var aliases = Aliases(platform);
        string own = PlatformLogos.For(platform)?.Aliases[0] ?? PhysicalFormats.Fold(platform);
        return named.Contains(own) || named.Any(aliases.Contains);
    }
}

/// <summary>Runs every provider, removes repeated lists and puts the most likely complete official soundtracks first.</summary>
public sealed class SoundtrackSearch(IReadOnlyList<ISoundtrackProvider> providers)
{
    public IReadOnlyList<ISoundtrackProvider> Providers => providers;

    /// <summary>
    /// Searches the soundtracks of a game. With a <paramref name="platform"/> the game's name and console are searched
    /// too, and lists naming that console rank higher.
    /// </summary>
    public async Task<IReadOnlyList<SoundtrackCandidate>> SearchAsync(string query, string gameTitle, int limit = 8, IProgress<string>? progress = null,
        CancellationToken cancellation = default, string? platform = null)
    {
        query = query.Trim();
        if (query.Length == 0)
            throw new ArgumentException("The search is empty.", nameof(query));
        var queries = new List<string> { query };
        if (platform is not null && SoundtrackPlatforms.QueryName(platform) is { Length: > 0 } console)
        {
            string withConsole = $"{SoundtrackQueries.WithoutEdition(gameTitle)} {console} OST";
            if (!queries.Contains(withConsole, StringComparer.OrdinalIgnoreCase))
                queries.Add(withConsole);
        }
        var found = await FindAsync(queries, limit, progress, cancellation).ConfigureAwait(false);
        return found.Select(candidate => candidate with { Score = Score(candidate, gameTitle, platform) })
            .OrderByDescending(candidate => candidate.Score).ThenBy(candidate => candidate.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    /// <summary>
    /// Searches ordinary music: albums and playlists for a song, album or artist. YouTube Music albums come first,
    /// verified official releases before the rest, then the lists that share the most words with the search.
    /// </summary>
    public async Task<IReadOnlyList<SoundtrackCandidate>> SearchMusicAsync(string query, int limit = 8, IProgress<string>? progress = null,
        CancellationToken cancellation = default)
    {
        query = query.Trim();
        if (query.Length == 0)
            throw new ArgumentException("The search is empty.", nameof(query));
        var found = await FindAsync([query], limit, progress, cancellation).ConfigureAwait(false);
        var words = SoundtrackQueries.Normalize(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        double Words(SoundtrackCandidate candidate)
        {
            string text = " " + SoundtrackQueries.Normalize(candidate.Title + " " + candidate.Artist) + " ";
            return words.Length == 0 ? 0 : 4.0 * words.Count(word => text.Contains(" " + word + " ", StringComparison.Ordinal)) / words.Length;
        }
        return found.Select(candidate => candidate with
            {
                Score = Math.Round(Words(candidate) + (candidate.Source == SoundtrackSource.YouTubeMusicAlbum ? 2 : 0) + (candidate.Official ? 2 : 0), 3)
            })
            .OrderByDescending(candidate => candidate.Score).ThenBy(candidate => candidate.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    private async Task<IReadOnlyList<SoundtrackCandidate>> FindAsync(IReadOnlyList<string> queries, int limit, IProgress<string>? progress,
        CancellationToken cancellation)
    {
        var found = new List<SoundtrackCandidate>();
        var errors = new List<Exception>();
        foreach (string query in queries)
        {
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
        }
        if (found.Count == 0 && errors.Count > 0)
            throw new YouTubeException(errors[0].Message);
        return found.GroupBy(candidate => YouTubeLinks.SourceOf(candidate.Url) ?? candidate.Url, StringComparer.Ordinal)
            .Select(group => group.OrderByDescending(candidate => candidate.Album is not null).First()).ToArray();
    }

    /// <summary>
    /// Higher for lists that name the game and say they are its soundtrack, for YouTube Music albums and for verified
    /// official releases. Alternative versions are kept, just after the complete soundtracks. Lists naming the game's
    /// console rank higher, and lists naming another console lower.
    /// </summary>
    public static double Score(SoundtrackCandidate candidate, string gameTitle, string? platform = null)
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
        // A sequel's number the game's name lacks («Octopath Traveler II» for «Octopath Traveler») is another game.
        var gameWords = GameTitleMatch.Words(gameTitle);
        if (GameTitleMatch.Words(candidate.Title).Any(word => word.Length <= 2 && int.TryParse(word, out int number) && number is > 1 and < 16
            && !gameWords.Contains(word)))
            score -= 3;
        // The console matters: some games have another soundtrack on each one.
        if (platform is not null && SoundtrackPlatforms.Matches(candidate.Title, platform) is { } same)
            score += same ? 1.5 : -2;
        return Math.Round(score, 3);
    }
}

/// <summary>
/// Searches YouTube Music albums and YouTube playlists with yt-dlp, which needs no API key. Albums are read at once
/// (title, songs, length and cover); playlists only when previewed, to keep the search quick.
/// </summary>
public sealed class YouTubeSoundtrackProvider(IYouTubeBackend backend, int albumReads = 6) : ISoundtrackProvider
{
    /// <summary>Albums already read, so a second search of the same game does not read them again.</summary>
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, SoundtrackCandidate?> _albums = new(StringComparer.Ordinal);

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
                if (_albums.TryGetValue(link.Url, out var known))
                    return known;
                await gate.WaitAsync(cancellation).ConfigureAwait(false);
                try
                {
                    string json = await backend.ReadAsync(link.Url, cancellation).ConfigureAwait(false);
                    progress?.Report($"album {Interlocked.Increment(ref read)}/{albumLinks.Count}");
                    return _albums[link.Url] = FromAlbum(json, link.Url);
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
