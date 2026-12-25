using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>How far the download or the indexing of the LaunchBox database has gone.</summary>
public sealed record LaunchBoxProgress(LaunchBoxStep Step, long Done, long Total);
public enum LaunchBoxStep { Downloading, Indexing, Ready }

/// <summary>What the local copy of the LaunchBox database holds.</summary>
public sealed record LaunchBoxSummary(long Games, long Images, DateTimeOffset Built);

/// <summary>
/// The LaunchBox Games Database (R7): it has no search API, so its public dump (Metadata.zip, about 110 MB, updated
/// daily) is downloaded when the user asks for it and indexed into a local SQLite file in the cache, outside the
/// launcher's database and its backups. Searches then run on the computer; only the chosen images are downloaded, from
/// images.launchbox-app.com.
/// </summary>
public sealed partial class LaunchBoxIndex
{
    public const string MetadataUrl = "https://gamesdb.launchbox-app.com/Metadata.zip";
    public const string ImageHost = "images.launchbox-app.com";
    private const long MaxArchiveBytes = 512L * 1024 * 1024;
    private const long MaxXmlBytes = 4L * 1024 * 1024 * 1024;
    private readonly string _folder;
    private readonly string _path;

    public LaunchBoxIndex(string dataDirectory)
    {
        _folder = Path.Combine(dataDirectory, "cache", "launchbox");
        _path = Path.Combine(_folder, "launchbox.db");
    }

    public bool Available => File.Exists(_path);

