using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The walks through the program that scripts/Trailer.ps1 records with Godot's movie writer (PhysicalGallery's test mode,
/// set prisma-trailer-&lt;part&gt;): the invented profile of the README with real records, never the user's library. Every take
/// prints TRAILER_MARK with its first frame, and tools/trailer/compose.py cuts the recording there.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>Steam now serves their logo and art with the name of an expansion or an update, not the game's own.</summary>
    private static readonly string[] TrailerLeavesOut = ["Dead Cells", "Valheim"];

    private async Task RunTrailer(string art, string part, LauncherProfile profile, Func<string, GameEntry> game)
    {
        GetWindow().MousePassthrough = true;
        // The recording has 60 frames per second of its own time; the music and the videos run with the real clock, so
        // the frames never go faster than it.
        var clock = System.Diagnostics.Stopwatch.StartNew();
        double due = 0;
        async Task Wait(double seconds)
        {
            for (int frame = 0; frame < seconds * 60; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                due = Math.Max(due + 1 / 60.0, clock.Elapsed.TotalSeconds - 0.1);
                if (due - clock.Elapsed.TotalSeconds is > 0.001 and var early)
                    Thread.Sleep(TimeSpan.FromSeconds(early));
            }
        }
        void Mark(string name) => GD.Print($"TRAILER_MARK {name} {Engine.GetProcessFrames()}");
        async Task Pad(JoyButton button, double after = 0.4)
        {
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = button, Pressed = true });
            await Wait(0.05);
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = button, Pressed = false });
            await Wait(after);
        }
        async Task Pads(double after, params JoyButton[] buttons)
        {
            foreach (var button in buttons)
                await Pad(button, after);
        }
        void Press(string name) => FindChildrenIn<Button>(this).First(button => button.Name == name && button.IsVisibleInTree()).EmitSignal(BaseButton.SignalName.Pressed);
        const JoyButton up = JoyButton.DpadUp, down = JoyButton.DpadDown, left = JoyButton.DpadLeft, right = JoyButton.DpadRight;

        SetInputKind(InputKind.Controller, 0);
        PrepareReadmeGames(art, profile, game, TrailerLeavesOut);
        var knight = game("Hollow Knight");
        // Console games of the user's own library, with their real cover, back, spine and disc (tools/trailer/console_art.py).
        if (System.Environment.GetEnvironmentVariable("PRISM_TRAILER_CONSOLE") is { Length: > 0 } consoles)
            ImportTrailerConsoleGames(profile, consoles);
        GameEntry Console(string title) => _database.Library.ListAll(profile.Id).First(entry => entry.Title == title && entry.Source == GameSource.Rom);
        string? song = System.Environment.GetEnvironmentVariable("PRISM_TRAILER_MUSIC");
        if (part is "shelf" or "xmb" or "music")
        {
            ImportTrailerAlbums(System.Environment.GetEnvironmentVariable("PRISM_TRAILER_ALBUMS")!, song!);
            _music.SetRepeat(MusicRepeat.All);
        }
        if (System.Environment.GetEnvironmentVariable("PRISM_TRAILER_VIDEO") is { Length: > 0 } film)
            _database.Videos.AddLocal(knight.Id, film, VideoKind.Trailer);
        var layouts = _database.GridLayouts;
        void Look(GridAppearance look) => _database.Collections.SaveGridPreferences(profile.Id, _database.Collections.GetGridPreferences(profile.Id) with { Appearance = look });

        switch (part)
        {
            case "grid":
                ShowGrid(profile, -1, game("Celeste").Id);
                await Wait(3);
                Mark("grid-walk");
                // Slow enough for the presentation to end on each game's own art.
                await Wait(0.6);
                await Pads(0.95, down, right, right, right, right);
                await Wait(1);
                foreach (var layout in new[] { GridDistribution.Full, GridDistribution.Panel, GridDistribution.Handheld })
                {
                    Look(GridAppearance.Default with { Distribution = layout });
                    ShowGrid(profile, -1, game("Hades").Id);
                    await Wait(2);
                    Mark($"grid-{layout}");
                    if (layout != GridDistribution.Full)
                        await Wait(1.1);
                    await Pads(0.45, right, right, right);
                    await Wait(0.6);
                }
                int nth = 0;
                foreach (var (_, _, first, second) in GridThemes.All.Skip(1).Take(5))
                {
                    Look(GridAppearance.Default with { Color = first, Color2 = second });
                    ShowGrid(profile, -1, game(new[] { "ELDEN RING", "Hades", "Cuphead", "Celeste", "Outer Wilds" }[nth]).Id);
                    await Wait(1.6);
                    Mark($"grid-theme{nth++}");
                    await Wait(1);
                }
                Look(GridAppearance.Default with { Distribution = GridDistribution.Full });
                int slot = 0;
                void Widget(GridWidgetKind kind, bool wide, GridClock? face = null, GridPlayTime? time = null, GridWidgetLook? look = null)
                {
                    long id = layouts.CreateWidget(profile.Id, kind, null, layouts.Arrange(profile.Id, []), slot, clock: face, playTime: time, look: look);
                    if (wide)
                        layouts.ResizeWidget(profile.Id, id, 2, 1);
                    slot += wide ? 2 : 1;
                }
                Widget(GridWidgetKind.Clock, true, new GridClock { Style = GridClockStyle.Flip });
                Widget(GridWidgetKind.AnalogClock, false);
                Widget(GridWidgetKind.LastGame, true, look: new GridWidgetLook { Style = 9 });
                Widget(GridWidgetKind.PlayTime, true, time: new GridPlayTime());
                Widget(GridWidgetKind.RandomGame, true, look: new GridWidgetLook { Style = 1 });
                Widget(GridWidgetKind.Clock, true, new GridClock { Style = GridClockStyle.Sky });
                Widget(GridWidgetKind.LastGame, true, look: new GridWidgetLook { Style = 1 });
                Widget(GridWidgetKind.Clock, false, new GridClock { Style = GridClockStyle.StickyNote });
                ShowGrid(profile, slot: 0);
                await Wait(3);
                Mark("grid-widgets");
                await Pads(0.45, right, right, right, down, left, down);
                await Wait(1);
                break;
            case "shelf":
                _database.PhysicalFormats.PcDefault = PcPresentation.Booklet;
                ShowShelf(profile, "Windows", game("Hades").Id);
                await Wait(1.5);
                DecorateTrailerRoom(art, profile);
                var room = _database.Shelves.GetPreferences(profile.Id);
                foreach (string preset in new[] { "study", "living", "night" })
                {
                    _database.Shelves.SavePreferences(profile.Id, room.WithPreset(ShelfRoomPresets.Find(preset)!) with { Zoom = ShelfZoom.Far });
                    ShowShelf(profile, "Windows", game("Hades").Id);
                    await Wait(preset == "study" ? 10 : 5);
                    Mark($"shelf-{preset}");
                    await Pads(0.45, right, right, down, right);
                    await Wait(0.8);
                }
                _database.Shelves.SavePreferences(profile.Id, room with { Zoom = ShelfZoom.Normal });
                ShowShelf(profile, "PlayStation 2", Console("Crash Nitro Kart").Id);
                await Wait(6);
                Mark("shelf-walk");
                await Pads(0.45, right, right, right, down, right, right, right);
                await Wait(1);
                Mark("shelf-tv");
                await Pad(JoyButton.LeftShoulder, 1.4);
                await Pad(JoyButton.A, 1);
                await Pad(JoyButton.A, 6);
                await Pad(JoyButton.B, 1.5);
                ShowShelf(profile, "Windows", game("Celeste").Id);
                await Wait(4);
                Mark("shelf-records");
                await Pad(JoyButton.RightShoulder, 1.4);
                await Pads(0.6, right, right, right);
                Mark("shelf-play");
                await Pad(JoyButton.A, 12);
                break;
            case "xmb":
                _database.Xmb.SavePreferences(profile.Id, XmbPreferences.Default with { Theme = XmbTheme.Classic });
                ShowXmb(profile, "Windows", game("Celeste").Id);
                await Wait(5);
                Mark("xmb-walk");
                await Pads(0.45, down, down, down, down, down, down);
                await Wait(1.2);
                Mark("xmb-bar");
                await Pads(0.6, right, right, right, right, left);
                await Wait(1);
                ShowXmb(profile, "Windows", knight.Id);
                await Wait(4);
                Mark("xmb-presentation");
                await Wait(3);
                ShowXmb(profile, XmbAlbumsKey);
                await Wait(3);
                Mark("xmb-albums");
                await Pads(0.5, down, down, down);
                await Pad(JoyButton.A, 1);
                await Pad(JoyButton.A, 4);
                Mark("xmb-player");
                await Wait(2.5);
                for (int look = 1; look < 8; look++)
                {
                    await Pad(JoyButton.RightShoulder, 1);
                    Mark($"xmb-visual{look}");
                    await Wait(2);
                }
                break;
            case "library":
                Look(GridAppearance.Default);
                ShowGrid(profile, -1, knight.Id);
                await Wait(1.5);
                _libraryGrid = true;
                ShowLibraryScreen(profile, new LibraryState("", 0, null, null, 0, null, 0, LibraryInstallFilter.All), null, game("Baldur's Gate 3").Id);
                await Wait(2.5);
                Mark("library-walk");
                await Pads(0.4, right, right, right, down, right, right, down);
                await Wait(1);
                ShowMetadata(profile, knight, () => ShowGrid(profile));
                await Wait(2.5);
                Mark("library-game");
                await Wait(3);
                foreach (string name in new[] { "Crash Twinsanity", "God of War II" })
                {
                    var boxed = Console(name);
                    ShowGrid(profile, -1, boxed.Id);
                    await Wait(1.5);
                    _inspectionInfoShown = false;
                    ShowInspection(profile, boxed, null);
                    await Wait(1.5);
                    var table = FindChildrenIn<Node3D>(_inspection!).First(node => node.Name == "InspectionTurntable");
                    Mark($"case-{(name[0] == 'C' ? "crash" : "kratos")}");
                    const int turn = 190;
                    for (int frame = 0; frame < turn; frame++)
                    {
                        // A whole turn, front, spine and back, ending at the angle that shows the inside.
                        float p = frame / (turn - 1f), eased = p * p * (3 - 2 * p);
                        table.RotationDegrees = new Vector3(6 + 10 * eased, Mathf.Lerp(24, -374, eased), 0);
                        await Wait(1 / 60.0);
                    }
                    Press("InspectionOpen");
                    await Wait(1.3);
                    Press("InspectionMedia");
                    await Wait(3.2);
                    CloseInspection();
                }
                ShowStatistics(profile);
                await Wait(1.5);
                Mark("extra-statistics");
                await Wait(2.5);
                foreach (var each in _store.ListProfiles())
                    _database.Profiles.SetAvatar(each.Id, new ProfileAvatar(each.Name switch
                    {
                        "Alex" => Characters.Avatars.First(avatar => avatar.Id == "nt-kirby").PresetKey, "Vega" => "music", "Dani" => "controller", _ => null
                    }, null));
                ShowProfileSelector();
                await Wait(1.5);
                Mark("extra-profiles");
                await Pads(0.5, right, left, left);
                await Wait(1);
                break;
            case "music":
                Look(GridAppearance.Default);
                var playing = _database.Music.Albums().First(album => album.Title == "Random Access Memories");
                _music.Play([.. _database.Music.Tracks(playing.Id).Select(track => track.Id)]);
                await Wait(1.5);
                ShowMusic(profile, () => ShowGrid(profile));
                await Wait(2);
                Mark("music-library");
                await Pads(0.45, right, right, right, right, right);
                await Wait(1.2);
                Mark("music-album");
                await Pad(JoyButton.A, 3);
                ShowGrid(profile, -1, game("Celeste").Id);
                await Wait(2);
                Mark("music-panel");
                ShowGridMusicPlayer(profile, _gridSurface!);
                await Wait(4);
                break;
            default:
                throw new ArgumentException($"Unknown part of the trailer: {part}.");
        }
        Mark("end");
        _music.Stop();
        await Wait(0.3);
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool LinkTrailerSong(string link, string file, IntPtr reserved);

    /// <summary>
    /// The records tools/trailer/albums.py collected, with their real cover, songs and lengths. What sounds is the trailer's
    /// own music: every song is a link to that one file, never the record's recording.
    /// </summary>
    private void ImportTrailerAlbums(string folder, string recording)
    {
        string audio = Directory.CreateDirectory(Path.Combine(_dataDirectory, "Musica")).FullName;
        string source = Path.Combine(audio, "source" + Path.GetExtension(recording));
        File.Copy(recording, source);
        foreach (string each in Directory.GetDirectories(folder).Order(StringComparer.Ordinal))
        {
            string[] facts = File.ReadAllLines(Path.Combine(each, "facts.txt"));
            var kind = Enum.Parse<MusicKind>(facts[4]);
            var songs = facts.Skip(6).Select((line, at) =>
            {
                string file = Path.Combine(audio, $"{Path.GetFileName(each)}-{at + 1}{Path.GetExtension(recording)}");
                if (!LinkTrailerSong(file, source, IntPtr.Zero))
                    File.Copy(source, file);
                string[] parts = line.Split('\t', 2);
                return new MusicTrackProposal(file, parts[1], "", 1, at + 1, long.Parse(parts[0]));
            });
            bool game = facts[5].Length > 0;
            _database.Music.Import(new MusicAlbumProposal(audio, facts[0], facts[1], facts[2], facts[3], kind, [.. songs], Path.Combine(each, "cover.jpg"), null, null, null,
                GameTitle: game ? facts[5] : null, GamePlatform: game ? facts[5] == "Silent Hill 2" ? "PlayStation 2" : "Windows" : null), kind);
        }
    }

    private void ImportTrailerConsoleGames(LauncherProfile profile, string folder)
    {
        string files = Directory.CreateDirectory(Path.Combine(_dataDirectory, "prism-games")).FullName;
        int nth = 0;
        foreach (string each in Directory.GetDirectories(folder).Order(StringComparer.Ordinal))
        {
            string[] facts = File.ReadAllLines(Path.Combine(each, "facts.txt"));
            string rom = Path.Combine(files, Path.GetFileName(each) + ".iso");
            File.WriteAllBytes(rom, [1]);
            _database.Library.ImportMany([new GameImport(GameSource.Rom, rom, "PlayStation 2", Title: facts[0])]);
            var entry = _database.Library.ListAll(profile.Id).First(game => game.Source == GameSource.Rom && game.Title == facts[0]);
            _database.Metadata.SaveDetails(entry.Id, new GameDetails(ReleaseYear: facts[1], Developer: facts[2], Genre: T(facts[3], facts[4])));
            foreach (var (name, kind) in new[] { ("logo", ResourceKind.Logo), ("background", ResourceKind.Background), ("front", ResourceKind.FrontCover),
                ("back", ResourceKind.BackCover), ("spine", ResourceKind.Spine), ("disc", ResourceKind.Disc) })
                if (Directory.GetFiles(each, name + ".*").FirstOrDefault() is { } image)
                    _database.Resources.Import(entry.Id, kind, image);
            var from = DateTimeOffset.Now.AddDays(-3 - nth * 4);
            long session = _database.Sessions.Begin(profile.Id, entry.Id, from);
            _database.Sessions.Observe(session, new SessionObservation(from, from.AddMinutes(65 + nth++ * 23)));
            _database.Sessions.Close(session);
        }
    }

    /// <summary>Framed art on the wall and clocks, the last games and the time played on the bookcase, each fitted by the Shelf.</summary>
    private void DecorateTrailerRoom(string art, LauncherProfile profile)
    {
        var shelves = _database.Shelves;
        var added = new List<long>();
        foreach (var (id, x) in new[] { ("367520", 180f), ("504230", 520f), ("1145360", 860f), ("1245620", 1200f), ("753640", 1540f), ("292030", -700f), ("413150", -1050f) })
            added.Add(shelves.AddStoredDecoration(profile.Id, GridWidgetKind.Image, _database.GridMedia.Import(Path.Combine(art, id, "capsule.jpg")), x, 0.75f,
                ShelfDecorationFinish.Framed, 0.9f, ShelfDecorationPlace.Wall));
        added.Add(shelves.AddStoredDecoration(profile.Id, GridWidgetKind.Clock, null, 330, 0.5f, clock: new ShelfClock { Model = ShelfClockModel.Flip, Digital = new GridClock { Use24Hour = true } }));
        added.Add(shelves.AddStoredDecoration(profile.Id, GridWidgetKind.LastGame, null, 700, 0.5f, scale: 0.62f,
            look: new ShelfWidgetLook { LastGame = ShelfLastGameModel.Stand, Count = ShelfWidgetLook.MaxGames }));
        added.Add(shelves.AddStoredDecoration(profile.Id, GridWidgetKind.PlayTime, null, 1080, 0.5f, scale: 0.7f, look: new ShelfWidgetLook { PlayTime = ShelfPlayTimeModel.Scoreboard }));
        added.Add(shelves.AddStoredDecoration(profile.Id, GridWidgetKind.Clock, null, 1400, 0.5f, clock: new ShelfClock { Model = ShelfClockModel.Alarm }));
        // The Shelf knows them once it is opened again.
        ShowShelf(profile, "Windows");
        foreach (long id in added)
        {
            var item = shelves.Decorations(profile.Id).Single(entry => entry.Id == id);
            if (_shelfFitDecoration!.Invoke(item) is { } fitted)
                shelves.PlaceDecoration(profile.Id, fitted);
            else
                shelves.DeleteDecoration(profile.Id, id);
        }
    }
}
