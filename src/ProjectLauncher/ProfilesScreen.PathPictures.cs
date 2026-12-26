using Godot;
using ProjectLauncher.Core;
using System.Globalization;
using System.Text;

/// <summary>
/// The way of the controller through every page of the interfaces after a console («console-paths-1» to «-5»): it walks them
/// with real presses, the pad and the arrows by turns, and writes where each direction leads. tools/paths.py reads it.
/// </summary>
public partial class ProfilesScreen
{
    private async Task PathPictures(LauncherProfile profile, Dictionary<string, long> ids, string generated, string set, string output, Func<double, Task> wait)
    {
        LauncherInterface[][] groups =
        [
[LauncherInterface.Wii], [LauncherInterface.Spiral], [LauncherInterface.Cube, LauncherInterface.Spectrum], [LauncherInterface.Ship, LauncherInterface.Towers], [LauncherInterface.Bubbles, LauncherInterface.Plaza]
        ];
        _walkingPaths = true;
        Engine.MaxFps = 0;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        string trailer = Path.Combine(generated, "paths-trailer.avi");
        SyntheticVideo.WriteAvi(trailer, 160, 90, 12, 900, audio: false);
        foreach (string key in new[] { "ps2-05", "switch-01", "switch-02", "gamecube-01", "gamecube-02", "ps5-01", "n64-01" })
            _database.Videos.AddLocal(ids[key], trailer, VideoKind.Trailer);
        var games = _library.ListAll(profile.Id);
        int turn = 0;
        foreach (var game in games.Take(14))
        {
            var start = DateTimeOffset.Now.AddDays(-turn * 1.7 - 0.2);
            long session = _database.Sessions.Begin(profile.Id, game.Id, start);
            _database.Sessions.Observe(session, new(start, start.AddMinutes(35 + turn++ * 53 % 400)));
            _database.Sessions.Close(session);
        }
        var music = _database.Music;
        var album = music.Albums().MaxBy(item => item.TrackCount)!;
        var songs = music.AllTracks().Select(track => track.Id).ToArray();
        for (int list = music.Playlists(profile.Id).Count; list < 13; list++)
            music.AddToPlaylist(music.CreatePlaylist(profile.Id, $"Lista {list + 1}"), [.. songs.Skip(list % Math.Max(1, songs.Length)).Take(4)]);
        long video = _database.Videos.List(ids["switch-01"])[0].Id;
        var chosen = games[2];
        CloseAllWindows();
        using var report = new StreamWriter(Path.Combine(output, $"{set}.tsv"), false, new UTF8Encoding(false));

        async Task Walk(string page, Func<WiiCanvas> canvas, Func<bool> settled, Func<string> name)
        {
            for (int tries = 0; tries < 400 && !(settled() && canvas().Places.Any()); tries++)
                await Frame();
            await wait(0.15);
            string first = name();
            var ways = new Dictionary<string, string[]>();
            string Here() => canvas().Selected;
            int step = 0;
            async Task<string> Press(int way)
            {
                InputEvent Make(bool down) => step % 2 == 0
                    ? new InputEventJoypadButton { ButtonIndex = (JoyButton[])[JoyButton.DpadLeft, JoyButton.DpadRight, JoyButton.DpadUp, JoyButton.DpadDown] is var pad ? pad[way] : default, Pressed = down, Pressure = down ? 1 : 0 }
                    : new InputEventKey { Keycode = (Key[])[Key.Left, Key.Right, Key.Up, Key.Down] is var keys ? keys[way] : default, PhysicalKeycode = keys[way], Pressed = down };
                Input.ParseInputEvent(Make(true));
                Input.FlushBufferedEvents();
                await Frame();
                Input.ParseInputEvent(Make(false));
                Input.FlushBufferedEvents();
                await Frame();
                await Frame();
                step++;
                return Here();
            }
            void Write(string from, int way, string to, IEnumerable<(string Key, Vector2 Middle, Vector2 Size)> places) => report.WriteLine(string.Join('\t', page, from, "LRUD"[way], to,
                string.Join(' ', places.Select(place => string.Create(CultureInfo.InvariantCulture, $"{place.Key}|{place.Middle.X:0}|{place.Middle.Y:0}|{place.Size.X:0}|{place.Size.Y:0}")))));
            Write(Here(), 0, "START", canvas().Places);
            while (step < 320)
            {
                string at = Here();
                if (!ways.TryGetValue(at, out var known))
                    ways[at] = known = new string[4];
                int way = Array.FindIndex(known, to => to is null);
                if (way < 0 || ways.Count > 44)
                {
                    // Everything here is known: on to the nearest place with something to try.
                    var route = new Dictionary<string, (string From, int Way)> { [at] = ("", -1) };
                    var next = new Queue<string>([at]);
                    string? goal = null;
                    while (next.Count > 0 && goal is null)
                    {
                        string from = next.Dequeue();
                        for (int index = 0; index < 4 && ways.TryGetValue(from, out var tried); index++)
                            if (tried[index] is { } to && route.TryAdd(to, (from, index)))
                            {
                                next.Enqueue(to);
                                if (!ways.TryGetValue(to, out var there) || there.Contains(null!))
                                {
                                    goal = to;
                                    break;
                                }
                            }
                    }
                    if (goal is null || ways.Count > 44)
                        break;
                    while (route[goal].From != at)
                        goal = route[goal].From;
                    way = route[goal].Way;
                }
                (string Key, Vector2 Middle, Vector2 Size)[] places = [.. canvas().Places];
                string reached = await Press(way);
                if (reached == at)
                {
                    // Twice, for a press that did not arrive while the page was busy.
                    await wait(0.1);
                    if (Here() == at && !(at.StartsWith("row") || at is "seek" or "volume" || at.StartsWith("g")))
                    {
                        reached = await Press(way);
                        if (reached != at)
                            report.WriteLine($"{page}\t{at}\t{"LRUD"[way]}\tLOST-PRESS:{reached}\t");
                    }
                    else
                        reached = Here();
                }
                if (known[way] is null || known[way] != reached)
                    Write(at, way, reached, places);
                known[way] = reached;
                if (name() != first)
                {
                    report.WriteLine($"{page}\t{at}\t{"LRUD"[way]}\tLEFT-PAGE:{name()}\t");
                    break;
                }
            }
            report.Flush();
        }

        async Task Room(string kind, Func<MusicSpot, Task> open, Func<MusicRoom?> room, Func<WiiCanvas> canvas, Func<bool> settled, Func<string> name)
        {
            _music.Stop();
            _music.Queue.Clear();
            await open(new("now"));
            await Walk(kind + ".music-empty", canvas, settled, name);
            _music.Play([.. music.Tracks(album.Id).Select(track => track.Id)], 1);
            _music.Pause();
            foreach (var (label, spot) in new[] { ("now", new MusicSpot("now")), ("soundtracks", new("soundtracks")), ("albums", new("albums")), ("playlists", new("playlists")), ("queue", new("queue")), ("songs", MusicSpot.Of(album)) })
            {
                await open(spot);
                await Walk($"{kind}.music-{label}", canvas, settled, name);
            }
            room()!.Extra();
            await Walk(kind + ".music-menu", canvas, settled, name);
            _music.Stop();
            _music.Queue.Clear();
        }

        foreach (var type in groups[set[^1] - '1'])
        {
            _store.CompleteTutorial(profile.Id, type);
            string kind = type.ToString();
            if (type == LauncherInterface.Wii)
            {
                async Task Page(string name, Func<WiiDeck, WiiPage>? page, bool leap = false)
                {
                    ShowWii(profile, page is null ? null : new([deck => new WiiMenu(deck), page]));
                    await Frame();
                    if (leap)
                    {
                        _wii!.Page.Turn(1);
                        await Frame();
                    }
                    await Walk($"{kind}.{name}", () => _wii!.Canvas, () => _wii!.Settled, () => _wii!.Page.GetType().Name);
                }
                await Page("menu", null);
                await Page("inside", deck => new WiiInside(deck, "g" + chosen.Id));
                await Page("disc", deck => new WiiInside(deck, "disc"));
                await Page("game", deck => new WiiGame(deck, chosen));
                for (int tab = 0; tab < 3; tab++)
                {
                    int at = tab;
                    await Page("adjust" + tab, deck => new WiiAdjust(deck, chosen, at));
                }
                await Page("collections", deck => new WiiCollections(deck));
                await Page("films", deck => new WiiFilms(deck));
                await Page("film", deck => new WiiFilm(deck, [(_database.Videos.List(ids["ps2-05"])[0], games.First(game => game.Id == ids["ps2-05"]))], 0));
                await Page("board", deck => new WiiBoard(deck));
                await Page("options", deck => new WiiOptions(deck));
                await Page("settings", deck => new WiiSettings(deck));
                await Page("settings2", deck => new WiiSettings(deck), leap: true);
                await Room(kind, async spot =>
                {
                    ShowWii(profile, new([deck => new WiiMenu(deck), deck => new WiiMusic(deck, spot)]));
                    await Frame();
                }, () => (_wii?.Page as IMusicPage)?.Room, () => _wii!.Canvas, () => _wii!.Settled, () => _wii!.Page.GetType().Name);
                continue;
            }
            if (type == LauncherInterface.Spiral)
            {
                async Task Page(string name, Func<SpiralDeck, SpiralPage>? page, SpiralPreferences? look = null)
                {
                    _database.Spiral.SavePreferences(profile.Id, look ?? SpiralPreferences.Default);
                    ShowSpiral(profile, new([deck => new SpiralMain(deck), .. page is null ? Array.Empty<Func<SpiralDeck, SpiralPage>>() : [page]]));
                    await Frame();
                    await Walk($"{kind}.{name}", () => _spiral!.Canvas, () => _spiral!.Settled, () => _spiral!.PageName);
                }
                await Page("menu", null);
                await Page("menu-left", null, new() { Corner = SpiralCorner.Left });
                await Page("games", deck => new SpiralGames(deck, chosen.Id));
                await Page("games-left", deck => new SpiralGames(deck, chosen.Id), new() { Corner = SpiralCorner.Left });
                await Page("sheet", deck => SpiralSheet.Of(deck, chosen, ""));
                foreach (var mode in Enum.GetValues<SpiralCardMode>())
                    await Page("file-" + mode, deck => new SpiralFile(deck, chosen.Id), new() { Mode = mode });
                await Page("big", deck => new SpiralBig(deck));
                await Page("settings", deck => new SpiralSettings(deck));
                await Page("films", deck => new SpiralFilms(deck, video, play: true));
                await Page("films-off", deck => new SpiralFilms(deck, video, play: false));
                _spiral!.Canvas.Choose("full");
                _spiral.Canvas.Press();
                await wait(0.3);
                await Walk(kind + ".films-full", () => _spiral!.Canvas, () => _spiral!.Settled, () => _spiral!.PageName);
                await Room(kind, async spot =>
                {
                    ShowSpiral(profile, new([deck => new SpiralMain(deck), deck => new SpiralMusic(deck, spot)]));
                    await Frame();
                }, () => (_spiral?.Page as IMusicPage)?.Room, () => _spiral!.Canvas, () => _spiral!.Settled, () => _spiral!.PageName);
                continue;
            }
            async Task Open(string name, Func<ConsoleDeck, ConsolePage>? page)
            {
                ShowConsole(profile, type, new([deck => deck.Skin.Main(), .. page is null ? Array.Empty<Func<ConsoleDeck, ConsolePage>>() : [page]]));
                await Frame();
                await Walk($"{kind}.{name}", () => _consoleDeck!.Canvas, () => _consoleDeck!.Settled, () => _consoleDeck!.PageName);
            }
            await Open("menu", null);
            await Open("games", deck => deck.Skin.Games(chosen.Id));
            if (_consoleDeck!.Skin.Main().Special() is not null || _consoleDeck.Skin.Games().Special() is not null)
                await Open("special", deck => deck.Skin.Main().Special() ?? deck.Skin.Games().Special()!);
            if (type == LauncherInterface.Plaza)
                await Open("quick", deck => new PlazaQuick(deck));
            if (type == LauncherInterface.Bubbles)
                await Open("game", deck => new BubblesGame(deck, chosen));
            if (type == LauncherInterface.Ship)
                await Open("memory", deck => new ShipMemory(deck, chosen.Id, ""));
            await Open("sheet", deck => ConsoleSheet.Of(deck, chosen));
            await Open("settings", deck => new ConsoleSettings(deck));
            await Open("films", deck => deck.Skin.Films(video, play: true));
            await Open("films-off", deck => deck.Skin.Films(video, play: false));
            _consoleDeck!.Canvas.Choose("full");
            _consoleDeck.Canvas.Press();
            await wait(0.3);
            await Walk(kind + ".films-full", () => _consoleDeck!.Canvas, () => _consoleDeck!.Settled, () => _consoleDeck!.PageName);
            await Room(kind, async spot =>
            {
                ShowConsole(profile, type, new([deck => deck.Skin.Main(), deck => deck.Skin.Music(spot)]));
                await Frame();
            }, () => (_consoleDeck?.Page as IMusicPage)?.Room, () => _consoleDeck!.Canvas, () => _consoleDeck!.Settled, () => _consoleDeck!.PageName);
        }
    }
}
