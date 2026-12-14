using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ProjectLauncher.Core;

/// <summary>
/// One game on one platform, suggested while the user types the name of a game that is not in the library. A game
/// released on several consoles is suggested once per console, because its soundtrack can differ on each.
/// </summary>
public sealed record GameRelease(string Id, string Title, string Platform, string Year, string Description = "");

/// <summary>Suggests games by name for the soundtrack import; Wikidata in the launcher, a fixed list in the regression.</summary>
public interface IGameReleaseFinder
{
    Task<IReadOnlyList<GameRelease>> SuggestAsync(string text, LauncherLanguage language, CancellationToken cancellation);

    /// <summary>
    /// Works of another kind (film, series, anime or any other) whose soundtrack is looked for: one suggestion per work,
    /// without a platform.
    /// </summary>
    Task<IReadOnlyList<GameRelease>> SuggestWorksAsync(string text, MusicKind kind, LauncherLanguage language, CancellationToken cancellation) =>
        kind == MusicKind.Game ? SuggestAsync(text, language, cancellation) : Task.FromResult<IReadOnlyList<GameRelease>>([]);

    /// <summary>A picture of the work (its cover or poster when there is one), or null.</summary>
    Task<byte[]?> ImageAsync(GameRelease release, CancellationToken cancellation) => Task.FromResult<byte[]?>(null);
}

/// <summary>
/// Wikidata's entity search (made for typing suggestions) finds the games by name; each game's platforms (P400) come
/// from the Wikibase REST API and their names from one labels request, kept in memory. No account or key is needed.
/// Wikidata's SPARQL service is not used: it is rate-limited too tightly for suggestions while typing.
/// </summary>
public sealed partial class WikidataGameReleases(HttpClient client) : IGameReleaseFinder
{
    private const string Origin = "https://www.wikidata.org";
    private const string UserAgent = "ProjectLauncher/0.1 (personal desktop game metadata lookup)";
    private const int GamesRead = 6;
    /// <summary>The PC's systems share one soundtrack, so they are suggested once, as «PC».</summary>
    private static readonly string[] ComputerSystems = ["microsoftwindows", "windows", "macos", "classicmacos", "linux", "steamos", "msdos", "dos", "macintosh"];
    // Kept for the session, so typing, erasing and typing again asks Wikidata nothing new (it limits bursts of requests).
    private static readonly ConcurrentDictionary<(string Id, string Language), string> PlatformNames = new();
    private static readonly ConcurrentDictionary<string, IReadOnlyList<string>> GamePlatforms = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<(string Text, string Language), IReadOnlyList<SearchItem>> Searches = new();