    private string Connection(string path, SqliteOpenMode mode = SqliteOpenMode.ReadOnly) =>
        new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false }.ToString();

    public LaunchBoxSummary? Summary()
    {
        if (!Available)
            return null;
        using var connection = new SqliteConnection(Connection(_path));
        connection.Open();
        using var command = new SqliteCommand("SELECT games, images, built FROM summary;", connection);
        using var reader = command.ExecuteReader();
        return reader.Read() ? new LaunchBoxSummary(reader.GetInt64(0), reader.GetInt64(1), DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(2))) : null;
    }

    /// <summary>Downloads the dump and indexes it; the previous copy keeps working until the new one is ready.</summary>
    public async Task UpdateAsync(HttpClient client, IProgress<LaunchBoxProgress>? progress = null, CancellationToken cancellation = default)
    {
        Directory.CreateDirectory(_folder);
        string archive = Path.Combine(_folder, "Metadata.zip.part");
        try
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, MetadataUrl))
            {
                request.Headers.UserAgent.ParseAdd(ArtworkProviders.UserAgent);
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
                ArtworkProviders.ThrowForStatus(response);
                long total = response.Content.Headers.ContentLength ?? 0;
                if (total > MaxArchiveBytes)
                    throw new InvalidDataException("The LaunchBox database is larger than expected.");
                await using var input = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
                await using var output = File.Create(archive);
                byte[] buffer = new byte[1 << 16];
                long done = 0;
                int read;
                while ((read = await input.ReadAsync(buffer, cancellation).ConfigureAwait(false)) > 0)
                {
                    done += read;
                    if (done > MaxArchiveBytes)
                        throw new InvalidDataException("The LaunchBox database is larger than expected.");
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellation).ConfigureAwait(false);
                    progress?.Report(new(LaunchBoxStep.Downloading, done, total));
                }
            }
            await Task.Run(() => Build(archive, progress, cancellation), cancellation).ConfigureAwait(false);
        }
        finally
        {
            File.Delete(archive);
        }
    }

    /// <summary>Indexes a downloaded Metadata.zip: games, their other names and the images the launcher can use.</summary>
    public void Build(string archive, IProgress<LaunchBoxProgress>? progress = null, CancellationToken cancellation = default)
    {
        Directory.CreateDirectory(_folder);
        string building = _path + ".new";
        File.Delete(building);
        using (var zip = ZipFile.OpenRead(archive))
        {
            var entry = zip.GetEntry("Metadata.xml") ?? throw new InvalidDataException("Metadata.xml is missing.");
            if (entry.Length > MaxXmlBytes)
                throw new InvalidDataException("Metadata.xml is larger than expected.");
            using var connection = new SqliteConnection(Connection(building, SqliteOpenMode.ReadWriteCreate));
            connection.Open();
            using (var schema = new SqliteCommand("""
                PRAGMA journal_mode=OFF; PRAGMA synchronous=OFF;
                CREATE TABLE games(id INTEGER PRIMARY KEY, name TEXT NOT NULL, platform TEXT NOT NULL);
                CREATE TABLE names(norm TEXT NOT NULL, game_id INTEGER NOT NULL);
                CREATE TABLE images(game_id INTEGER NOT NULL, file TEXT NOT NULL, type INTEGER NOT NULL, region TEXT NOT NULL);
                CREATE TABLE summary(games INTEGER NOT NULL, images INTEGER NOT NULL, built INTEGER NOT NULL);
                """, connection))
                schema.ExecuteNonQuery();
            using var transaction = connection.BeginTransaction();
            using var game = new SqliteCommand("INSERT OR REPLACE INTO games(id, name, platform) VALUES($id, $name, $platform);", connection, transaction);
            var gameId = game.Parameters.Add("$id", SqliteType.Integer);
            var gameName = game.Parameters.Add("$name", SqliteType.Text);
            var gamePlatform = game.Parameters.Add("$platform", SqliteType.Text);
            using var name = new SqliteCommand("INSERT INTO names(norm, game_id) VALUES($norm, $id);", connection, transaction);
            var nameNorm = name.Parameters.Add("$norm", SqliteType.Text);
            var nameId = name.Parameters.Add("$id", SqliteType.Integer);
            using var image = new SqliteCommand("INSERT INTO images(game_id, file, type, region) VALUES($id, $file, $type, $region);", connection, transaction);
            var imageId = image.Parameters.Add("$id", SqliteType.Integer);
            var imageFile = image.Parameters.Add("$file", SqliteType.Text);
            var imageType = image.Parameters.Add("$type", SqliteType.Integer);
            var imageRegion = image.Parameters.Add("$region", SqliteType.Text);
            long games = 0, images = 0;

            using (var stream = new CountingStream(entry.Open()))
            using (var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreWhitespace = true, IgnoreComments = true
            }))
            {
                var fields = new Dictionary<string, string>(StringComparer.Ordinal);
                // Skip() already moves to the next node, so the loop reads only when nothing else advanced.
                bool advanced = false;
                while (advanced || reader.Read())
                {
                    advanced = false;
                    if (reader.NodeType != XmlNodeType.Element || reader.Depth != 1)
                        continue;
                    string element = reader.LocalName;
                    if (element is not ("Game" or "GameAlternateName" or "GameImage"))
                    {
                        reader.Skip();
                        advanced = !reader.EOF;
                        continue;
                    }
                    fields.Clear();
                    using (var item = reader.ReadSubtree())
                    {
                        item.Read();
                        item.Read();
                        while (!item.EOF)
                        {
                            if (item.NodeType == XmlNodeType.Element && item.Depth == 1)
                                fields[item.LocalName] = item.ReadElementContentAsString();
                            else
                                item.Read();
                        }
                    }
                    if (!long.TryParse(fields.GetValueOrDefault("DatabaseID"), NumberStyles.None, CultureInfo.InvariantCulture, out long id))
                        continue;
                    switch (element)
                    {
                        case "Game" when fields.GetValueOrDefault("Name") is { Length: > 0 } title:
                            gameId.Value = id;
                            gameName.Value = title;
                            gamePlatform.Value = fields.GetValueOrDefault("Platform") ?? "";
                            game.ExecuteNonQuery();
                            AddName(Fold(title));
                            if (++games % 2000 == 0)
                            {
                                cancellation.ThrowIfCancellationRequested();
                                progress?.Report(new(LaunchBoxStep.Indexing, stream.Consumed, entry.Length));
                            }
                            break;
                        case "GameAlternateName" when fields.GetValueOrDefault("AlternateName") is { Length: > 0 } other:
                            AddName(Fold(other));
                            break;
                        case "GameImage":
                            string file = fields.GetValueOrDefault("FileName") ?? "";
                            if (TypeCode(fields.GetValueOrDefault("Type") ?? "") is not { } code || !SafeFile().IsMatch(file))
                                break;
                            imageId.Value = id;
                            imageFile.Value = file;
                            imageType.Value = code;
                            imageRegion.Value = fields.GetValueOrDefault("Region") ?? "";
                            image.ExecuteNonQuery();
                            images++;
                            break;
                    }

                    void AddName(string norm)
                    {
                        if (norm.Length == 0)
                            return;
                        nameNorm.Value = norm;
                        nameId.Value = id;
                        name.ExecuteNonQuery();
                    }
                }
            }
            using (var finish = new SqliteCommand("""
                CREATE INDEX names_norm ON names(norm);
                CREATE INDEX images_game ON images(game_id);
                INSERT INTO summary(games, images, built) VALUES($games, $images, $built);
                """, connection, transaction))
            {
                finish.Parameters.AddWithValue("$games", games);
                finish.Parameters.AddWithValue("$images", images);
                finish.Parameters.AddWithValue("$built", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                finish.ExecuteNonQuery();
            }
            transaction.Commit();
            if (games == 0)
                throw new InvalidDataException("Metadata.xml has no games.");
        }
        File.Move(building, _path, overwrite: true);
        progress?.Report(new(LaunchBoxStep.Ready, 1, 1));
    }

    // ---- Image types: each one the launcher uses becomes a resource kind and a variant ----

    private static readonly (string Type, ResourceKind Kind, ArtworkVariant Variant)[] Types =
    [
        ("Box - Front", ResourceKind.FrontCover, ArtworkVariant.Scan),
        ("Box - Front - Reconstructed", ResourceKind.FrontCover, ArtworkVariant.Reconstructed),
        ("Fanart - Box - Front", ResourceKind.FrontCover, ArtworkVariant.FanArt),
        ("Box - Back", ResourceKind.BackCover, ArtworkVariant.Scan),
        ("Box - Back - Reconstructed", ResourceKind.BackCover, ArtworkVariant.Reconstructed),
        ("Fanart - Box - Back", ResourceKind.BackCover, ArtworkVariant.FanArt),
        ("Box - Spine", ResourceKind.Spine, ArtworkVariant.Scan),
        ("Box - Full", ResourceKind.FullCover, ArtworkVariant.Scan),
        ("Disc", ResourceKind.Disc, ArtworkVariant.Scan),
        ("Fanart - Disc", ResourceKind.Disc, ArtworkVariant.FanArt),
        ("Cart - Front", ResourceKind.Disc, ArtworkVariant.Scan),
        ("Fanart - Cart - Front", ResourceKind.Disc, ArtworkVariant.FanArt),
        ("Clear Logo", ResourceKind.Logo, ArtworkVariant.Official),
        ("Fanart - Background", ResourceKind.Background, ArtworkVariant.FanArt),
        ("Screenshot - Gameplay", ResourceKind.Screenshot, ArtworkVariant.Scan),
        ("Screenshot - Game Title", ResourceKind.Screenshot, ArtworkVariant.Scan),
        ("Icon", ResourceKind.Icon, ArtworkVariant.Official),
        ("Square", ResourceKind.Icon, ArtworkVariant.FanArt),
        ("Steam Banner", ResourceKind.Card, ArtworkVariant.Official),
        ("Banner", ResourceKind.Card, ArtworkVariant.FanArt)
    ];

    private static int? TypeCode(string type)
    {
        int index = Array.FindIndex(Types, item => item.Type.Equals(type, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? null : index;
    }

    public static bool Supports(ResourceKind kind) => Types.Any(item => item.Kind == kind);

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._\-]{0,120}\.(png|jpg|jpeg|webp|gif)$", RegexOptions.IgnoreCase)]
    private static partial Regex SafeFile();

    // ---- Search ----

    private sealed record Match(long Id, string Name, string Platform, int Score);

    /// <summary>The games whose name (or another name) is the title, the shown platform first, then the real one.</summary>
    private List<Match> Games(SqliteConnection connection, ArtworkQuery query)
    {
        var found = new List<Match>();
        foreach (string norm in Candidates(query.Title))
        {
            using var command = new SqliteCommand("""
                SELECT DISTINCT g.id, g.name, g.platform FROM names n JOIN games g ON g.id=n.game_id WHERE n.norm=$norm LIMIT 200;
                """, connection);
            command.Parameters.AddWithValue("$norm", norm);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                string platform = reader.GetString(2);
                int score = PlatformMatches(platform, query.Platform) ? 3 : PlatformMatches(platform, query.OtherPlatform) ? 2 : 0;
                found.Add(new Match(reader.GetInt64(0), reader.GetString(1), platform, score));
            }
            if (found.Count > 0)
                break;
        }
        if (found.Count == 0)
            found = Similar(connection, query);
        int best = found.Count == 0 ? 0 : found.Max(item => item.Score);
        return [.. found.Where(item => item.Score == best).OrderByDescending(item => item.Score).Take(best > 0 ? 6 : 3)];
    }

    /// <summary>
    /// When no name is the title, the names that share its most telling word and are the same game written otherwise
    /// (<see cref="GameTitleMatch"/>), the closest first.
    /// </summary>
    private static List<Match> Similar(SqliteConnection connection, ArtworkQuery query)
    {
        var words = GameTitleMatch.Words(query.Title).Where(word => word.Length >= 3 && !char.IsDigit(word[0])).OrderByDescending(word => word.Length).ToArray();
        if (words.Length == 0)
            return [];
        var scored = new Dictionary<long, (Match Game, int Similarity)>();
        using var command = new SqliteCommand("""
            SELECT g.id, g.name, g.platform, n.norm FROM names n JOIN games g ON g.id=n.game_id WHERE n.norm LIKE $word LIMIT 4000;
            """, connection);
        command.Parameters.AddWithValue("$word", "%" + words[0] + "%");
        using (var reader = command.ExecuteReader())
            while (reader.Read())
            {
                int similarity = Math.Max(GameTitleMatch.Score(query.Title, reader.GetString(1)), GameTitleMatch.Score(query.Title, reader.GetString(3)));
                if (similarity < 60)
                    continue;
                long id = reader.GetInt64(0);
                string platform = reader.GetString(2);
                int score = PlatformMatches(platform, query.Platform) ? 3 : PlatformMatches(platform, query.OtherPlatform) ? 2 : 0;
                if (!scored.TryGetValue(id, out var known) || known.Similarity < similarity)
                    scored[id] = (new Match(id, reader.GetString(1), platform, score), similarity);
            }
        if (scored.Count == 0)
            return [];
        // Only the closest names: a better-written match is never mixed with weaker ones.
        int top = scored.Values.Max(item => item.Similarity);
        return [.. scored.Values.Where(item => item.Similarity >= top - 3).OrderByDescending(item => item.Similarity).Select(item => item.Game)];
    }

    private static IEnumerable<string> Candidates(string title)
    {
        string clean = Brackets().Replace(title, " ");
        string full = Fold(clean);
        if (full.Length > 0)
            yield return full;
        // Without the subtitle: «Hades: Battle Out of Hell» → «hades».
        int cut = clean.IndexOfAny([':', '–', '—']);
        if (cut > 0 && Fold(clean[..cut]) is { Length: > 0 } shorter && shorter != full)
            yield return shorter;
    }

    /// <summary>The images of one resource kind, the best match first.</summary>
    public IReadOnlyList<ArtworkCandidate> Find(ArtworkQuery query, ArtworkRequest request)
    {
        if (!Available || request.Kind is not { } kind || !Supports(kind))
            return [];
        using var connection = new SqliteConnection(Connection(_path));
        connection.Open();
        var games = Games(connection, query);
        var results = new List<(ArtworkCandidate Candidate, int Score)>();
        foreach (var game in games)
            foreach (var (file, type, region) in Images(connection, game.Id))
            {
                var (_, itemKind, variant) = Types[type];
                if (itemKind != kind)
                    continue;
                int score = game.Score * 100 + (RegionMatches(region, query.Region) ? 30 : 0) + variant switch
                {
                    ArtworkVariant.Scan => 12, ArtworkVariant.Official => 10, ArtworkVariant.Reconstructed => 8, _ => 2
                };
                results.Add((Candidate(game, file, region, variant), score));
            }
        return [.. results.OrderByDescending(item => item.Score).Select(item => item.Candidate).Take(400)];
    }

    /// <summary>The editions of the game with several pieces from one region: front, back, spine and discs.</summary>
    public IReadOnlyList<ArtworkSet> Sets(ArtworkQuery query, int discs = 1)
    {
        if (!Available)
            return [];
        using var connection = new SqliteConnection(Connection(_path));
        connection.Open();
        var sets = new List<(ArtworkSet Set, int Score)>();
        foreach (var game in Games(connection, query))
        {
            var images = Images(connection, game.Id).Select(item => (item.File, Info: Types[item.Type], item.Region)).ToArray();
            foreach (var region in images.GroupBy(item => item.Region, StringComparer.OrdinalIgnoreCase))
            {
                var pieces = new List<(ResourceKind, int, ArtworkCandidate)>();
                foreach (var kind in new[] { ResourceKind.FrontCover, ResourceKind.BackCover, ResourceKind.Spine })
                {
                    var best = region.Where(item => item.Info.Kind == kind).OrderBy(item => item.Info.Variant == ArtworkVariant.Scan ? 0
                        : item.Info.Variant == ArtworkVariant.Reconstructed ? 1 : 2).FirstOrDefault();
                    if (best.File is not null)
                        pieces.Add((kind, 0, Candidate(game, best.File, best.Region, best.Info.Variant)));
                }
                int slot = 0;
                foreach (var disc in region.Where(item => item.Info.Kind == ResourceKind.Disc && item.Info.Variant == ArtworkVariant.Scan)
                    .Take(Math.Clamp(discs, 1, ResourceStore.MaxDiscs)))
                    pieces.Add((ResourceKind.Disc, slot++, Candidate(game, disc.File, disc.Region, disc.Info.Variant)));
                if (pieces.Select(piece => piece.Item1).Distinct().Count() < 2)
                    continue;
                int score = game.Score * 100 + (RegionMatches(region.Key, query.Region) ? 30 : 0) + pieces.Count;
                sets.Add((new ArtworkSet("launchbox", region.Key, game.Platform, pieces), score));
            }
        }
        return [.. sets.OrderByDescending(item => item.Score).Select(item => item.Set).Take(12)];
    }

    private static IEnumerable<(string File, int Type, string Region)> Images(SqliteConnection connection, long game)
    {
        using var command = new SqliteCommand("SELECT file, type, region FROM images WHERE game_id=$id ORDER BY rowid;", connection);
        command.Parameters.AddWithValue("$id", game);
        using var reader = command.ExecuteReader();
        var list = new List<(string, int, string)>();
        while (reader.Read())
        {
            int type = reader.GetInt32(1);
            if (type >= 0 && type < Types.Length)
                list.Add((reader.GetString(0), type, reader.GetString(2)));
        }
        return list;
    }

    private static ArtworkCandidate Candidate(Match game, string file, string region, ArtworkVariant variant)
    {
        var image = new Uri($"https://{ImageHost}/{file}");
        return new ArtworkCandidate("launchbox", $"{game.Name} · {game.Platform}", image, image, 0, 0,
            "LaunchBox Games Database: derechos de sus titulares · rights of their owners",
            new Uri($"https://gamesdb.launchbox-app.com/games/dbid/{game.Id.ToString(CultureInfo.InvariantCulture)}"))
        {
            Region = region,
            Variant = variant
        };
    }

    // ---- Names, platforms and regions ----

    [GeneratedRegex(@"\([^)]*\)|\[[^\]]*\]")]
    private static partial Regex Brackets();

    /// <summary>A name without case, accents or punctuation, so «Pokémon: Red» and «pokemon red» meet.</summary>
    public static string Fold(string text)
    {
        var builder = new StringBuilder(text.Length);
        bool space = true;
        foreach (char raw in text.Replace("&", " and ").Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(raw) == UnicodeCategory.NonSpacingMark)
                continue;
            char letter = char.ToLowerInvariant(raw);
            if (char.IsLetterOrDigit(letter))
            {
                builder.Append(letter);
                space = false;
            }
            else if (!space && letter != '\'' && letter != '’')
            {
                builder.Append(' ');
                space = true;
            }
        }
        string folded = builder.ToString().Trim();
        return folded.StartsWith("the ", StringComparison.Ordinal) ? folded[4..] : folded;
    }

    /// <summary>«Sony Playstation 2» is «PlayStation 2»; «Nintendo GameCube» is «GameCube»; «Microsoft Xbox 360» is «Xbox 360».</summary>
    public static bool PlatformMatches(string launchBox, string platform)
    {
        if (platform.Length == 0)
            return false;
        string theirs = Fold(launchBox), ours = Fold(platform.Replace("|", " "));
        if (ours is "pc" or "windows pc")
            ours = "windows";
        return ours.Length > 0 && (theirs == ours || theirs.EndsWith(" " + ours, StringComparison.Ordinal));
    }

    public static bool RegionMatches(string launchBox, string preferred) => preferred.ToUpperInvariant() switch
    {
        "USA" or "NTSC-U" => launchBox is "North America" or "United States" or "Canada",
        "EUROPE" or "PAL" => launchBox is "Europe" or "United Kingdom" or "Germany" or "Spain" or "France" or "Italy"
            or "The Netherlands" or "Sweden" or "Australia",
        "JAPAN" or "NTSC-J" => launchBox == "Japan",
        _ => false
    };
}

