using System.Globalization;
using System.Text.Json;

namespace ProjectLauncher.Core;

/// <summary>
/// Game manuals from the Internet Archive (https://archive.org/advancedsearch.php), without a key: its manual
/// collections («consolemanuals», «manuals», the PS2 and Xbox sets…) hold scanned manuals as PDF. The search asks for
/// texts in those collections whose title shares the game's words, ranks them with <see cref="GameTitleMatch"/> and the
/// platform, then reads each item's file list for its PDF. The thumbnail is the item's cover tile.
/// </summary>
internal sealed class InternetArchiveManualProvider : IArtworkProvider
{
    private const string Api = "https://archive.org";
    private const int PageSize = 12;
    private static readonly RateGate Gate = new(TimeSpan.FromMilliseconds(250));
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Chosen = new(StringComparer.Ordinal);

    public string Id => "archive";
    public string Name => "Internet Archive";
    public ProviderAccess Access => ProviderAccess.Open;
    public bool Pages => true;
    public bool Supports(ArtworkRequest request) => request.Kind == ResourceKind.Manual;
    public bool Serves(Uri image) => ArtworkProviders.HostIs(image, "archive.org") || image.Host.EndsWith(".archive.org", StringComparison.OrdinalIgnoreCase);

    /// <summary>Words of a platform as manual titles write it: «PlayStation 2» is also «PS2».</summary>
    internal static IEnumerable<string> PlatformWords(string platform)
    {
        string folded = LaunchBoxIndex.Fold(platform);
        if (folded.Length == 0)
            yield break;
        yield return folded;
        if (folded.StartsWith("playstation", StringComparison.Ordinal))
            yield return "ps" + folded["playstation".Length..].Trim();
        if (folded.StartsWith("nintendo ", StringComparison.Ordinal))
            yield return folded["nintendo ".Length..];
        if (folded is "windows" or "pc")
            yield return "pc";
    }

