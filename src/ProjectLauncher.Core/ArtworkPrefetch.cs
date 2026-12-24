using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>
/// «Descarga anticipada» (instrucción del usuario, 2026-12-24): in the background, looks for the images that the games of the
/// active profile lack, keeps the first result that fits and never replaces what a game already has. What was tried is
/// remembered: an image the user removes does not come back, and one that was not found is looked for again after two weeks.
/// </summary>
public sealed class ArtworkPrefetch
{
    /// <summary>What is looked for by itself, in this order. Manuals and music are large and many-sided: they are chosen by hand.</summary>
    public static readonly IReadOnlyList<ResourceKind> Kinds =
        [ResourceKind.FrontCover, ResourceKind.Background, ResourceKind.Logo, ResourceKind.Icon, ResourceKind.Card, ResourceKind.Disc, ResourceKind.BackCover, ResourceKind.Spine];

    private static readonly TimeSpan Again = TimeSpan.FromDays(14), Rebuild = TimeSpan.FromSeconds(30), Pause = TimeSpan.FromMinutes(2);
    private readonly LauncherDatabase _database;
    private readonly string _file;
    private readonly Queue<(long Game, ResourceKind Kind)> _queue = new();
    private Dictionary<string, long>? _tried;
    private DateTimeOffset _built, _pausedUntil;
    private long _profile;
    private int _pending;

    internal ArtworkPrefetch(LauncherDatabase database)
    {
        _database = database;
        _file = Path.Combine(Path.GetDirectoryName(database.FilePath)!, "artwork-prefetch.json");
    }

    /// <summary>How many images are still to be looked for.</summary>
    public int Pending => Volatile.Read(ref _pending);

    /// <summary>Looks for one image. Returns whether it stored one.</summary>
    public async Task<bool> RunNextAsync(HttpClient client, Func<GameEntry, bool>? skip = null, TimeProvider? clock = null,
        Func<ArtworkQuery, ArtworkRequest, Task<ArtworkSearchResult>>? search = null,
        Func<ArtworkCandidate, Task<(byte[] Bytes, string Extension)>>? fetch = null, CancellationToken cancellation = default)
    {
        var now = (clock ?? TimeProvider.System).GetUtcNow();
        if (_database.Profiles.GetActiveProfile() is not { } profile || profile.Settings.Resources.Mode != ResourceDownloadMode.Prefetch)
        {
            _queue.Clear();
            _built = default;
            Volatile.Write(ref _pending, 0);
            return false;
        }
        if (now < _pausedUntil)
            return false;
        if (profile.Id != _profile || now - _built >= Rebuild)
            Fill(profile, skip, now);
        while (_queue.TryDequeue(out var next))
        {
            Volatile.Write(ref _pending, _queue.Count);
            if (!profile.Settings.Resources.Allows(profile.Settings.Interfaces, next.Kind)
                || _database.Library.ListAll(profile.Id).FirstOrDefault(entry => entry.Id == next.Game) is not { } game
                || _database.Resources.List(game.Id).Any(resource => resource.Kind == next.Kind))
                continue;
            return await FindAsync(client, profile, game, next.Kind, now, search, fetch, cancellation).ConfigureAwait(false);
        }
        return false;
    }

    private void Fill(LauncherProfile profile, Func<GameEntry, bool>? skip, DateTimeOffset now)
    {
        (_profile, _built) = (profile.Id, now);
        _queue.Clear();
        var tried = Tried();
        var stored = Stored();
        var games = _database.Library.ListAll(profile.Id).Where(game => skip?.Invoke(game) != true).ToArray();
        // The covers of the whole library first, then the rest: the interfaces fill in as soon as possible.
        foreach (var kind in Kinds.Where(kind => profile.Settings.Resources.Allows(profile.Settings.Interfaces, kind)))
            foreach (var game in games)
            {
                // Steam's games already show the images of its own client on screen.
                if (game.Source == GameSource.Steam && ResourceCatalog.Group(kind) == ResourceGroup.Screen || stored.Contains((game.Id, kind)))
                    continue;
                if (tried.TryGetValue(Key(game, kind), out long until) && until > now.ToUnixTimeSeconds())
                    continue;
                _queue.Enqueue((game.Id, kind));
            }
        Volatile.Write(ref _pending, _queue.Count);
    }