    public async Task<IReadOnlyList<GameRelease>> SuggestAsync(string text, LauncherLanguage language, CancellationToken cancellation)
    {
        text = text.Trim();
        if (text.Length < 2)
            return [];
        string code = language == LauncherLanguage.Spanish ? "es" : "en";
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var token = timeout.Token;
        var searchKey = (text.ToLowerInvariant(), code);
        if (!Searches.TryGetValue(searchKey, out var found))
        {
            found = ParseSearch(await GetAsync($"/w/api.php?action=wbsearchentities&format=json&type=item&limit=20&language={code}&uselang={code}"
                + $"&search={Uri.EscapeDataString(text)}", token).ConfigureAwait(false));
            if (Searches.Count < 512)
                Searches[searchKey] = found;
        }
        var games = found.Where(item => MayBeGame(item.Description)).Take(GamesRead).ToArray();
        if (games.Length == 0)
            return [];

        using var gate = new SemaphoreSlim(4);
        var platforms = await Task.WhenAll(games.Select(async game =>
        {
            if (GamePlatforms.TryGetValue(game.Id, out var known))
                return known;
            await gate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                var ids = ParsePlatformIds(await GetAsync($"/w/rest.php/wikibase/v1/entities/items/{game.Id}/statements?property=P400", token).ConfigureAwait(false));
                if (GamePlatforms.Count < 2048)
                    GamePlatforms[game.Id] = ids;
                return ids;
            }
            catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.NotFound) { return []; }
            finally { gate.Release(); }
        })).ConfigureAwait(false);
        var byGame = games.Select((game, index) => (game.Id, platforms[index])).ToDictionary(pair => pair.Id, pair => pair.Item2, StringComparer.Ordinal);

        var missing = platforms.SelectMany(ids => ids).Distinct(StringComparer.Ordinal).Where(id => !PlatformNames.ContainsKey((id, code))).ToArray();
        foreach (var chunk in missing.Chunk(50))
        {
            var labels = ParseLabels(await GetAsync($"/w/api.php?action=wbgetentities&format=json&props=labels&languagefallback=1&languages={code}|en|mul"
                + $"&ids={string.Join('|', chunk)}", token).ConfigureAwait(false), code);
            foreach (string id in chunk)
                if (PlatformNames.Count < 2048)
                    PlatformNames[(id, code)] = labels.GetValueOrDefault(id, "");
        }
        var names = byGame.Values.SelectMany(ids => ids).Distinct(StringComparer.Ordinal)
            .ToDictionary(id => id, id => PlatformNames.GetValueOrDefault((id, code), ""), StringComparer.Ordinal);
        return Releases(games, byGame, names);
    }

    private const int ImageWidth = 640;
    private const int ImageBytes = 8 * 1024 * 1024;
    private static readonly ConcurrentDictionary<string, Task<byte[]?>> Images = new(StringComparer.Ordinal);

    /// <summary>
    /// The game's picture: the cover of its English Wikipedia article (the infobox image), else the image or the logo
    /// Wikidata gives it on Wikimedia Commons. One thumbnail <see cref="ImageWidth"/> pixels wide, kept for the session.
    /// </summary>
    public Task<byte[]?> ImageAsync(GameRelease release, CancellationToken cancellation)
    {
        if (!IsEntityId(release.Id))
            return Task.FromResult<byte[]?>(null);
        if (Images.TryGetValue(release.Id, out var known) && !known.IsFaulted && !known.IsCanceled)
            return known;
        var task = FindImageAsync(release.Id, cancellation);
        if (Images.Count < 512)
            Images[release.Id] = task;
        return task;
    }

    private async Task<byte[]?> FindImageAsync(string id, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var token = timeout.Token;
        // Wikidata limits bursts (the suggestions have just asked it), so a busy answer is retried once a moment later.
        async Task<string> Ask(string target)
        {
            try { return await GetAsync(target, token).ConfigureAwait(false); }
            catch (HttpRequestException error) when (error.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
            {
                await Task.Delay(TimeSpan.FromSeconds(3), token).ConfigureAwait(false);
                return await GetAsync(target, token).ConfigureAwait(false);
            }
        }
        // The cover of the English article first; Commons (the item's image, then its logo) only when there is none.
        string article = ParseSitelink(await Ask($"/w/api.php?action=wbgetentities&format=json&props=sitelinks&sitefilter=enwiki&ids={id}").ConfigureAwait(false), "enwiki");
        if (article.Length > 0)
        {
            string file = ParsePageImage(await GetAsync("https://en.wikipedia.org/w/api.php?action=query&format=json&formatversion=2&prop=pageprops"
                + $"&ppprop=page_image&titles={Uri.EscapeDataString(article)}", token).ConfigureAwait(false));
            if (file.Length > 0 && await ThumbnailAsync("https://en.wikipedia.org", file, token).ConfigureAwait(false) is { } cover)
                return cover;
        }
        foreach (string property in new[] { "P18", "P154" })
        {
            string file;
            try { file = ParseCommonsFile(await Ask($"/w/rest.php/wikibase/v1/entities/items/{id}/statements?property={property}").ConfigureAwait(false), property); }
            catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.NotFound) { continue; }
            if (file.Length > 0 && await ThumbnailAsync("https://commons.wikimedia.org", file, token).ConfigureAwait(false) is { } picture)
                return picture;
        }
        return null;
    }

    /// <summary>A <see cref="ImageWidth"/>-pixel thumbnail of a file of <paramref name="wiki"/>, only from Wikimedia's servers.</summary>
    private async Task<byte[]?> ThumbnailAsync(string wiki, string file, CancellationToken cancellation)
    {
        string thumbnail = ParseThumbnail(await GetAsync($"{wiki}/w/api.php?action=query&format=json&formatversion=2&prop=imageinfo&iiprop=url"
            + $"&iiurlwidth={ImageWidth}&titles={Uri.EscapeDataString("File:" + file)}", cancellation).ConfigureAwait(false));
        return Uri.TryCreate(thumbnail, UriKind.Absolute, out var address) && address.Scheme == Uri.UriSchemeHttps
            && address.Host.EndsWith(".wikimedia.org", StringComparison.OrdinalIgnoreCase)
            ? await GetBytesAsync(address, cancellation).ConfigureAwait(false) : null;
    }

    /// <summary>The title of the item's article on <paramref name="site"/> in a <c>wbgetentities</c> answer, or "".</summary>
    public static string ParseSitelink(string json, string site)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("entities", out var entities) || entities.ValueKind != JsonValueKind.Object)
            return "";
        foreach (var entity in entities.EnumerateObject())
            if (entity.Value.TryGetProperty("sitelinks", out var links) && links.ValueKind == JsonValueKind.Object
                && links.TryGetProperty(site, out var link))
                return Clip(Text(link, "title"), 300);
        return "";
    }

    /// <summary>The infobox image of a page in a <c>prop=pageprops</c> answer, or "".</summary>
    public static string ParsePageImage(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("query", out var query) || !query.TryGetProperty("pages", out var pages) || pages.ValueKind != JsonValueKind.Array)
            return "";
        foreach (var page in pages.EnumerateArray())
            if (page.TryGetProperty("pageprops", out var properties) && Text(properties, "page_image") is { Length: > 0 } file)
                return Clip(file, 300);
        return "";
    }

    /// <summary>The first file of a Commons-media statement (P18 image, P154 logo) in a REST answer, or "".</summary>
    public static string ParseCommonsFile(string json, string property)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty(property, out var statements) || statements.ValueKind != JsonValueKind.Array)
            return "";
        foreach (var statement in statements.EnumerateArray())
            if (Text(statement, "rank") != "deprecated" && statement.TryGetProperty("value", out var value) && Text(value, "type") == "value"
                && Text(value, "content") is { Length: > 0 } file)
                return Clip(file, 300);
        return "";
    }

    /// <summary>The thumbnail address of an <c>imageinfo</c> answer, or "".</summary>
    public static string ParseThumbnail(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("query", out var query) || !query.TryGetProperty("pages", out var pages) || pages.ValueKind != JsonValueKind.Array)
            return "";
        foreach (var page in pages.EnumerateArray())
            if (page.TryGetProperty("imageinfo", out var info) && info.ValueKind == JsonValueKind.Array)
                foreach (var entry in info.EnumerateArray())
                    if (Text(entry, "thumburl") is { Length: > 0 } address)
                        return address;
        return "";
    }

    private async Task<byte[]> GetBytesAsync(Uri address, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.UserAgent.ParseAdd(UserAgent);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await response.Content.LoadIntoBufferAsync(ImageBytes, cancellation).ConfigureAwait(false);
        return await response.Content.ReadAsByteArrayAsync(cancellation).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<GameRelease>> SuggestWorksAsync(string text, MusicKind kind, LauncherLanguage language, CancellationToken cancellation)
    {
        if (kind == MusicKind.Game)
            return await SuggestAsync(text, language, cancellation).ConfigureAwait(false);
        text = text.Trim();
        if (text.Length < 2)
            return [];
        string code = language == LauncherLanguage.Spanish ? "es" : "en";
        var searchKey = (text.ToLowerInvariant(), code);
        if (!Searches.TryGetValue(searchKey, out var found))
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            found = ParseSearch(await GetAsync($"/w/api.php?action=wbsearchentities&format=json&type=item&limit=20&language={code}&uselang={code}"
                + $"&search={Uri.EscapeDataString(text)}", timeout.Token).ConfigureAwait(false));
            if (Searches.Count < 512)
                Searches[searchKey] = found;
        }
        return Works(found, kind);
    }

    /// <summary>The search results that are works of <paramref name="kind"/>, one suggestion each, in the search's order.</summary>
    public static IReadOnlyList<GameRelease> Works(IReadOnlyList<SearchItem> items, MusicKind kind) =>
        items.Where(item => IsWork(item.Description, kind)).Select(item => new GameRelease(item.Id, item.Title, "", YearOf(item.Description), item.Description)).ToArray();

    /// <summary>
    /// Whether a description («película de 1988», «serie de televisión estadounidense», «serie de anime»…) is of a work
    /// of <paramref name="kind"/>. Any other kind takes every result that is not a game, a person, a place, a
    /// disambiguation page or a Wikimedia page; results without a description only there.
    /// </summary>
    public static bool IsWork(string description, MusicKind kind)
    {
        string text = description.ToLowerInvariant();
        // An anime film is both a film and an anime: it is found under either.
        bool anime = Has(text, "anime", "animé", "animación japonesa", "japanese animat");
        bool film = Has(text, "película", "pelicula", "film", "movie", "largometraje") && !Has(text, "serie de películas", "film series", "franquicia", "franchise");
        bool series = Has(text, "serie de televisión", "serie de television", "serie de tv", "serie web", "miniserie", "telenovela", "television series", "tv series",
            "web series", "miniseries", "sitcom", "television program", "programa de televisión", "serie animada", "animated series", "serie de animación");
        bool game = Has(text, "videojuego", "video game", "videogame");
        return kind switch
        {
            MusicKind.Anime => anime,
            MusicKind.Movie => film,
            MusicKind.Series => series && !anime,
            MusicKind.Game => MayBeGame(description),
            _ => !game && !Has(text, "desambiguación", "disambiguation", "wikimedia", "categoría", "category", "persona", "humano", "human",
                "ciudad", "city", "país", "country", "municipio", "municipality", "apellido", "surname", "nombre de pila", "given name")
        };
    }

    private static bool Has(string text, params string[] words) => words.Any(text.Contains);

    public sealed record SearchItem(string Id, string Title, string Description);

    /// <summary>The entities of a <c>wbsearchentities</c> answer, in its order.</summary>
    public static IReadOnlyList<SearchItem> ParseSearch(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("search", out var search) || search.ValueKind != JsonValueKind.Array)
            return [];
        var items = new List<SearchItem>();
        foreach (var entry in search.EnumerateArray())
        {
            string id = Text(entry, "id"), label = Text(entry, "label");
            if (IsEntityId(id) && label.Length > 0 && items.All(item => item.Id != id))
                items.Add(new SearchItem(id, Clip(label, 200), Clip(Text(entry, "description"), 200)));
        }
        return items;
    }

    /// <summary>
    /// Whether a search result can be a game: its description says it is a video game and not a series or franchise.
    /// Results without a description are kept; they are suggested only if they have platforms.
    /// </summary>
    public static bool MayBeGame(string description)
    {
        string text = description.ToLowerInvariant();
        if (text.Length == 0)
            return true;
        bool game = text.Contains("videojuego") || text.Contains("video game") || text.Contains("videogame");
        bool group = new[] { "serie de videojuegos", "video game series", "franquicia", "franchise", "saga de videojuegos", "video game compilation",
            "recopilación de videojuegos" }.Any(text.Contains);
        return game && !group;
    }

    /// <summary>The platform items of a REST <c>statements?property=P400</c> answer, in their order; deprecated ones are left out.</summary>
    public static IReadOnlyList<string> ParsePlatformIds(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("P400", out var statements) || statements.ValueKind != JsonValueKind.Array)
            return [];
        var ids = new List<string>();
        foreach (var statement in statements.EnumerateArray())
        {
            if (Text(statement, "rank") == "deprecated" || !statement.TryGetProperty("value", out var value) || Text(value, "type") != "value")
                continue;
            string id = Text(value, "content");
            if (IsEntityId(id) && !ids.Contains(id))
                ids.Add(id);
        }
        return ids;
    }

    /// <summary>The label of each entity of a <c>wbgetentities</c> answer in <paramref name="language"/>, else English, else any.</summary>
    public static IReadOnlyDictionary<string, string> ParseLabels(string json, string language)
    {
        using var document = JsonDocument.Parse(json);
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!document.RootElement.TryGetProperty("entities", out var entities) || entities.ValueKind != JsonValueKind.Object)
            return labels;
        foreach (var entity in entities.EnumerateObject())
        {
            if (!entity.Value.TryGetProperty("labels", out var names) || names.ValueKind != JsonValueKind.Object)
                continue;
            string label = new[] { language, "en", "mul" }.Select(code => names.TryGetProperty(code, out var name) ? Text(name, "value") : "")
                .FirstOrDefault(value => value.Length > 0) ?? names.EnumerateObject().Select(name => Text(name.Value, "value")).FirstOrDefault(value => value.Length > 0) ?? "";
            if (label.Length > 0)
                labels[entity.Name] = Clip(label, 120);
        }
        return labels;
    }

    /// <summary>
    /// One suggestion per game and platform, in the search's order; the PC's systems become one «PC». Games without a
    /// named platform are left out. The year is the one the description gives («videojuego de 2016», «2016 video game»).
    /// </summary>
    public static IReadOnlyList<GameRelease> Releases(IReadOnlyList<SearchItem> games, IReadOnlyDictionary<string, IReadOnlyList<string>> platforms,
        IReadOnlyDictionary<string, string> names)
    {
        var releases = new List<GameRelease>();
        foreach (var game in games)
        {
            var shown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string id in platforms.GetValueOrDefault(game.Id) ?? [])
            {
                string name = names.GetValueOrDefault(id, "");
                if (name.Length == 0)
                    continue;
                if (ComputerSystems.Contains(PhysicalFormats.Fold(name)))
                    name = "PC";
                if (shown.Add(name))
                    releases.Add(new GameRelease(game.Id, game.Title, name, YearOf(game.Description), game.Description));
            }
        }
        return releases;
    }

    public static string YearOf(string description) => Year().Match(description) is { Success: true } match ? match.Value : "";

    [GeneratedRegex(@"\b(19[5-9]\d|20\d\d)\b")]
    private static partial Regex Year();

    private async Task<string> GetAsync(string target, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, target.StartsWith("https://", StringComparison.Ordinal) ? target : Origin + target);
        request.Headers.UserAgent.ParseAdd(UserAgent);
        request.Headers.Accept.ParseAdd("application/json");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
        if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
            throw new HttpRequestException("Wikidata is busy; try again in a minute.", null, response.StatusCode);
        response.EnsureSuccessStatusCode();
        await response.Content.LoadIntoBufferAsync(2 * 1024 * 1024, cancellation).ConfigureAwait(false);
        return await response.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false);
    }

    private static string Text(JsonElement item, string key) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";

    private static bool IsEntityId(string id) => id.Length is >= 2 and <= 16 && id[0] == 'Q'
        && id[1] is >= '1' and <= '9' && id.AsSpan(1).IndexOfAnyExceptInRange('0', '9') < 0;

    private static string Clip(string value, int limit) => value.Length <= limit ? value : value[..limit];
}