    public async Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation)
    {
        // The telling words of the title, each one required; when nothing has them all, other ways to write it.
        JsonElement[] docs = [];
        var tried = new HashSet<string>(StringComparer.Ordinal);
        // Later pages go on with the way of writing that found the first.
        var ways = query.Page > 0 && Chosen.TryGetValue(query.Title, out string? chosen) ? [chosen]
            : GameTitleMatch.Alternatives(query.Title).Prepend(query.Title).Take(5);
        foreach (string written in ways)
        {
            var words = GameTitleMatch.Words(written).Where(word => !GameTitleMatch.IsReleaseWord(word) && (word.Length > 1 || char.IsDigit(word[0])))
                .Distinct().Take(6).ToArray();
            if (words.Length == 0 || !tried.Add(string.Join(' ', words)))
                continue;
            docs = await Find(words).ConfigureAwait(false);
            if (docs.Length > 0 || query.Page > 0)
            {
                Chosen[query.Title] = written;
                break;
            }
        }
        var platform = PlatformWords(query.Platform).Concat(PlatformWords(query.OtherPlatform)).ToArray();
        var items = docs.Select(item =>
        {
            string id = ArtworkProviders.Text(item, "identifier");
            string name = ArtworkProviders.Text(item, "title");
            string folded = LaunchBoxIndex.Fold(name + " " + id.Replace('_', ' ').Replace('-', ' '));
            int score = GameTitleMatch.Score(query.Title, Clean(name));
            if (platform.Any(word => $" {folded} ".Contains($" {word} ", StringComparison.Ordinal)))
                score += 25;
            string[] declared = !item.TryGetProperty("language", out var language) ? []
                : language.ValueKind == JsonValueKind.Array ? [.. language.EnumerateArray().Select(part => part.ToString())] : [language.ToString()];
            return (Id: id, Name: name, Score: score, Languages: ManualLanguage.Of(name + " " + id, declared));
        }).Where(item => item.Id.Length > 0 && item.Score >= 35).OrderByDescending(item => item.Score).ToArray();
        // The PDF of each item, read from its file list; items without one are left out.
        var found = await Task.WhenAll(items.Select(async item =>
        {
            try
            {
                return (item.Score, Candidate: await Read(item.Id, item.Name, item.Languages).ConfigureAwait(false));
            }
            catch (Exception error) when (error is HttpRequestException or JsonException or TaskCanceledException && !cancellation.IsCancellationRequested)
            {
                return (item.Score, Candidate: null);
            }
        })).ConfigureAwait(false);
        return [.. found.Where(item => item.Candidate is not null).OrderByDescending(item => item.Score).Select(item => item.Candidate!)];

        async Task<JsonElement[]> Find(string[] words)
        {
            string title = string.Join(" AND ", words.Select(word => char.IsDigit(word[0]) && int.TryParse(word, out int number) && number is > 1 and < 16
                ? $"({word} OR {Roman(number)})" : word));
            string search = $"title:({title}) AND mediatype:texts AND (collection:consolemanuals OR collection:manuals OR collection:gamemanuals OR subject:manual)";
            string url = $"{Api}/advancedsearch.php?q={Uri.EscapeDataString(search)}&fl[]=identifier&fl[]=title&fl[]=language" +
                $"&rows={PageSize}&page={(query.Page + 1).ToString(CultureInfo.InvariantCulture)}&output=json";
            using var document = await ArtworkProviders.GetJsonAsync(client, url, cancellation, gate: Gate).ConfigureAwait(false);
            if (!document.RootElement.TryGetProperty("response", out var response) || !response.TryGetProperty("docs", out var list)
                || list.ValueKind != JsonValueKind.Array)
                return [];
            return [.. list.EnumerateArray().Select(item => item.Clone())];
        }

        async Task<ArtworkCandidate?> Read(string id, string name, IReadOnlyList<string> languages)
        {
            using var files = await ArtworkProviders.GetJsonAsync(client, $"{Api}/metadata/{Uri.EscapeDataString(id)}/files", cancellation, gate: Gate)
                .ConfigureAwait(false);
            if (!files.RootElement.TryGetProperty("result", out var list) || list.ValueKind != JsonValueKind.Array)
                return null;
            // The original scan first; the archive's own text PDF when there is no other.
            var pdf = list.EnumerateArray()
                .Select(file => (Name: ArtworkProviders.Text(file, "name"), Source: ArtworkProviders.Text(file, "source"),
                    Size: long.TryParse(ArtworkProviders.Text(file, "size"), NumberStyles.None, CultureInfo.InvariantCulture, out long size) ? size : 0))
                .Where(file => file.Name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) && file.Size is > 0 and <= ArtworkProviders.MaxDocumentBytes)
                .OrderBy(file => file.Source == "original" ? 0 : 1).ThenByDescending(file => file.Size).FirstOrDefault();
            if (pdf.Name is null)
                return null;
            string path = string.Join('/', pdf.Name.Split('/').Select(Uri.EscapeDataString));
            string escaped = Uri.EscapeDataString(id);
            return new ArtworkCandidate(Id, name, new Uri($"{Api}/services/img/{escaped}"), new Uri($"{Api}/download/{escaped}/{path}"), 0, 0,
                "Internet Archive: derechos de sus titulares · rights of their owners", new Uri($"{Api}/details/{escaped}"))
            {
                Document = true,
                Languages = languages,
                Variant = ArtworkVariant.Scan,
                Edition = (pdf.Size / (1024.0 * 1024)).ToString("0.0", CultureInfo.InvariantCulture) + " MB"
            };
        }
    }

    /// <summary>A manual's title without what the collections add: «XBOX Manual: Silent Hill 2» → «Silent Hill 2».</summary>
    internal static string Clean(string title)
    {
        string text = title;
        int colon = text.IndexOf(':');
        if (colon > 0 && LaunchBoxIndex.Fold(text[..colon]).Contains("manual", StringComparison.Ordinal))
            text = text[(colon + 1)..];
        foreach (string word in new[] { "Manual", "manual", "Instruction Booklet", "Spielanleitung" })
            text = text.Replace(word, " ", StringComparison.Ordinal);
        return text;
    }

    private static string Roman(int number) => number switch
    {
        2 => "ii", 3 => "iii", 4 => "iv", 5 => "v", 6 => "vi", 7 => "vii", 8 => "viii", 9 => "ix", 10 => "x",
        11 => "xi", 12 => "xii", 13 => "xiii", 14 => "xiv", _ => "xv"
    };
}