/// <summary>LaunchBox in the common provider list: its search runs on the local copy (see <see cref="LaunchBoxIndex"/>).</summary>
internal sealed class LaunchBoxProvider : IArtworkProvider
{
    public string Id => "launchbox";
    public string Name => "LaunchBox Games Database";
    public ProviderAccess Access => ProviderAccess.LocalBase;
    public bool Pages => true;
    public bool Supports(ArtworkRequest request) => request.Kind is { } kind && LaunchBoxIndex.Supports(kind);
    public bool Serves(Uri image) => ArtworkProviders.HostIs(image, LaunchBoxIndex.ImageHost);

    public Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation) =>
        throw new NotSupportedException("LaunchBox is searched through its local copy.");
}

/// <summary>
/// Bing image search (D-R7-07): the public results page, read with the launcher's own name and no disguise, by the
/// user's express decision for personal use although Bing's terms do not allow it. One request per search, no retries:
/// a block or a captcha stops it. Images come from anywhere on the web, so only public HTTPS hosts are accepted.
/// </summary>
internal sealed partial class BingImagesProvider : IArtworkProvider
{
    public string Id => "bing";
    public string Name => "Bing Imágenes";
    public ProviderAccess Access => ProviderAccess.Open;
    public bool Pages => true;
    public bool Supports(ArtworkRequest request) => request.Kind is { } kind ? kind is not (ResourceKind.Music or ResourceKind.Manual) : request.Music is not null;