    private async Task<bool> FindAsync(HttpClient client, LauncherProfile profile, GameEntry game, ResourceKind kind, DateTimeOffset now,
        Func<ArtworkQuery, ArtworkRequest, Task<ArtworkSearchResult>>? search, Func<ArtworkCandidate, Task<(byte[] Bytes, string Extension)>>? fetch, CancellationToken cancellation)
    {
        var request = ArtworkRequest.For(kind);
        var query = new ArtworkQuery(game.Title, _database.Shelves.DisplayPlatform(game.Id) ?? game.Platform, game.SteamAppId, Part: Part(kind));
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(60));
        try
        {
            var result = search is not null ? await search(query, request).ConfigureAwait(false)
                : await ArtworkProviders.SearchAsync(client, _database.Providers.Enabled(), query, request, _database.Credentials.Get, deadline.Token,
                    _database.LaunchBox, automatic: true).ConfigureAwait(false);
            float aspect = _database.PhysicalFormats.Assign(game) is var assigned && assigned.Format.Height > 0 ? assigned.Format.Width / assigned.Format.Height : 0;
            var fitting = result.Candidates.Where(candidate => Suits(kind, candidate, game.Title, aspect)).Take(3).ToArray();
            foreach (var candidate in fitting)
                try
                {
                    var (bytes, extension) = fetch is not null ? await fetch(candidate).ConfigureAwait(false)
                        : await ArtworkProviders.DownloadAsync(client, candidate, cancellation: deadline.Token).ConfigureAwait(false);
                    // The user may have chosen one, or switched profile or mode, while it arrived.
                    if (_database.Profiles.GetActiveProfile() is not { } active || active.Id != profile.Id || active.Settings.Resources.Mode != ResourceDownloadMode.Prefetch
                        || _database.Resources.List(game.Id).Any(resource => resource.Kind == kind))
                        return false;
                    string name = $"{candidate.Provider}-{Guid.NewGuid():N}"[..24] + extension;
                    using (var input = new MemoryStream(bytes))
                        _database.Resources.ImportAt(game.Id, kind, 0, name, input, origin: new ResourceOrigin(candidate.Provider, candidate.Image.AbsoluteUri, candidate.Title));
                    // Once stored it is never looked for again, even if the user removes it.
                    Remember(game, kind, long.MaxValue);
                    _database.Downloads.AddCompleted(profile.Id, new CompletedResourceDownload(Guid.NewGuid().ToString("N"), game.Id, game.Title, kind,
                        ArtworkProviders.Find(candidate.Provider)?.Name ?? candidate.Provider, bytes.Length, now));
                    return true;
                }
                catch (Exception error) when (error is HttpRequestException or InvalidDataException or ArgumentException or MetadataThrottledException) { }
            // Without an answer from anyone (no connection, a limit reached) nothing is known: it waits and tries again.
            bool answered = result.Outcomes.Any(outcome => outcome.Kind is ProviderOutcomeKind.Found or ProviderOutcomeKind.Empty or ProviderOutcomeKind.NoImages);
            if (answered)
                Remember(game, kind, now.Add(Again).ToUnixTimeSeconds());
            else
                _pausedUntil = now + Pause;
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            _pausedUntil = now + Pause;
        }
        return false;
    }

    /// <summary>
    /// Whether a result can be used without anyone looking at it: the shape of the part and, for the sources that only match
    /// words (the web, Commons), every word of the game's name in its title.
    /// </summary>
    public static bool Suits(ResourceKind kind, ArtworkCandidate candidate, string title, float coverAspect)
    {
        if (candidate.Whole || candidate.Document)
            return false;
        bool loose = candidate.Provider is "bing" or "commons";
        float aspect = candidate.Aspect;
        // A web result of a spine is too often the whole box.
        if (loose && (kind is ResourceKind.Spine or ResourceKind.Icon || aspect <= 0))
            return false;
        if (aspect > 0 && !(kind switch
            {
                ResourceKind.FrontCover or ResourceKind.BackCover => coverAspect <= 0 || Math.Abs(aspect / coverAspect - 1) <= 0.14f,
                ResourceKind.Disc => candidate.Provider != "bing" && aspect is > 0.4f and < 1.6f || aspect is >= 0.92f and <= 1.08f,
                ResourceKind.Background => aspect is >= 1.45f and <= 2.5f,
                ResourceKind.Card => aspect is >= 1.7f and <= 2.75f,
                ResourceKind.Icon => aspect is >= 0.9f and <= 1.1f,
                ResourceKind.Spine => aspect <= 0.3f,
                _ => true
            }))
            return false;
        return !loose || Words(title).All(Words(candidate.Title).Contains);
    }

    private static HashSet<string> Words(string text) =>
        [.. System.Text.RegularExpressions.Regex.Split(text.ToLowerInvariant(), @"[^\p{L}\p{N}]+").Where(word => word.Length > 0)];

    private static string Part(ResourceKind kind) => kind switch
    {
        ResourceKind.FrontCover => "front cover", ResourceKind.BackCover => "back cover", ResourceKind.Disc => "disc", ResourceKind.Spine => "spine",
        ResourceKind.Logo => "logo", ResourceKind.Background => "wallpaper", ResourceKind.Icon => "icon", _ => "banner"
    };

    private HashSet<(long, ResourceKind)> Stored()
    {
        var found = new HashSet<(long, ResourceKind)>();
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT DISTINCT game_id, kind FROM game_media;", connection);
        using var reader = command.ExecuteReader();
        while (reader.Read())
            found.Add((reader.GetInt64(0), (ResourceKind)reader.GetInt32(1)));
        return found;
    }

    // With the title: a corrected one is searched again, and a number reused by another game starts afresh.
    private static string Key(GameEntry game, ResourceKind kind) => $"{game.Id}:{(int)kind}:{game.Title}";

    private Dictionary<string, long> Tried()
    {
        if (_tried is not null)
            return _tried;
        try
        {
            if (File.Exists(_file))
                _tried = JsonSerializer.Deserialize<Dictionary<string, long>>(File.ReadAllText(_file));
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException) { }
        return _tried ??= [];
    }

    private void Remember(GameEntry game, ResourceKind kind, long until)
    {
        var tried = Tried();
        tried[Key(game, kind)] = until;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            string next = _file + ".new";
            File.WriteAllText(next, JsonSerializer.Serialize(tried));
            File.Move(next, _file, true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }
}
