using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Collections.Concurrent;

namespace ProjectLauncher.Core;

public sealed class WikidataGameProvider(HttpClient client) : IMetadataProvider
{
    private const string Origin = "https://www.wikidata.org";
    private const string VideoGame = "Q7889";
    private static readonly string[] CoreLabels = ["P178", "P123", "P136", "P400"];
    private static readonly string[] AdditionalLabels = ["P8345", "P179", "P404", "P407", "P852", "P908", "P853", "P914", "P479", "P437", "P408"];
    private static readonly (string Property, string Catalog)[] CatalogProperties =
        [("P1733", "Steam"), ("P2864", "OpenCritic"), ("P5794", "IGDB"), ("P1933", "MobyGames")];
    private readonly ConcurrentDictionary<(string Id, string Language), string> _labelCache = new();
    private long _retryAt;

    public async Task<IReadOnlyList<MetadataCandidate>> FindAsync(MetadataLookup lookup, CancellationToken cancellation)
    {
        TimeSpan retry = DateTimeOffset.FromUnixTimeSeconds(Interlocked.Read(ref _retryAt)) - DateTimeOffset.UtcNow;
        if (retry > TimeSpan.Zero)
            throw new MetadataThrottledException(retry);
        string language = lookup.Language == LauncherLanguage.Spanish ? "es" : "en";
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(25));
        CancellationToken token = timeout.Token;
        string[] ids = IsEntityId(lookup.Title) ? [lookup.Title] : await SearchIds(lookup.Title, language, token).ConfigureAwait(false);
        var games = new List<(string Id, JsonElement Item)>();
        foreach (string id in ids)
        {
            try
            {
                using var details = await GetAsync($"/wiki/Special:EntityData/{id}.json", language, token).ConfigureAwait(false);
                if (!details.RootElement.GetProperty("entities").TryGetProperty(id, out var entity)
                    || !EntityClaims(entity, "P31").Contains(VideoGame))
                    continue;
                games.Add((id, entity.Clone()));
            }
            catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.NotFound) { }
        }

        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        var core = games.SelectMany(game => CoreLabels.SelectMany(property => EntityClaims(game.Item, property).Take(3))).Distinct().Take(12);
        var scorePlatforms = games.SelectMany(game => Statements(game.Item, "P444")
            .SelectMany(statement => EntityQualifiers(statement, "P400")).Take(4)).Distinct().Take(4);
        var extra = games.SelectMany(game => AdditionalLabels.SelectMany(property => EntityClaims(game.Item, property).Take(2))).Distinct();
        foreach (string id in core.Concat(scorePlatforms).Concat(extra).Distinct().Take(24))
        {
            var key = (id, language);
            if (!_labelCache.TryGetValue(key, out string? label))
            {
                try
                {
                    using var labels = await GetAsync($"/w/rest.php/wikibase/v1/entities/items/{id}/labels", language, token)
                        .ConfigureAwait(false);
                    label = String(labels.RootElement, language);
                    if (label.Length == 0)
                        label = String(labels.RootElement, "en");
                }
                catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.NotFound) { label = ""; }
                catch (MetadataThrottledException delay)
                {
                    // The game entities were already fetched. Keep their available fields and pause further requests.
                    Interlocked.Exchange(ref _retryAt, DateTimeOffset.UtcNow.Add(delay.RetryAfter).ToUnixTimeSeconds());
                    break;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested && !cancellation.IsCancellationRequested)
                {
                    break;
                }
                if (_labelCache.Count < 256)
                    _labelCache.TryAdd(key, label);
            }
            names[id] = Clip(label, 140);
        }

        return games.Select(game =>
        {
            JsonElement native = Claims(game.Item, "P1705").FirstOrDefault(value => String(value, "text").Length > 0);
            string original = String(native, "language");
            string originalTitle = Clip(String(native, "text"), 160);
            string name = Local(game.Item, "labels", language, 160, original);
            string year = Claims(game.Item, "P577").Select(Year).Where(year => year.Length > 0)
                .Order(StringComparer.Ordinal).FirstOrDefault() ?? "";
            string fullDate = Claims(game.Item, "P577").Select(ExactDate)
                .Where(date => date.Length == 10 && date.StartsWith(year + "-", StringComparison.Ordinal))
                .Order(StringComparer.Ordinal).FirstOrDefault() ?? "";
            string franchise = Names(game.Item, "P8345");
            var details = new GameDetails(
                originalTitle,
                Local(game.Item, "descriptions", language, 500, original),
                year,
                Names(game.Item, "P178"), Names(game.Item, "P123"), Names(game.Item, "P136"), Names(game.Item, "P400"),
                ReleaseDate: fullDate, Franchise: franchise.Length > 0 ? franchise : Names(game.Item, "P179"),
                Players: PlayerCount(game.Item, language),
                GameModes: Names(game.Item, "P404"), Languages: Names(game.Item, "P407"),
                AgeRatings: Clip(string.Join(", ", new[] { "P852", "P908", "P853", "P914" }
                    .Select(property => Names(game.Item, property)).Where(value => value.Length > 0).Distinct()), 500),
                InputDevices: Names(game.Item, "P479"), DistributionFormat: Names(game.Item, "P437"),
                CatalogIds: CatalogIds(game.Item),
                TechnicalDetails: Names(game.Item, "P408"),
                ExternalRatings: ReviewScores(game.Item, names, language));
            return new MetadataCandidate("wikidata:" + game.Id, name.Length == 0 ? originalTitle : name, details);
        }).Where(candidate => candidate.Label.Length > 0).ToArray();

        string Names(JsonElement item, string property) => Clip(string.Join(", ",
            EntityClaims(item, property).Take(5).Select(id => names.GetValueOrDefault(id, ""))
                .Where(value => value.Length > 0).Distinct(StringComparer.Ordinal)), 500);
    }

    private async Task<string[]> SearchIds(string title, string language, CancellationToken cancellation)
    {
        using var search = await GetAsync($"/w/rest.php/v1/search/page?q={Uri.EscapeDataString(title)}&limit=6", language, cancellation)
            .ConfigureAwait(false);
        return search.RootElement.GetProperty("pages").EnumerateArray().Select(item => String(item, "key"))
            .Where(IsEntityId).Distinct(StringComparer.Ordinal).Take(6).ToArray();
    }

    private async Task<JsonDocument> GetAsync(string target, string language, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Origin + target);
        request.Headers.UserAgent.ParseAdd("ProjectLauncher/0.1 (personal desktop game metadata lookup)");
        request.Headers.AcceptLanguage.ParseAdd(language);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
        if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
        {
            var wait = response.Headers.RetryAfter?.Delta
                ?? (response.Headers.RetryAfter?.Date is { } end ? end - DateTimeOffset.UtcNow : TimeSpan.FromMinutes(1));
            throw new MetadataThrottledException(wait < TimeSpan.FromMinutes(1) ? TimeSpan.FromMinutes(1) : wait);
        }
        response.EnsureSuccessStatusCode();
        await response.Content.LoadIntoBufferAsync(4 * 1024 * 1024, cancellation).ConfigureAwait(false);
        using var stream = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellation).ConfigureAwait(false);
    }

    private static IEnumerable<string> EntityClaims(JsonElement item, string property) =>
        Claims(item, property).Select(value => String(value, "id")).Where(IsEntityId).Distinct(StringComparer.Ordinal);

    private static string CatalogIds(JsonElement item) => Clip(string.Join(", ", CatalogProperties.SelectMany(catalog =>
        Claims(item, catalog.Property)
            .Where(value => value.ValueKind == JsonValueKind.String)
            .Select(value => value.GetString()!)
            .Where(id => id.Length is > 0 and <= 48 && id.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-' or '/'))
            .Distinct(StringComparer.Ordinal)
            .Take(2)
            .Select(id => $"{catalog.Catalog} {id}"))), 500);

    private static string ReviewScores(JsonElement item, Dictionary<string, string> names, string language)
    {
        var scores = new List<string>();
        foreach (var statement in Statements(item, "P444"))
        {
            if (!statement.TryGetProperty("mainsnak", out var snak) || SnakValue(snak) is not { ValueKind: JsonValueKind.String } value)
                continue;
            string score = value.GetString()!.Trim();
            if (score.Length is < 1 or > 40 || score.Any(char.IsControl)
                || score.Equals("N/A", StringComparison.OrdinalIgnoreCase)
                || statement.TryGetProperty("qualifiers", out var qualifiers) && qualifiers.TryGetProperty("P518", out _))
                continue;
            string[] platforms = EntityQualifiers(statement, "P400").Distinct().Select(id =>
                names.GetValueOrDefault(id) is { Length: > 0 } name ? name
                    : language == "es" ? $"plataforma {id}" : $"platform {id}").Take(3).ToArray();
            var contexts = new List<string>(platforms);
            foreach (string method in EntityQualifiers(statement, "P459").Distinct())
            {
                string caption = method switch
                {
                    "Q119576498" => language == "es" ? "recomendación de la crítica" : "critics recommend",
                    "Q114712322" => language == "es" ? "promedio de la crítica" : "critic average",
                    _ => ""
                };
                if (caption.Length > 0)
                    contexts.Add(caption);
            }
            scores.Add(contexts.Count == 0 ? score : $"{score} ({string.Join(", ", contexts)})");
        }
        const string separator = " · ";
        var summary = new System.Text.StringBuilder();
        foreach (string score in scores.Distinct(StringComparer.Ordinal).Take(12))
        {
            int separatorLength = summary.Length == 0 ? 0 : separator.Length;
            if (summary.Length + separatorLength + score.Length > 500)
                break;
            if (separatorLength > 0)
                summary.Append(separator);
            summary.Append(score);
        }
        return summary.ToString();
    }

    private static IEnumerable<string> EntityQualifiers(JsonElement statement, string property)
    {
        if (statement.TryGetProperty("qualifiers", out var qualifiers)
            && qualifiers.TryGetProperty(property, out var snaks) && snaks.ValueKind == JsonValueKind.Array)
        {
            foreach (var snak in snaks.EnumerateArray())
            {
                string id = String(SnakValue(snak), "id");
                if (IsEntityId(id))
                    yield return id;
            }
        }
    }

    private static IEnumerable<JsonElement> Statements(JsonElement item, string property) =>
        item.TryGetProperty("claims", out var claims) && claims.TryGetProperty(property, out var entries) && entries.ValueKind == JsonValueKind.Array
            ? entries.EnumerateArray().Where(entry => String(entry, "rank") != "deprecated") : [];

    private static JsonElement SnakValue(JsonElement snak) =>
        snak.TryGetProperty("datavalue", out var value) && value.TryGetProperty("value", out var content) ? content : default;

    private static IEnumerable<JsonElement> Claims(JsonElement item, string property)
    {
        var valid = Statements(item, property).ToArray();
        bool preferred = valid.Any(entry => String(entry, "rank") == "preferred");
        foreach (var entry in valid)
        {
            if ((!preferred || String(entry, "rank") == "preferred") && entry.TryGetProperty("mainsnak", out var snak)
                && SnakValue(snak) is { ValueKind: not JsonValueKind.Undefined } value)
                yield return value;
        }
    }

    private static string Year(JsonElement value)
    {
        string time = String(value, "time");
        if (time.Length < 6 || time[0] != '+' || time[5] != '-'
            || !value.TryGetProperty("precision", out var precision) || precision.GetInt32() < 9)
            return "";
        return int.TryParse(time.AsSpan(1, 4), NumberStyles.None, CultureInfo.InvariantCulture, out int year) && year > 0 ? time[1..5] : "";
    }

    private static string ExactDate(JsonElement value)
    {
        string time = String(value, "time");
        if (time.Length < 12 || time[0] != '+' || time[11] != 'T'
            || !value.TryGetProperty("precision", out var precision) || !precision.TryGetInt32(out int digits) || digits < 11)
            return "";
        string calendar = String(value, "calendarmodel");
        if (calendar.Length > 0 && !calendar.EndsWith("/Q1985727", StringComparison.Ordinal))
            return "";
        string date = time[1..11];
        return DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) ? date : "";
    }

    private static string PlayerCount(JsonElement item, string language)
    {
        int? minimum = Quantity("P1872", values => values.Min());
        int? maximum = Quantity("P1873", values => values.Max());
        if (minimum is { } low && maximum is { } high)
            return low == high ? $"{low}" : low < high ? $"{low}–{high}" : "";
        if (minimum is { } min)
            return language == "es" ? $"Mínimo {min}" : $"Minimum {min}";
        return maximum is { } max ? language == "es" ? $"Máximo {max}" : $"Maximum {max}" : "";

        int? Quantity(string property, Func<IEnumerable<int?>, int?> choose) => choose(Claims(item, property)
            .Select(value => int.TryParse(String(value, "amount"), NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out int count) && count > 0 ? (int?)count : null));
    }

    private static string Local(JsonElement item, string group, string language, int limit, string original)
    {
        if (!item.TryGetProperty(group, out var values))
            return "";
        if (values.TryGetProperty(language, out var translated))
            return Clip(String(translated, "value"), limit);
        if (original.Length > 0 && values.TryGetProperty(original, out var native))
            return Clip(String(native, "value"), limit);
        return values.TryGetProperty("en", out var english) ? Clip(String(english, "value"), limit) : "";
    }

    private static string String(JsonElement item, string key) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? "" : "";

    private static bool IsEntityId(string id) => id.Length is >= 2 and <= 16 && id[0] == 'Q'
        && id[1] is >= '1' and <= '9' && id.AsSpan(1).IndexOfAnyExceptInRange('0', '9') < 0;

    private static string Clip(string value, int limit) => value.Length <= limit ? value
        : value[..(char.IsHighSurrogate(value[limit - 1]) ? limit - 1 : limit)];
}