    public bool Serves(Uri image)
    {
        if (image.Scheme != Uri.UriSchemeHttps || !image.IsDefaultPort || image.UserInfo.Length > 0 || image.HostNameType != UriHostNameType.Dns)
            return false;
        string host = image.IdnHost.ToLowerInvariant();
        return host.Contains('.') && !host.EndsWith(".local", StringComparison.Ordinal) && !host.EndsWith(".internal", StringComparison.Ordinal)
            && !host.EndsWith(".lan", StringComparison.Ordinal) && host != "localhost";
    }

    public static string Terms(ArtworkQuery query, ArtworkRequest request)
    {
        string part = request.Music switch
        {
            MusicArt.Cover => "soundtrack album cover",
            MusicArt.Back => "soundtrack album back cover",
            _ => query.Part
        };
        return string.Join(' ', new[] { query.Title, query.Artist, query.Platform, part }.Where(text => !string.IsNullOrWhiteSpace(text)));
    }

    public async Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation)
    {
        // A card is a wide banner: Bing's own shape filter narrows the page to wide pictures.
        string shape = query.Animated ? "&qft=" + Uri.EscapeDataString("+filterui:photo-animatedgif")
            : request.Kind == ResourceKind.Card ? "&qft=" + Uri.EscapeDataString("+filterui:aspect-wide") : "";
        // Later pages continue the same results: Bing shows about 35 images a page.
        string first = query.Page > 0 ? "&first=" + (query.Page * 35 + 1).ToString(CultureInfo.InvariantCulture) : "";
        string url = "https://www.bing.com/images/search?form=HDRSC2&q=" + Uri.EscapeDataString(Terms(query, request)) + shape + first;
        using var message = new HttpRequestMessage(HttpMethod.Get, url);
        message.Headers.UserAgent.ParseAdd(ArtworkProviders.UserAgent);
        using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
        ArtworkProviders.ThrowForStatus(response);
        await response.Content.LoadIntoBufferAsync(8 * 1024 * 1024, cancellation).ConfigureAwait(false);
        string html = await response.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false);
        return Parse(html);
    }

    /// <summary>The results of a Bing images page: each «iusc» link carries its image, thumbnail, page and title.</summary>
    public static IReadOnlyList<ArtworkCandidate> Parse(string html)
    {
        var candidates = new List<ArtworkCandidate>();
        var matches = Metadata().Matches(html);
        for (int index = 0; index < matches.Count; index++)
        {
            var match = matches[index];
            try
            {
                using var json = JsonDocument.Parse(WebUtility.HtmlDecode(match.Groups[1].Value));
                var root = json.RootElement;
                if (ArtworkProviders.Https(ArtworkProviders.Text(root, "murl")) is not { } image)
                    continue;
                var thumbnail = ArtworkProviders.Https(ArtworkProviders.Text(root, "turl")) ?? image;
                var page = ArtworkProviders.Https(ArtworkProviders.Text(root, "purl"));
                string title = WebUtility.HtmlDecode(ArtworkProviders.Text(root, "t"));
                // The thumbnail that follows keeps the picture's shape: its size tells a spine or a banner apart.
                int end = index + 1 < matches.Count ? matches[index + 1].Index : Math.Min(html.Length, match.Index + match.Length + 4000);
                float shape = 0;
                if (Thumbnail().Match(html, match.Index + match.Length, end - match.Index - match.Length) is { Success: true } tag
                    && Size("width").Match(tag.Value) is { Success: true } width && Size("height").Match(tag.Value) is { Success: true } height
                    && int.TryParse(width.Groups[1].Value, out int wide) && int.TryParse(height.Groups[1].Value, out int tall) && wide > 0 && tall > 0)
                    shape = wide / (float)tall;
                candidates.Add(new ArtworkCandidate("bing", title.Length > 0 ? title : image.Host, thumbnail, image, 0, 0,
                    "Web: derechos de sus titulares · rights of their owners", page)
                { Variant = ArtworkVariant.Web, Region = page?.Host ?? image.Host, Shape = shape });
            }
            catch (JsonException) { }
            if (candidates.Count >= 40)
                break;
        }
        // A page without results that asks to prove a person is there: Bing blocked the search. Stop, do not retry.
        if (candidates.Count == 0 && (html.Contains("captcha", StringComparison.OrdinalIgnoreCase)
            || html.Contains("/challenge", StringComparison.OrdinalIgnoreCase)))
            throw new MetadataThrottledException(TimeSpan.FromMinutes(30));
        return candidates;
    }

    [GeneratedRegex("""\sm="(\{[^"]*?murl[^"]*\})"[^>]*""")]
    private static partial Regex Metadata();

    [GeneratedRegex("""<img\b[^>]*\bclass="mimg[^"]*"[^>]*>""")]
    private static partial Regex Thumbnail();

    private static Regex Size(string attribute) => attribute == "width" ? Width() : Height();

    [GeneratedRegex("""\bwidth="?(\d+)""")]
    private static partial Regex Width();

    [GeneratedRegex("""\bheight="?(\d+)""")]
    private static partial Regex Height();
}

/// <summary>A read-only stream that counts what was read, for the progress of a stream that cannot seek.</summary>
internal sealed class CountingStream(Stream inner) : Stream
{
    public long Consumed { get; private set; }
    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => Consumed; set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count)
    {
        int read = inner.Read(buffer, offset, count);
        Consumed += read;
        return read;
    }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            inner.Dispose();
        base.Dispose(disposing);
    }
}
