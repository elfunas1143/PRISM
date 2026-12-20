using System.Diagnostics;
using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private static readonly string[] CartridgePlatforms =
        ["nintendo", "game boy", "gameboy", "nes", "snes", "n64", "gba", "famicom", "mega drive", "genesis", "master system", "switch", "3ds", "ds", "atari", "neo geo"];

    /// <summary>The games a random game widget chooses between: its filter, from the whole library (2026-12-20).</summary>
    internal static IReadOnlyList<GameEntry> RandomPool(IReadOnlyList<GameEntry> games, GridWidgetLook? look, Func<long, bool> played)
    {
        look ??= new GridWidgetLook();
        string platform = look.Text("platform");
        return look.Choice("filter", 0, 4) switch
        {
            1 => [.. games.Where(game => game.Personal.Status == GameStatus.Pending)],
            2 => [.. games.Where(game => game.Personal.Favorite)],
            3 => [.. games.Where(game => !played(game.Id))],
            4 when platform.Length > 0 => [.. games.Where(game => game.Platform.Equals(platform, StringComparison.OrdinalIgnoreCase))],
            _ => games
        };
    }

    /// <summary>
    /// Gives a last game, random game, image, application or music widget its designed face (2026-12-20): the data each
    /// design needs, and the pictures as they load.
    /// </summary>
    private void BindWidgetDesign(GridTile tile, GridWidget widget, LauncherProfile profile)
    {
        if (!GridWidgetLook.Supports(widget.Kind))
            return;
        int item = tile.Item;
        bool Current() => IsInstanceValid(tile) && tile.Item == item && tile.WidgetId == widget.Id;
        var look = widget.Look ?? new GridWidgetLook();
        var data = new GridWidgetData();
        void Art(long game, ResourceKind[] kinds, int limit, Action<Texture2D> set) =>
            RequestGameArt(profile, game, kinds, limit, (texture, _) =>
            {
                if (!Current() || texture is null)
                    return;
                set(texture);
                tile.Refresh();
            });
        switch (widget.Kind)
        {
            case GridWidgetKind.LastGame:
            {
                var history = _database.Sessions.History(profile.Id, limit: 30, libraryOnly: true);
                var last = history.FirstOrDefault();
                if (last is null)
                    break;
                var library = _database.Library.ListAll(profile.Id);
                var game = library.FirstOrDefault(entry => entry.Id == last.GameId);
                data.Title = last.Title;
                data.Platform = last.Platform;
                data.LastPlayed = last.LaunchedAt;
                data.LastSession = last.Duration;
                data.Tint = PlaceholderColors(last.Title).Item2;
                data.Cartridge = CartridgePlatforms.Any(name => last.Platform.Contains(name, StringComparison.OrdinalIgnoreCase));
                if (game is not null)
                {
                    data.Status = game.Personal.Status;
                    data.Rating = game.Personal.Rating;
                    data.Favorite = game.Personal.Favorite;
                    data.Rank = library.OrderBy(entry => entry.Title, StringComparer.CurrentCultureIgnoreCase).ToList().IndexOf(game) + 1;
                }
                var own = _database.Sessions.History(profile.Id, last.GameId, limit: 2000);
                data.Sessions = own.Count;
                data.Total = TimeSpan.FromTicks(own.Sum(session => session.Duration?.Ticks ?? 0));
                var monday = DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7));
                foreach (var session in own.Where(session => session.LaunchedAt.LocalDateTime >= monday))
                    data.Week[Math.Clamp((session.LaunchedAt.LocalDateTime.Date - monday).Days, 0, 6)] += (float)(session.Duration?.TotalHours ?? 0.1);
                Art(last.GameId, [ResourceKind.Background, ResourceKind.Card, ResourceKind.Screenshot], 768, texture => data.Art = texture);
                switch (look.Style)
                {
                    case 1 or 2 or 4 or 8:
                        Art(last.GameId, [ResourceKind.FrontCover, ResourceKind.Card], 512, texture => data.Cover = texture);
                        if (look.Style == 1 || look.Style == 8)
                            Art(last.GameId, [ResourceKind.Spine], 256, texture => data.Spine = texture);
                        if (look.Style == 2)
                            Art(last.GameId, [ResourceKind.Disc], 512, texture => data.Disc = texture);
                        break;
                    case 5:
                        Art(last.GameId, [ResourceKind.Screenshot], 768, texture => data.Screenshot = texture);
                        break;
                    case 7:
                        Art(last.GameId, [ResourceKind.Icon, ResourceKind.FrontCover], 256, texture => data.Icon = texture);
                        break;
                }
                if (look.Style is 0 or 6)
                    Art(last.GameId, [ResourceKind.Logo], 512, texture => data.Logo = texture);
                if (look.Style == 4)
                {
                    var recent = history.DistinctBy(session => session.GameId).Take(3).ToList();
                    for (int index = 0; index < recent.Count; index++)
                    {
                        int at = index;
                        data.Recent.Add((recent[index].Title, null));
                        Art(recent[index].GameId, [ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Background], 384,
                            texture => data.Recent[at] = (data.Recent[at].Title, texture));
                    }
                }
                break;
            }
            case GridWidgetKind.RandomGame:
            {
                var played = _database.Sessions.History(profile.Id, limit: 2000, libraryOnly: true).Select(session => session.GameId).ToHashSet();
                var pool = RandomPool(_database.Library.ListAll(profile.Id), look, played.Contains);
                data.Pool = pool.Count;
                data.Tint = RandomGameFill;
                data.Picture = () => tile.Picture;
                data.Rolling = () => tile.Shuffling;
                if (_randomPicks.TryGetValue(widget.Id, out long pickId) && pool.FirstOrDefault(game => game.Id == pickId) is { } pick)
                    data.Title = pick.Title;
                foreach (var game in pool.OrderBy(_ => Random.Shared.Next()).Take(look.Style is 0 or 5 ? 6 : 0))
                    Art(game.Id, RandomGameArt, 256, texture => data.Reel.Add(texture));
                break;
            }
            case GridWidgetKind.Image:
                data.Picture = () => tile.Picture;
                data.Gif = tile.Animated;
                break;
            case GridWidgetKind.App:
            {
                var app = widget.TargetId("app") is long appId ? _database.Apps.Get(appId) : null;
                data.Title = app?.Name ?? T("No disponible", "Unavailable");
                data.Icon = app is null ? null : AppIconTexture(app);
                data.Tint = PlaceholderColors(data.Title).Item2;
                if (app is not null)
                    data.Running = RunningCheck(app.Path);
                if (look.Style == 2)
                {
                    data.Group.Add((data.Title, data.Icon));
                    foreach (string key in new[] { "app2", "app3", "app4" })
                        if (long.TryParse(look.Text(key), out long other) && _database.Apps.Get(other) is { } more)
                            data.Group.Add((more.Name, AppIconTexture(more)));
                }
                break;
            }
            case GridWidgetKind.Music:
            {
                data.Tint = new Color("9d3fd0");
                long[] ids = MusicWidgetTracks(widget, profile.Id);
                var set = ids.ToHashSet();
                data.Title = tile.Lines.LastOrDefault() ?? "";
                data.Subtitle = tile.Lines.Length > 1 ? tile.Lines[0] : "";
                data.Playing = () => _music.Playing && _music.Track is { } track && set.Contains(track.Id);
                data.Progress = () => _music.Track is { } track && set.Contains(track.Id) && _music.LengthMs > 0
                    ? (float)(_music.PositionMs / (double)_music.LengthMs) : 0;
                data.Tracks = [.. ids.Take(6).Select(id => _database.Music.Track(id)?.Title ?? "").Where(title => title.Length > 0)];
                data.Picture = () => tile.Picture;
                data.Tint = PlaceholderColors(data.Title).Item2;
                break;
            }
        }
        if (widget.Kind == GridWidgetKind.LastGame && data.Title.Length == 0)
            data.Tint = new Color("7c6cf0");
        tile.SetDesign(new GridWidgetFace(widget.Kind, look, data, PlayCulture(), profile.Settings.Display.ReduceMotion));
    }

    /// <summary>Whether an application's program is running, checked at most every three seconds.</summary>
    private static Func<bool> RunningCheck(string path)
    {
        string name = System.IO.Path.GetFileNameWithoutExtension(path);
        long checkedAt = 0;
        bool running = false;
        return () =>
        {
            long now = System.Environment.TickCount64;
            if (name.Length == 0 || now - checkedAt < 3000)
                return running;
            checkedAt = now;
            try
            {
                var found = Process.GetProcessesByName(name);
                running = found.Length > 0;
                foreach (var process in found)
                    process.Dispose();
            }
            catch (InvalidOperationException)
            {
                running = false;
            }
            return running;
        };
    }
}
