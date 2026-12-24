using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The soundtracks of a game (look «Álbum» of the canvas approved 2026-12-23): the album with its cover, its actions and
/// its songs, and the windows that find one on YouTube, take one of the music library or move it to another game.
/// </summary>
public partial class ProfilesScreen
{
    private static readonly (string Top, string Right, string Left)[] AlbumTones =
        [("#8E6BE6", "#33265C", "#5B43A6"), ("#BAA6ED", "#4A3789", "#7C62C4"), ("#5B43A6", "#221A40", "#8E6BE6"), ("#CDBBFA", "#5B43A6", "#4A3789")];

    /// <summary>The square cover of an album; without one, the faces of the prism with a note.</summary>
    private static (Control Art, PrismPicture Picture) AlbumArt(PrismUi ui, float side, float radius, long tone, Texture2D? texture = null)
    {
        var art = new Control { Name = "AlbumArt", CustomMinimumSize = ui.V(side, side), MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ShrinkCenter, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        var clip = new Panel { ClipChildren = CanvasItem.ClipChildrenMode.AndDraw, MouseFilter = MouseFilterEnum.Ignore };
        clip.AddThemeStyleboxOverride("panel", ui.Box(ui.PanelMid, radius));
        art.AddChild(clip);
        clip.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var (top, right, left) = AlbumTones[(int)(Math.Abs(tone) % AlbumTones.Length)];
        Color Tone(string violet, string grey) => ui.Contrast ? new Color(grey) : new Color(violet);
        var faces = new PrismFacets(ui, 100, 100).Face(Tone(top, "#505050"), 0, 0, 100, 0, 50, 50).Face(Tone(right, "#101010"), 100, 0, 100, 100, 50, 100, 50, 50)
            .Face(Tone(left, "#303030"), 0, 0, 50, 50, 50, 100, 0, 100).Face(ui.Back, 50, 24, 72.5f, 37, 72.5f, 63, 50, 76, 27.5f, 63, 27.5f, 37);
        clip.AddChild(faces);
        faces.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ui.At(art, ui.Icon("prism-note", side * 0.32f, ui.Main), side * 0.35f, side * 0.36f, side * 0.32f, side * 0.32f);
        var picture = new PrismPicture(ui, texture, 0, 0, radius) { Name = "Cover", Visible = texture is not null };
        art.AddChild(picture);
        picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        return (art, picture);
    }

    /// <summary>The covers of a list are read one per frame, so opening it does not wait for them.</summary>
    private async void LoadAlbumCovers(IReadOnlyList<(PrismPicture Picture, MusicAlbum Album)> covers)
    {
        foreach (var (picture, album) in covers)
        {
            if ((album.Cover ?? album.Cd) is not { } file)
                continue;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(picture))
                return;
            if (LoadAlbumArt(file) is not { } texture)
                continue;
            picture.Show(texture);
            picture.Visible = true;
        }
    }

    /// <summary>A song in a violet list: its number, its title and its length.</summary>
    private static PrismCard SongRow(PrismUi ui, string name, int number, string title, long length)
    {
        var row = new PrismCard(name, ui.Ph(46)) { AccessibilityName = $"{number}. {title}", TooltipText = title };
        ui.Paint(row, Colors.Transparent, null, ui.Text, 12, 0, 0, 0);
        row.Pad(ui, 8, 0, 16, 0);
        var line = ui.Row(16);
        row.Content.AddChild(line);
        var count = ui.Label(number.ToString(), 18, 700, ui.Fainter, align: HorizontalAlignment.Right, name: "Number");
        count.CustomMinimumSize = new Vector2(ui.Px(30) * ui.TextScale, 0);
        line.AddChild(count);
        line.AddChild(ui.Label(title, 18, 500, cut: true, name: "Song"));
        line.AddChild(ui.Label(length > 0 ? MusicTime(length) : "", 18, 500, ui.Dim));
        return row;
    }

    private static void MarkSong(PrismUi ui, PrismCard row, bool on)
    {
        ui.Paint(row, on ? ui.Picked : Colors.Transparent, null, ui.Text, 12, 0, 0, 0);
        ((Label)row.FindChild("Number", true, false)).AddThemeColorOverride("font_color", on ? ui.Main : ui.Fainter);
        ui.Style((Label)row.FindChild("Song", true, false), 18, on ? 700 : 500);
    }

    /// <summary>A row of the violet lists of music: an optional tick, the cover, the title and a line under it.</summary>
    private static (PrismCard Row, PrismPicture Cover, Label About) AlbumRow(PrismUi ui, string name, string title, string about, float side, float radius, long tone, float size, float padX, float padY,
        PrismTick? tick)
    {
        var row = new PrismCard(name) { AccessibilityName = $"{title}. {about}", TooltipText = title };
        row.Pad(ui, padX, padY, 14, padY);
        var line = ui.Row(16);
        row.Content.AddChild(line);
        if (tick is not null)
            line.AddChild(tick);
        var (art, cover) = AlbumArt(ui, side, radius, tone);
        line.AddChild(art);
        var texts = ui.Column(2);
        texts.Alignment = BoxContainer.AlignmentMode.Center;
        SetWide(texts);
        line.AddChild(texts);
        var caption = ui.Label(title, size, 700, line: 27, wrap: true);
        caption.MaxLinesVisible = 2;
        caption.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        texts.AddChild(caption);
        var detail = ui.Label(about, 16, 400, ui.Dim, 23, cut: true, name: "About");
        texts.AddChild(detail);
        return (row, cover, detail);
    }

    private static void MarkListRow(PrismUi ui, PrismCard row, bool on) => ui.Paint(row, on ? ui.Picked : ui.Card, on ? ui.Main : ui.EdgeLow, ui.Text, 16);

    private static void EmptyBox(Node box)
    {
        foreach (var child in box.GetChildren())
        {
            box.RemoveChild(child);
            child.QueueFree();
        }
    }

    /// <summary>
    /// A game's soundtrack: its album in the music library. The window to look for one opens only when the game has none;
    /// with one, it is in the album's «Más».
    /// </summary>
    private void ShowGameSoundtracks(LauncherProfile active, GameEntry game, Action returnTo)
    {
        if (_database.Music.GameAlbums(game.Id) is { Count: > 0 } albums)
            ShowMusic(active, returnTo, MusicTab.Soundtracks, albums[0].Id, game);
        else
            ShowGameSoundtracks(active, game, returnTo, 0);
    }

    private void ShowGameSoundtracks(LauncherProfile active, GameEntry game, Action returnTo, long select, string message = "")
    {
        StopSoundtrackPreview();
        var (ui, board) = BeginPrism("SoundtracksScreen", returnTo, active: active, hintBottom: 48);
        var albums = _database.Music.GameAlbums(game.Id);
        var current = albums.FirstOrDefault(album => album.Id == select) ?? (albums.Count > 0 ? albums[0] : null);
        void Again(long id, string text = "") => ShowGameSoundtracks(active, game, returnTo, id, text);

        if (current is null)
        {
            var wedge = new PrismFacets(ui, 680, 190).Face(ui.PanelMid, 0, 0, 680, 0, 340, 190);
            board.AddChild(wedge);
            wedge.SetAnchorsPreset(LayoutPreset.CenterTop);
            (wedge.OffsetLeft, wedge.OffsetRight, wedge.OffsetTop, wedge.OffsetBottom) = (-ui.Px(340), ui.Px(340), 0, ui.Px(190));
        }
        else
        {
            var side = new PrismFacets(ui, 524, 851).Face(ui.PanelMid, 0, 0, 524, 0, 524, 700, 262, 851, 0, 700).Edge(ui.Edge, 3, 0, 700, 262, 851, 524, 700);
            ui.At(board, side, 0, 0, 524, 851);
        }
        var page = ui.Column(28, "SoundtracksPage");
        board.AddChild(ui.Inset(page, 72, 44, 72, 32));
        page.GetParent<Control>().SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // ---- Header ----
        var header = ui.Row(18);
        page.AddChild(header);
        header.AddChild(GamePicture(ui, game.Id, 50, 74, 8, 128));
        var names = ui.Column();
        names.Alignment = BoxContainer.AlignmentMode.Center;
        SetWide(names);
        header.AddChild(names);
        names.AddChild(ui.Label(T("Bandas sonoras", "Soundtracks"), 36, 700, line: 46, cut: true, name: "SoundtracksHeading"));
        names.AddChild(ui.Label(game.Title, 19, 400, ui.Soft, 27, cut: true, name: "SoundtracksGame"));

        // ---- Footer ----
        var footer = ui.Row(24);
        var back = ui.Back_("SoundtrackBack", T("Volver", "Back"));
        back.Pressed += returnTo;
        footer.AddChild(back);
        var status = ui.Label(message, 18, 500, ui.Soft, 26, wrap: true, name: "SoundtrackLinkedStatus");
        SetWide(status);
        footer.AddChild(status);
        // The hints of the screen are at its right.
        footer.AddChild(ui.Gap(0, 460));

        IReadOnlyList<MusicTrack> tracks = [];
        Button search = null!, link = null!;
        void Find() => ShowSoundtrackSearch(active, game, () => search.GrabFocus(), ids => Again(ids.FirstOrDefault(current?.Id ?? 0)));

        if (current is null)
        {
            var empty = ui.Column(0, "SoundtracksEmpty");
            empty.Alignment = BoxContainer.AlignmentMode.Center;
            empty.SizeFlagsVertical = SizeFlags.ExpandFill;
            page.AddChild(empty);
            empty.AddChild(new PrismHex(ui, 150, 173) { Whole = true, Fill = ui.PanelLight, Icon = "music", IconSize = 68, IconColor = ui.Main });
            empty.AddChild(ui.Gap(28));
            empty.AddChild(ui.Label(T("Este juego aún no tiene banda sonora", "This game has no soundtrack yet"), 34, 700, line: 44, align: HorizontalAlignment.Center));
            empty.AddChild(ui.Gap(16));
            empty.AddChild(ui.Label(T("Cuando la añadas podrás escucharla desde aquí.", "Once you add one you can listen to it from here."), 20, 400, ui.Dim, 28, align: HorizontalAlignment.Center));
            empty.AddChild(ui.Gap(36));
            var choices = ui.Row(20);
            choices.Alignment = BoxContainer.AlignmentMode.Center;
            empty.AddChild(choices);
            PrismCard Way(string name, string icon, string title, string about)
            {
                var card = new PrismCard(name) { AccessibilityName = title, CustomMinimumSize = ui.V(460, 0) };
                ui.Paint(card, ui.Card, ui.Edge, ui.Text, 20);
                card.Pad(ui, 26, 26, 26, 26);
                var line = ui.Row(20);
                card.Content.AddChild(line);
                line.AddChild(new PrismHex(ui, 70, 80) { Whole = true, Fill = ui.Badge, Icon = icon, IconSize = 32, IconColor = ui.Text });
                var texts = ui.Column(4);
                texts.Alignment = BoxContainer.AlignmentMode.Center;
                SetWide(texts);
                line.AddChild(texts);
                texts.AddChild(ui.Label(title, 23, 700, line: 31, wrap: true));
                texts.AddChild(ui.Label(about, 17, 400, ui.Dim, 24, wrap: true));
                choices.AddChild(card);
                return card;
            }
            search = Way("SoundtrackSearchOpen", "search", T("Buscar banda sonora", "Find soundtrack"), T("En YouTube Music y YouTube, oficiales y no oficiales.", "On YouTube Music and YouTube, official and unofficial."));
            link = Way("SoundtrackLinkExisting", "music", T("Usar una de tu biblioteca", "Use one from your library"), T("Un álbum que ya tengas en Música.", "An album you already have in Music."));
            search.Pressed += Find;
            link.Pressed += () => ShowSoundtrackLink(active, game, link, Again);
            page.AddChild(footer);
            SetFocusRows(null, [search, link], [back]);
            search.GrabFocus();
            return;
        }

        search = ui.Button("SoundtrackSearchOpen", T("Buscar banda sonora", "Find soundtrack"), "search", height: 56);
        search.Pressed += Find;
        header.AddChild(search);
        link = ui.Button("SoundtrackLinkExisting", T("Desde tu biblioteca", "From your library"), "plus", height: 56);
        link.Pressed += () => ShowSoundtrackLink(active, game, link, Again);
        header.AddChild(ui.Inset(link, -6, 0, 0, 0));

        var parts = ui.Row(44);
        parts.SizeFlagsVertical = SizeFlags.ExpandFill;
        page.AddChild(parts);
        page.AddChild(footer);

        // ---- The cover and the albums of the game ----
        var left = ui.Column(20);
        left.CustomMinimumSize = ui.V(430, 0);
        left.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        parts.AddChild(left);
        var artPlace = new Control { CustomMinimumSize = ui.V(430, 430), MouseFilter = MouseFilterEnum.Ignore };
        left.AddChild(artPlace);
        var shelf = ui.Column(6);
        shelf.SizeFlagsVertical = SizeFlags.ExpandFill;
        left.AddChild(shelf);
        shelf.AddChild(ui.Label(T("De este juego", "Of this game"), 20, 700, ui.Soft, 28));
        var albumScroll = ui.Scroll("SoundtrackAlbumsScroll", bar: false);
        shelf.AddChild(ScrollRoom(ui, albumScroll));
        var albumList = ui.Column(10, "SoundtrackLinked");
        var albumInset = ui.Inset(albumList, 6, 6, 6, 6);
        SetWide(albumInset);
        albumScroll.AddChild(albumInset);

        // ---- The album chosen ----
        var right = ui.Column(0);
        SetWide(right);
        parts.AddChild(right);
        right.AddChild(ui.Gap(6));
        var title = ui.Label("", 44, 700, line: 56, cut: true, name: "SoundtrackTitle");
        right.AddChild(title);
        right.AddChild(ui.Gap(4));
        var about = ui.Label("", 20, 400, ui.Soft, 28, cut: true, name: "SoundtrackAbout");
        right.AddChild(about);
        right.AddChild(ui.Gap(22));
        var actions = new HFlowContainer { Name = "SoundtrackActions", MouseFilter = MouseFilterEnum.Ignore };
        actions.AddThemeConstantOverride("h_separation", ui.Pi(12));
        actions.AddThemeConstantOverride("v_separation", ui.Pi(12));
        right.AddChild(actions);
        right.AddChild(ui.Gap(16));
        var songScroll = ui.Scroll("SoundtrackSongsScroll", bar: false);
        right.AddChild(ScrollRoom(ui, songScroll));
        var songList = ui.Column(6, "SoundtrackSongs");
        var songInset = ui.Inset(songList, 6, 6, 6, 6);
        SetWide(songInset);
        songScroll.AddChild(songInset);

        Button Action(string name, string text, string icon, Action run, bool main = false)
        {
            var button = ui.Button(name, text, icon, main ? PrismButton.Main : PrismButton.Plain);
            button.Pressed += run;
            actions.AddChild(button);
            return button;
        }
        var play = Action("SoundtrackPlay", T("Reproducir", "Play"), "prism-run", () => PlayFrom(0), main: true);
        var open = Action("SoundtrackOpenMusic", T("Ver en Música", "Open in Music"), "music", () =>
        {
            long shown = current.Id;
            ShowMusic(active, () => Again(shown), current.Section == MusicSection.Soundtracks ? MusicTab.Soundtracks : MusicTab.Albums, shown);
        });
        Button move = null!, unlink = null!;
        move = Action("SoundtrackMove", T("Pasar a otro juego", "Move to another game"), "controller", () => ShowSoundtrackMove(active, game, current, move, Again));
        unlink = Action("SoundtrackUnlink", T("Quitar", "Remove"), "trash", () => ConfirmMusic(unlink, "SoundtrackUnlinkConfirm",
            T($"¿Quitar «{current.Title}» de este juego? El álbum sigue en la biblioteca musical.", $"Remove \"{current.Title}\" from this game? The album stays in the music library."), () =>
            {
                _database.Music.UnlinkGame(game.Id, current.Id);
                Again(0, T($"«{current.Title}» ya no está en este juego.", $"\"{current.Title}\" is no longer in this game."));
            }));

        var rows = new List<PrismCard>();
        var covers = new List<(PrismPicture, MusicAlbum)>();
        foreach (var album in albums)
        {
            var (row, cover, _) = AlbumRow(ui, $"SoundtrackAlbum{rows.Count}", album.Title, AlbumLine(album), 54, 10, album.Id, 18, 10, 10, null);
            var own = album;
            row.FocusEntered += () => Choose(own);
            row.Pressed += () => play.GrabFocus();
            albumList.AddChild(row);
            rows.Add(row);
            covers.Add((cover, album));
        }
        LoadAlbumCovers(covers);
        ShowAlbum();
        play.GrabFocus();

        void Choose(MusicAlbum album)
        {
            if (album.Id == current.Id)
                return;
            current = album;
            ShowAlbum();
        }

        void PlayFrom(int index)
        {
            if (tracks.Count > 0)
                _music.Play([.. tracks.Select(track => track.Id)], index);
        }

        void ShowAlbum()
        {
            for (int index = 0; index < rows.Count; index++)
                MarkListRow(ui, rows[index], albums[index].Id == current.Id);
            EmptyBox(artPlace);
            var (art, _) = AlbumArt(ui, 430, 22, current.Id, LoadAlbumArt(current.Cover ?? current.Cd));
            artPlace.AddChild(art);
            title.Text = current.Title;
            about.Text = AlbumLine(current) + (current.Artist.Length > 0 ? " · " + current.Artist : "");
            tracks = _database.Music.Tracks(current.Id);
            play.Disabled = tracks.Count == 0;
            EmptyBox(songList);
            songScroll.ScrollVertical = 0;
            var songs = new List<PrismCard>();
            for (int index = 0; index < tracks.Count; index++)
            {
                int at = index;
                var row = SongRow(ui, $"SoundtrackSong{index}", index + 1, tracks[index].Title, tracks[index].DurationMs);
                row.Pressed += () => PlayFrom(at);
                row.FocusEntered += () => MarkSong(ui, row, true);
                row.FocusExited += () => MarkSong(ui, row, false);
                songList.AddChild(row);
                songs.Add(row);
            }
            // The albums at the left, and at the right the actions over the songs.
            var buttons = new Control[] { play, open, move, unlink };
            LinkFocus([search, link], vertical: false);
            LinkFocus(buttons, vertical: false);
            LinkFocus(rows, vertical: true);
            LinkFocus(songs, vertical: true);
            var mine = rows[Math.Max(0, albums.ToList().FindIndex(album => album.Id == current.Id))];
            static void Go(Control from, Godot.Side to, Control target) => from.SetFocusNeighbor(to, from.GetPathTo(target));
            Go(search, Godot.Side.Bottom, play);
            Go(link, Godot.Side.Bottom, play);
            Go(search, Godot.Side.Left, search);
            foreach (var button in buttons)
            {
                Go(button, Godot.Side.Top, search);
                Go(button, Godot.Side.Bottom, songs.Count > 0 ? songs[0] : back);
            }
            Go(play, Godot.Side.Left, mine);
            foreach (var row in rows)
            {
                Go(row, Godot.Side.Right, play);
                Go(row, Godot.Side.Left, row);
            }
            Go(rows[0], Godot.Side.Top, search);
            Go(rows[^1], Godot.Side.Bottom, back);
            foreach (var row in songs)
            {
                Go(row, Godot.Side.Left, mine);
                Go(row, Godot.Side.Right, row);
            }
            if (songs.Count > 0)
            {
                Go(songs[0], Godot.Side.Top, play);
                Go(songs[^1], Godot.Side.Bottom, back);
            }
            Go(back, Godot.Side.Top, rows[^1]);
            Go(back, Godot.Side.Right, songs.Count > 0 ? songs[^1] : play);
            Go(back, Godot.Side.Left, back);
        }

        string AlbumLine(MusicAlbum album)
        {
            var songs = _database.Music.Tracks(album.Id);
            int streamed = songs.Count(track => YouTubeLinks.IsStream(track.Path));
            string where = streamed == 0 ? T("En el equipo", "On this computer") : streamed == songs.Count ? "YouTube"
                : T($"YouTube, {songs.Count - streamed} descargada(s)", $"YouTube, {songs.Count - streamed} downloaded");
            return $"{SongCount(album.TrackCount)} · {MusicTime(album.DurationMs)} · {where}";
        }
    }

    private string SongCount(int songs) => songs == 1 ? T("1 canción", "1 song") : T($"{songs} canciones", $"{songs} songs");

    /// <summary>The box of the soundtracks' windows: its title, «Cerrar» and a column for the rest.</summary>
    private (UniversalWindow Window, PrismUi Ui, VBoxContainer Column, Button Close) CreateSoundtrackBox(string name, string title, Control? opener)
    {
        var (window, ui, board) = CreatePrismWindow(name, title, opener, back: _display.HighContrast ? new Color(0, 0, 0, 0.88f) : new Color(13 / 255f, 9 / 255f, 26 / 255f, 0.72f));
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        board.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var box = ui.Panel(ui.Window, 26, 2, ui.Stroke, 36, 32);
        box.Name = "Box";
        box.CustomMinimumSize = ui.V(1300, 830);
        center.AddChild(box);
        var column = ui.Column(18, "BoxColumn");
        box.AddChild(column);
        var header = ui.Row(16);
        column.AddChild(header);
        header.AddChild(ui.Label(title, 34, 700, line: 44, cut: true, name: "BoxTitle"));
        var close = ui.Button("SoundtrackClose", T("Cerrar", "Close"), "prism-close", height: 56);
        close.Pressed += window.Dialog.Hide;
        header.AddChild(close);
        return (window, ui, column, close);
    }

    /// <summary>Associates albums of the music library with a game; several at once.</summary>
    private void ShowSoundtrackLink(LauncherProfile active, GameEntry game, Control opener, Action<long, string> done)
    {
        var (window, ui, column, close) = CreateSoundtrackBox("SoundtrackLinkDialog", T("Desde tu biblioteca", "From your library"), opener);
        var linked = _database.Music.GameAlbums(game.Id).Select(album => album.Id).ToHashSet();
        var available = _database.Music.Albums().Where(album => !linked.Contains(album.Id)).ToArray();
        var chosen = new HashSet<long>();
        var query = ui.Input("SoundtrackLibraryQuery", placeholder: T("Filtrar tu biblioteca musical", "Filter your music library"));
        column.AddChild(ui.Field(T("Álbum o artista", "Album or artist"), query));
        var scroll = ui.Scroll("SoundtrackLibraryScroll", bar: false);
        column.AddChild(ScrollRoom(ui, scroll));
        var place = ui.Column(0, "SoundtrackLibrary");
        var inset = ui.Inset(place, 6, 6, 6, 6);
        SetWide(inset);
        scroll.AddChild(inset);
        var foot = ui.Row();
        foot.Alignment = BoxContainer.AlignmentMode.End;
        column.AddChild(foot);
        var apply = ui.Button("SoundtrackLinkApply", T("Asociar", "Associate"), "plus", PrismButton.Main);
        foot.AddChild(apply);
        query.TextChanged += _ => Fill();
        Fill();
        Update();
        apply.Pressed += () =>
        {
            if (chosen.Count == 0)
                return;
            foreach (long id in chosen)
                _database.Music.LinkGame(game.Id, id);
            window.Dialog.Hide();
            done(chosen.First(), chosen.Count == 1 ? T("Se asoció 1 álbum.", "1 album was associated.") : T($"Se asociaron {chosen.Count} álbumes.", $"{chosen.Count} albums were associated."));
        };
        AddFinish(window, ui, () => (apply, T("Asociar", "Associate")));
        OpenFullScreenWindow(window.Dialog, available.Length > 0 ? query : close);

        void Update()
        {
            apply.Disabled = chosen.Count == 0;
            apply.Text = chosen.Count == 0 ? T("Asociar", "Associate") : chosen.Count == 1 ? T("Asociar 1 álbum", "Associate 1 album") : T($"Asociar {chosen.Count} álbumes", $"Associate {chosen.Count} albums");
        }

        void Fill()
        {
            EmptyBox(place);
            string text = SoundtrackQueries.Normalize(query.Text);
            var shown = available.Where(album => text.Length == 0 || SoundtrackQueries.Normalize(album.Title + " " + album.Artist).Contains(text, StringComparison.Ordinal)).ToArray();
            var cards = new List<Control>();
            if (shown.Length == 0)
                place.AddChild(ui.Label(available.Length == 0 ? T("No quedan álbumes por asociar en tu biblioteca musical.", "Your music library has no albums left to associate.")
                    : T("Ningún álbum coincide.", "No album matches."), 19, 400, ui.Dim, 28, wrap: true, name: "SoundtrackLibraryEmpty"));
            var grid = new GridContainer { Columns = 2, MouseFilter = MouseFilterEnum.Ignore };
            grid.AddThemeConstantOverride("h_separation", ui.Pi(12));
            grid.AddThemeConstantOverride("v_separation", ui.Pi(12));
            place.AddChild(grid);
            var covers = new List<(PrismPicture, MusicAlbum)>();
            foreach (var album in shown)
            {
                var tick = new PrismTick(ui, chosen.Contains(album.Id));
                var (row, cover, _) = AlbumRow(ui, $"SoundtrackLibraryAlbum{album.Id}", album.Title, (album.Artist.Length > 0 ? album.Artist + " · " : "") + SongCount(album.TrackCount), 72, 12, album.Id, 19, 14, 12, tick);
                SetWide(row);
                MarkListRow(ui, row, tick.On);
                row.Pressed += () =>
                {
                    if (!chosen.Remove(album.Id))
                        chosen.Add(album.Id);
                    tick.On = chosen.Contains(album.Id);
                    MarkListRow(ui, row, tick.On);
                    Update();
                };
                grid.AddChild(row);
                cards.Add(row);
                covers.Add((cover, album));
            }
            if (shown.Length % 2 == 1)
                grid.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
            LoadAlbumCovers(covers);
            SetFocusRows(null, [[close], [query], .. cards.Chunk(2), [apply]]);
        }
    }

    /// <summary>Moves an album from a game to another one, chosen by its cover.</summary>
    private void ShowSoundtrackMove(LauncherProfile active, GameEntry game, MusicAlbum album, Control opener, Action<long, string> done)
    {
        var (window, ui, column, close) = CreateSoundtrackBox("SoundtrackMoveDialog", T("Pasar a otro juego", "Move to another game"), opener);
        var games = _library.ListAll(active.Id).Where(other => other.Id != game.Id).OrderBy(other => other.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
        var card = ui.Panel(ui.Contrast ? ui.Card : new Color("#221C3A"), 16, 0, null, 18, 14);
        column.AddChild(card);
        var line = ui.Row(16);
        card.AddChild(line);
        line.AddChild(AlbumArt(ui, 64, 12, album.Id, LoadAlbumArt(album.Cover ?? album.Cd)).Art);
        var texts = ui.Column();
        SetWide(texts);
        line.AddChild(texts);
        texts.AddChild(ui.Label(album.Title, 26, 700, line: 35, cut: true));
        texts.AddChild(ui.Label(T($"Pasará al juego que elijas y dejará de estar en {game.Title}.", $"It moves to the game you choose and is no longer in {game.Title}."), 18, 400, ui.Dim, 26, cut: true));
        // A long library is filtered by name.
        LineEdit? query = null;
        if (games.Length > 12)
        {
            query = ui.Input("SoundtrackMoveQuery", placeholder: T("Filtrar tus juegos", "Filter your games"));
            column.AddChild(query);
        }
        var scroll = ui.Scroll("SoundtrackMoveScroll", bar: false);
        column.AddChild(ScrollRoom(ui, scroll));
        var place = ui.Column(0, "SoundtrackMoveGames");
        var inset = ui.Inset(place, 6, 6, 6, 6);
        SetWide(inset);
        scroll.AddChild(inset);
        var foot = ui.Row();
        foot.Alignment = BoxContainer.AlignmentMode.End;
        column.AddChild(foot);
        var apply = ui.Button("SoundtrackMoveApply", T("Pasar", "Move"), "check", PrismButton.Main);
        foot.AddChild(apply);
        GameEntry? chosen = games.FirstOrDefault();
        var rows = new List<(PrismCard Row, GameEntry Game)>();
        if (query is not null)
            query.TextChanged += _ => Fill();
        Fill();
        apply.Pressed += () =>
        {
            if (chosen is not { } target)
                return;
            _database.Music.MoveGameLink(game.Id, album.Id, target.Id);
            window.Dialog.Hide();
            done(0, T($"«{album.Title}» ahora está en «{target.Title}».", $"\"{album.Title}\" is now in \"{target.Title}\"."));
        };
        OpenFullScreenWindow(window.Dialog, rows.Count > 0 ? rows[0].Row : close);

        void Mark()
        {
            foreach (var (row, other) in rows)
                MarkListRow(ui, row, other.Id == chosen?.Id);
            apply.Disabled = chosen is null;
            apply.Text = chosen is null ? T("Pasar", "Move") : T($"Pasar a {Short(chosen.Title)}", $"Move to {Short(chosen.Title)}");
        }

        static string Short(string text) => text.Length > 48 ? text[..47].TrimEnd() + "…" : text;

        void Fill()
        {
            EmptyBox(place);
            rows.Clear();
            string text = SoundtrackQueries.Normalize(query?.Text ?? "");
            var shown = games.Where(other => text.Length == 0 || SoundtrackQueries.Normalize(other.Title + " " + other.Platform).Contains(text, StringComparison.Ordinal)).ToArray();
            if (shown.Length == 0)
                place.AddChild(ui.Label(games.Length == 0 ? T("No hay otros juegos en tu biblioteca.", "There are no other games in your library.") : T("Ningún juego coincide.", "No game matches."), 19, 400, ui.Dim, 28));
            var grid = new GridContainer { Columns = 2, MouseFilter = MouseFilterEnum.Ignore };
            grid.AddThemeConstantOverride("h_separation", ui.Pi(12));
            grid.AddThemeConstantOverride("v_separation", ui.Pi(12));
            place.AddChild(grid);
            foreach (var other in shown)
            {
                var row = new PrismCard($"SoundtrackMoveGame{other.Id}") { AccessibilityName = $"{other.Title}. {other.Platform}", TooltipText = other.Title };
                SetWide(row);
                row.Pad(ui, 14, 10, 14, 10);
                var content = ui.Row(16);
                row.Content.AddChild(content);
                content.AddChild(GamePicture(ui, other.Id, 44, 65, 8, 128));
                var words = ui.Column(2);
                words.Alignment = BoxContainer.AlignmentMode.Center;
                SetWide(words);
                content.AddChild(words);
                words.AddChild(ui.Label(other.Title, 19, 700, line: 27, cut: true));
                words.AddChild(ui.Label(other.Platform, 16, 400, ui.Dim, 23, cut: true));
                row.Pressed += () =>
                {
                    chosen = other;
                    Mark();
                    apply.GrabFocus();
                };
                grid.AddChild(row);
                rows.Add((row, other));
            }
            if (shown.Length % 2 == 1)
                grid.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
            if (chosen is null || shown.All(other => other.Id != chosen.Id))
                chosen = shown.FirstOrDefault();
            Mark();
            SetFocusRows(null, [[close], query is null ? [] : [query], .. rows.Select(item => (Control)item.Row).Chunk(2), [apply]]);
        }
    }

    private void ShowSoundtrackSearch(LauncherProfile active, GameEntry game, Action returnTo, Action<IReadOnlyList<long>> finished) =>
        ShowSoundtrackSearch(active, new SoundtrackTarget(game.Title, game.Platform, game, SoundtrackQueries.For(game, _database.Metadata.GetDetails(game.Id))), returnTo, finished);

    /// <summary>
    /// Searches YouTube Music albums and YouTube playlists, official or not, shows the songs of the selected one and
    /// imports the marked ones once confirmed. Closing it runs <paramref name="returnTo"/>.
    /// </summary>
    private void ShowSoundtrackSearch(LauncherProfile active, SoundtrackTarget target, Action returnTo, Action<IReadOnlyList<long>> finished, Action<MusicImportFrom>? importTabs = null)
    {
        var game = target.Game;
        bool musicSearch = target.Music;
        var searcher = Soundtracks;
        StopSoundtrackPreview();
        string platformCaption = target.Platform.Trim().Length > 0 ? " · " + target.Platform.Trim() : "";
        var (window, ui, column, close) = CreateSoundtrackBox("SoundtrackSearch", musicSearch ? T("Importar música", "Import music")
            : T("Buscar banda sonora", "Find soundtrack") + (game is null ? $" · {target.Title}{platformCaption}" : ""), GetViewport().GuiGetFocusOwner());
        CancellationTokenSource? running = null;
        Action after = returnTo;
        LineEdit query = null!;
        window.Dialog.PopupHide += () =>
        {
            running?.Cancel();
            StopSoundtrackPreview();
        };

        // As a part of the import window, the other ways to import stay at its left.
        List<Button> tabs = [];
        Button install = null!, deno = null!;
        var status = ui.Label("", 17, 400, ui.Soft, 24, wrap: true, name: "SoundtrackStatus");
        var tool = ui.Column(0, "MusicImportTool");
        if (importTabs is not null)
        {
            ((Control)window.Dialog.FindChild("Box", true, false)).CustomMinimumSize = ui.V(1500, 860);
            var parted = ui.Row(28);
            parted.SizeFlagsVertical = SizeFlags.ExpandFill;
            column.AddChild(parted);
            tabs = MusicImportTabs(ui, parted, MusicImportFrom.Music, next =>
            {
                if (next == MusicImportFrom.Music)
                {
                    query.GrabFocus();
                    return;
                }
                after = () => importTabs(next);
                window.Dialog.Hide();
            });
            column = ui.Column(18);
            SetWide(column);
            parted.AddChild(column);
            (install, deno) = AddYouTubeTool(window.Dialog, tool, status, _ => { }, ui);
        }

        // ---- What to look for ----
        var line = ui.Row(12);
        column.AddChild(line);
        query = ui.Input("SoundtrackQuery", musicSearch ? "" : target.Queries.FirstOrDefault() ?? target.Title, musicSearch ? T("Canción, álbum o artista", "Song, album or artist") : "");
        var field = ui.Field(T("Qué buscar", "What to look for"), query);
        SetWide(field);
        line.AddChild(field);
        var find = ui.Button("SoundtrackSearchButton", T("Cancelar", "Cancel"), "search", PrismButton.Main, 56);
        // It keeps its width while it changes between searching and cancelling.
        find.CustomMinimumSize = new Vector2(find.GetCombinedMinimumSize().X, find.CustomMinimumSize.Y);
        find.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        line.AddChild(find);

        // The other names of the game, and its console: some games have another soundtrack on each one.
        var options = ui.Row(28);
        var names = new List<Button>();
        var queries = target.Queries.GroupBy(text => System.Text.RegularExpressions.Regex.Replace(text, @"\s+(original soundtrack|soundtrack|OST|サウンドトラック)$", "",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase), StringComparer.OrdinalIgnoreCase).Select(group => (Name: group.Key, Query: group.First())).ToArray();
        if (!musicSearch && queries.Length > 1)
        {
            var (group, flow) = ChipGroup(ui, T("Otros nombres del juego", "Other names of the game"), "SoundtrackNames");
            SetWide(group);
            options.AddChild(group);
            for (int index = 0; index < queries.Length; index++)
            {
                var chip = ui.Chip($"SoundtrackName{index}", queries[index].Name, index == 0);
                flow.AddChild(chip);
                names.Add(chip);
            }
        }
        else
            options.AddChild(PrismUi.Spring());
        string consoleName = SoundtrackPlatforms.QueryName(target.Platform);
        bool hasConsole = !musicSearch && consoleName.Length > 0;
        var useConsole = new PrismCard("SoundtrackUsePlatform", ui.Ph(46)) { ToggleMode = true, ButtonPressed = true, SizeFlagsVertical = SizeFlags.ShrinkEnd, Visible = hasConsole,
            AccessibilityName = T($"Tener en cuenta la consola ({consoleName})", $"Take the console into account ({consoleName})") };
        ui.Paint(useConsole, Colors.Transparent, null, ui.Text, 14, 0, 0, 0);
        var consoleRow = ui.Row(14);
        useConsole.Content.AddChild(consoleRow);
        consoleRow.AddChild(ui.Label(useConsole.AccessibilityName, 18));
        var consoleSwitch = new PrismSwitch(ui, true);
        consoleRow.AddChild(consoleSwitch);
        useConsole.Toggled += on => consoleSwitch.On = on;
        options.AddChild(useConsole);
        if (names.Count > 0 || hasConsole)
            column.AddChild(options);
        else
            options.QueueFree();

        // ---- The results, and the songs of the one selected ----
        var parts = ui.Row(24);
        parts.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.AddChild(parts);
        var left = ui.Column(4);
        SetWide(left);
        left.SizeFlagsStretchRatio = 1.15f;
        parts.AddChild(left);
        left.AddChild(ui.Label(T("Resultados", "Results"), 20, 700, ui.Soft, 28));
        var scroll = ui.Scroll("SoundtrackResultsScroll", bar: false);
        left.AddChild(ScrollRoom(ui, scroll));
        var results = ui.Column(10, "SoundtrackResults");
        var inset = ui.Inset(results, 6, 6, 6, 6);
        SetWide(inset);
        scroll.AddChild(inset);
        var side = ui.Panel(ui.Contrast ? ui.Card : new Color("#221C3A"), 18, 0, null, 20, 20);
        side.Name = "SoundtrackSide";
        SetWide(side);
        parts.AddChild(side);
        var sheet = ui.Column(8);
        side.AddChild(sheet);
        var head = ui.Row(16);
        sheet.AddChild(head);
        var coverPlace = new Control { CustomMinimumSize = ui.V(92, 92), MouseFilter = MouseFilterEnum.Ignore };
        head.AddChild(coverPlace);
        var words = ui.Column();
        words.Alignment = BoxContainer.AlignmentMode.Center;
        SetWide(words);
        head.AddChild(words);
        var chosenTitle = ui.Label("", 26, 700, line: 35, wrap: true, name: "SoundtrackResultTitle");
        chosenTitle.MaxLinesVisible = 2;
        chosenTitle.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        words.AddChild(chosenTitle);
        var detail = ui.Label("", 18, 400, ui.Dim, 26, cut: true, name: "SoundtrackDetail");
        words.AddChild(detail);
        var songScroll = ui.Scroll("SoundtrackTracksScroll", bar: false);
        sheet.AddChild(ScrollRoom(ui, songScroll));
        var songs = ui.Column(6, "SoundtrackTracks");
        var songInset = ui.Inset(songs, 6, 6, 6, 6);
        SetWide(songInset);
        songScroll.AddChild(songInset);

        if (importTabs is not null)
            column.AddChild(tool);
        var foot = ui.Row(12);
        column.AddChild(foot);
        status.MaxLinesVisible = 2;
        status.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        SetWide(status);
        foot.AddChild(status);
        var preview = ui.Button("SoundtrackPreview", T("Escuchar vista previa", "Play preview"), "prism-run");
        foot.AddChild(preview);
        var import = ui.Button("SoundtrackImport", T("Importar", "Import"), "import", PrismButton.Main);
        foot.AddChild(import);
        AddFinish(window, ui, () => (import, T("Importar", "Import")));

        var candidates = new List<SoundtrackCandidate>();
        var rows = new List<(PrismCard Row, PrismPicture Cover, Label About, PrismTick Tick)>();
        var songRows = new List<PrismCard>();
        var chosen = new HashSet<string>(StringComparer.Ordinal);
        var loaded = new Dictionary<string, MusicAlbumProposal>(StringComparer.Ordinal);
        IReadOnlyDictionary<string, long> inLibrary = new Dictionary<string, long>();
        var linked = game is null ? new HashSet<long>() : _database.Music.GameAlbums(game.Id).Select(album => album.Id).ToHashSet();
        int generation = 0, selected = -1, song = 0;

        for (int index = 0; index < names.Count; index++)
        {
            int own = index;
            names[index].Pressed += () =>
            {
                for (int at = 0; at < names.Count; at++)
                    ui.MarkChip(names[at], at == own);
                query.Text = queries[own].Query;
                Search();
            };
        }
        query.TextSubmitted += _ => Search();
        find.Pressed += () =>
        {
            if (running is not null && candidates.Count == 0)
                running.Cancel();
            else
                Search();
        };
        preview.Pressed += () =>
        {
            if (_soundtrackPreview is { Active: true })
            {
                StopSoundtrackPreview();
                Say("");
                Update();
            }
            else
                Preview();
        };
        import.Pressed += ConfirmImport;
        ShowSide();
        Wire();
        Update();
        if (musicSearch)
            Say(T("Lo que importes se guarda en Álbumes.", "What you import goes to Albums."));
        // Closing leads back, or to what was imported.
        OpenPrismPage(window, query, () => after());
        if (!musicSearch)
            Search();
        return;

        SoundtrackCandidate? Current() => selected >= 0 && selected < candidates.Count ? candidates[selected] : null;
        bool Alive() => IsInstanceValid(status) && status.IsInsideTree() && window.Dialog.Visible;
        bool Known(SoundtrackCandidate candidate) => game is not null && inLibrary.TryGetValue(candidate.Url, out long id) && linked.Contains(id);
        ISoundtrackProvider Provider() => searcher.Providers[0];

        void Say(string text)
        {
            if (!IsInstanceValid(status))
                return;
            status.Text = status.TooltipText = text;
        }

        CancellationToken Begin()
        {
            running?.Cancel();
            running = new CancellationTokenSource();
            return running.Token;
        }

        void End(CancellationToken token)
        {
            if (running is not null && running.Token == token)
                running = null;
            if (Alive())
                Update();
        }

        void Wire()
        {
            var cards = rows.Select(item => (Control)item.Row).ToList();
            var tracks = songRows.Cast<Control>().ToList();
            var second = names.Cast<Control>().ToList();
            if (hasConsole)
                second.Add(useConsole);
            SetFocusRows(null, [[close], [query, find], second]);
            LinkFocus(cards, vertical: true);
            LinkFocus(tracks, vertical: true);
            LinkFocus([preview, import], vertical: false);
            static void Go(Control from, Godot.Side to, Control goal) => from.SetFocusNeighbor(to, from.GetPathTo(goal));
            Control low = cards.Count > 0 ? cards[Math.Clamp(selected, 0, cards.Count - 1)] : import;
            Control high = second.Count > 0 ? second[0] : query;
            foreach (var control in second.Count > 0 ? second : [query, find])
                Go(control, Godot.Side.Bottom, low);
            Go(close, Godot.Side.Top, close);
            if (tabs.Count > 0)
            {
                LinkFocus(tabs.Cast<Control>().ToList(), vertical: true);
                foreach (var tab in tabs)
                    Go(tab, Godot.Side.Right, query);
                Go(tabs[0], Godot.Side.Top, close);
                Go(query, Godot.Side.Left, tabs[1]);
                Go(close, Godot.Side.Left, tabs[1]);
                if (install.Visible)
                {
                    LinkFocus([install, deno], vertical: false);
                    foreach (var button in new[] { install, deno })
                    {
                        Go(button, Godot.Side.Top, low);
                        Go(button, Godot.Side.Bottom, import);
                    }
                    Go(install, Godot.Side.Left, tabs[1]);
                }
            }
            foreach (var card in cards)
            {
                Go(card, Godot.Side.Left, tabs.Count > 0 ? tabs[1] : card);
                Go(card, Godot.Side.Right, tracks.Count > 0 ? tracks[0] : preview);
            }
            if (cards.Count > 0)
            {
                Go(cards[0], Godot.Side.Top, high);
                Go(cards[^1], Godot.Side.Bottom, tabs.Count > 0 && install.Visible ? install : import);
            }
            foreach (var track in tracks)
            {
                Go(track, Godot.Side.Left, low);
                Go(track, Godot.Side.Right, track);
            }
            if (tracks.Count > 0)
            {
                Go(tracks[0], Godot.Side.Top, second.Count > 0 ? second[^1] : find);
                Go(tracks[^1], Godot.Side.Bottom, preview);
            }
            Go(preview, Godot.Side.Left, low);
            Go(import, Godot.Side.Right, import);
            foreach (var button in new[] { preview, import })
            {
                Go(button, Godot.Side.Top, tracks.Count > 0 ? tracks[^1] : cards.Count > 0 ? cards[^1] : high);
                Go(button, Godot.Side.Bottom, button);
            }
        }

        void Update()
        {
            var candidate = Current();
            bool searching = running is not null && candidates.Count == 0;
            find.Text = searching ? T("Cancelar", "Cancel") : T("Buscar", "Search");
            find.Icon = UniversalIcons.Get(searching ? "prism-close" : "search", ui.Pi(24));
            bool playing = _soundtrackPreview is { Active: true };
            preview.Text = playing ? T("Detener vista previa", "Stop preview") : T("Escuchar vista previa", "Play preview");
            preview.Icon = UniversalIcons.Get(playing ? "pause" : "prism-run", ui.Pi(24));
            preview.Disabled = !playing && (candidate is null || songRows.Count == 0);
            // With nothing marked, the selected result is the one imported.
            import.Disabled = chosen.Count == 0 && (candidate is null || Known(candidate));
            import.Text = chosen.Count == 0 ? T("Importar", "Import") : chosen.Count == 1 ? T("Importar 1 elegida", "Import 1 chosen") : T($"Importar {chosen.Count} elegidas", $"Import {chosen.Count} chosen");
        }

        string Line(SoundtrackCandidate candidate)
        {
            int? count = loaded.TryGetValue(candidate.Url, out var album) ? album.Tracks.Count : candidate.Album?.Tracks.Count ?? candidate.TrackCount;
            var words = new List<string>();
            if (inLibrary.TryGetValue(candidate.Url, out long id))
                words.Add(game is not null && linked.Contains(id) ? T("Ya asociada", "Already associated") : T("Ya en la biblioteca", "Already in the library"));
            else
            {
                words.Add(candidate.Official ? T("Oficial", "Official") : T("No oficial", "Unofficial"));
                words.Add(candidate.Source == SoundtrackSource.YouTubeMusicAlbum ? "YouTube Music" : "YouTube");
            }
            if (count is { } number)
                words.Add(SongCount(number));
            return string.Join(" · ", words);
        }

        async void Search()
        {
            string text = query.Text.Trim();
            if (text.Length == 0)
            {
                Say(T("Escribe qué buscar.", "Type what to look for."));
                return;
            }
            if (!YouTube.Backend.Available && SoundtrackSearchOverride is null)
            {
                Say(T("Hace falta yt-dlp: instálalo en Música › Importar música", "yt-dlp is needed: install it in Music › Import music"));
                return;
            }
            var token = Begin();
            int search = ++generation;
            StopSoundtrackPreview();
            candidates.Clear();
            chosen.Clear();
            rows.Clear();
            EmptyBox(results);
            selected = -1;
            ShowSide();
            Wire();
            Update();
            Say(T($"Buscando «{text}» en YouTube Music y YouTube…", $"Searching YouTube Music and YouTube for \"{text}\"…"));
            try
            {
                var progress = new Progress<string>(step =>
                {
                    // Progress is posted later; once the search has ended it must not replace the result or the error.
                    if (Alive() && search == generation && running?.Token == token)
                        Say(step.StartsWith("album ", StringComparison.Ordinal)
                            ? T($"Leyendo álbumes de YouTube Music ({step[6..]})…", $"Reading YouTube Music albums ({step[6..]})…")
                            : step == "playlists" ? T("Buscando listas de YouTube…", "Searching YouTube playlists…")
                            : T("Buscando álbumes de YouTube Music…", "Searching YouTube Music albums…"));
                });
                var found = musicSearch
                    ? await searcher.SearchMusicAsync(text, 10, progress, token)
                    : await searcher.SearchAsync(text, target.Title, 8, progress, token, hasConsole && useConsole.ButtonPressed ? target.Platform : null);
                if (!Alive() || search != generation)
                    return;
                candidates.AddRange(found);
                inLibrary = _database.Music.AlbumsBySource(candidates.Select(candidate => candidate.Url));
                for (int index = 0; index < candidates.Count; index++)
                    AddResult(index, search);
                Say(candidates.Count == 0
                    ? musicSearch ? T("No se encontraron álbumes ni listas. Prueba otros términos.", "No albums or playlists were found. Try other words.")
                        : T("No se encontraron bandas sonoras. Prueba otros términos u otro nombre.", "No soundtracks were found. Try other words or another name.")
                    : T($"{candidates.Count} resultado(s). Nada se importa sin tu confirmación.", $"{candidates.Count} result(s). Nothing is imported without your confirmation."));
                if (candidates.Count > 0)
                {
                    rows[0].Row.GrabFocus();
                    if (selected != 0)
                        ShowCandidate(0);
                }
            }
            catch (OperationCanceledException)
            {
                if (search == generation)
                    Say(T("Búsqueda cancelada.", "Search cancelled."));
            }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception
                or ArgumentException or HttpRequestException)
            {
                GD.Print($"Soundtrack search failed: {error.Message}");
                Say(T($"La búsqueda falló: {error.Message}", $"The search failed: {error.Message}"));
            }
            finally { End(token); }
        }

        void AddResult(int index, int search)
        {
            var candidate = candidates[index];
            var tick = new PrismTick(ui, false);
            var (row, cover, about) = AlbumRow(ui, $"SoundtrackResult{index}", candidate.Title, Line(candidate), 64, 12, index, 19, 14, 10, tick);
            row.TooltipText = candidate.Artist.Length > 0 ? $"{candidate.Title}\n{candidate.Artist}" : candidate.Title;
            if (Known(candidate))
                row.Modulate = new Color(1, 1, 1, 0.6f);
            MarkListRow(ui, row, false);
            row.FocusEntered += () =>
            {
                if (selected != index)
                    ShowCandidate(index);
            };
            row.Pressed += () =>
            {
                if (Known(candidate))
                    return;
                if (!chosen.Remove(candidate.Url))
                    chosen.Add(candidate.Url);
                tick.On = chosen.Contains(candidate.Url);
                MarkListRow(ui, row, tick.On);
                Update();
            };
            results.AddChild(row);
            rows.Add((row, cover, about, tick));
            LoadThumbnail(index, search);
        }

        async void LoadThumbnail(int index, int search)
        {
            if (candidates[index].Covers.Count == 0)
                return;
            byte[]? bytes;
            try { bytes = (await YouTubeMusic.FirstImageAsync(YouTube.Backend, candidates[index].Covers, CancellationToken.None))?.Bytes; }
            catch (Exception error) when (error is IOException or HttpRequestException or TaskCanceledException) { return; }
            if (search != generation || index >= rows.Count || !IsInstanceValid(rows[index].Cover) || VideoThumbnail(bytes, 256) is not { } texture)
                return;
            rows[index].Cover.Show(texture);
            rows[index].Cover.Visible = true;
            if (index == selected)
                ShowCover();
        }

        void ShowCover()
        {
            EmptyBox(coverPlace);
            var shown = selected >= 0 && selected < rows.Count && rows[selected].Cover is { Visible: true } cover ? cover.Texture : null;
            coverPlace.AddChild(AlbumArt(ui, 92, 12, Math.Max(0, selected), shown).Art);
        }

        void ShowSide()
        {
            var candidate = Current();
            head.Visible = candidate is not null;
            songRows.Clear();
            EmptyBox(songs);
            songScroll.ScrollVertical = 0;
            song = 0;
            if (candidate is null)
                return;
            ShowCover();
            chosenTitle.Text = candidate.Title;
            detail.Text = Line(candidate);
            var facts = new List<string>();
            if (candidate.Artist.Length > 0)
                facts.Add(T($"Artista o canal: {candidate.Artist}", $"Artist or channel: {candidate.Artist}"));
            facts.Add(candidate.Official
                ? T("Lanzamiento oficial: álbum de YouTube Music con todas las canciones en canales oficiales de artista. Puede ser un arreglo de otro artista; comprueba las canciones.",
                    "Official release: a YouTube Music album with every song on official artist channels. It can be another artist's arrangement; check the songs.")
                : T("Sin evidencia de que sea oficial.", "No evidence that it is official."));
            if (candidate.Variants.Count > 0)
                facts.Add(T($"Versión alternativa: {string.Join(", ", candidate.Variants)}", $"Alternative version: {string.Join(", ", candidate.Variants)}"));
            facts.Add(candidate.Url);
            side.TooltipText = string.Join("\n", facts);
            if ((candidate.Album ?? loaded.GetValueOrDefault(candidate.Url)) is not { } album)
            {
                songs.AddChild(ui.Label(T("Cargando canciones…", "Loading songs…"), 18, 400, ui.Dim, 26, name: "SoundtrackLoading"));
                return;
            }
            foreach (var track in album.Tracks)
            {
                int at = songRows.Count;
                var row = SongRow(ui, $"SoundtrackTrack{at}", at + 1, track.Title + (track.Artist.Length > 0 && track.Artist != album.Artist ? " — " + track.Artist : ""), track.DurationMs);
                row.FocusEntered += () =>
                {
                    MarkSong(ui, songRows[song], false);
                    song = at;
                    MarkSong(ui, row, true);
                };
                row.Pressed += Preview;
                songs.AddChild(row);
                songRows.Add(row);
            }
            if (songRows.Count > 0)
                MarkSong(ui, songRows[0], true);
        }

        async void ShowCandidate(int index)
        {
            selected = index;
            var candidate = candidates[index];
            ShowSide();
            Wire();
            Update();
            if (candidate.Album is not null || loaded.ContainsKey(candidate.Url))
                return;
            var token = Begin();
            try { loaded[candidate.Url] = await Provider().ReadAsync(candidate, token); }
            catch (OperationCanceledException) { return; }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                GD.Print($"Soundtrack list unavailable: {error.Message}");
                if (Alive() && Current() == candidate && songs.FindChild("SoundtrackLoading", true, false) is Label loading)
                {
                    loading.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                    loading.Text = T($"No se pudieron leer las canciones: {error.Message}", $"The songs could not be read: {error.Message}");
                }
                return;
            }
            finally { End(token); }
            if (!Alive())
                return;
            int at = candidates.IndexOf(candidate);
            if (at >= 0)
                rows[at].About.Text = Line(candidate);
            if (Current() != candidate)
                return;
            ShowSide();
            Wire();
            Update();
        }

        async void Preview()
        {
            if (Current() is not { } candidate || (candidate.Album ?? loaded.GetValueOrDefault(candidate.Url)) is not { } album || song >= album.Tracks.Count
                || YouTubeLinks.VideoId(album.Tracks[song].Path) is not { } id)
                return;
            var track = album.Tracks[song];
            Say(T($"Preparando la vista previa de «{track.Title}»…", $"Preparing the preview of \"{track.Title}\"…"));
            var token = Begin();
            try
            {
                string location = await YouTube.Backend.ResolveAudioAsync(id, token);
                if (!Alive())
                    return;
                if (_music.Playing)
                    _music.Pause();
                _soundtrackPreview ??= CreatePreviewPlayer();
                Say(_soundtrackPreview.Open(location, loop: false)
                    ? T($"Vista previa: «{track.Title}». Nada se ha importado.", $"Preview: \"{track.Title}\". Nothing has been imported.")
                    : T("La vista previa no se pudo reproducir.", "The preview could not be played."));
            }
            catch (OperationCanceledException) { }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                GD.Print($"Soundtrack preview failed: {error.Message}");
                Say(T($"La vista previa falló: {error.Message}", $"The preview failed: {error.Message}"));
            }
            finally { End(token); }
        }

        void ConfirmImport()
        {
            var picked = candidates.Where(candidate => chosen.Contains(candidate.Url)).ToArray();
            if (picked.Length == 0 && Current() is { } only)
                picked = [only];
            if (picked.Length == 0)
                return;
            int known = picked.Count(candidate => inLibrary.ContainsKey(candidate.Url));
            string list = string.Join("\n", picked.Select(candidate =>
            {
                int? count = loaded.TryGetValue(candidate.Url, out var read) ? read.Tracks.Count : candidate.Album?.Tracks.Count ?? candidate.TrackCount;
                return "• " + candidate.Title + (count is { } number ? $" ({SongCount(number)})" : "");
            }));
            string question = game is not null
                ? T($"¿Importar y asociar con «{game.Title}»?", $"Import and associate with \"{game.Title}\"?")
                : musicSearch ? T("¿Importar en Álbumes?", "Import into Albums?")
                : T($"¿Importar como banda sonora de «{target.Title}»{platformCaption}?", $"Import as the soundtrack of \"{target.Title}\"{platformCaption}?");
            ConfirmMusic(import, "SoundtrackImportConfirm",
                T($"{question}\n{list}" + (known > 0 ? $"\n{known} ya está(n) en la biblioteca: no se duplicará(n)." : ""),
                  $"{question}\n{list}" + (known > 0 ? $"\n{known} already in the library: not duplicated." : "")),
                () => Import(picked));
        }

        async void Import(IReadOnlyList<SoundtrackCandidate> picked)
        {
            var token = Begin();
            var proposals = new List<MusicAlbumProposal>();
            var existingIds = new List<long>();
            try
            {
                for (int index = 0; index < picked.Count; index++)
                {
                    var candidate = picked[index];
                    if (inLibrary.TryGetValue(candidate.Url, out long existing))
                    {
                        if (game is not null)
                            _database.Music.LinkGame(game.Id, existing);
                        // An album already kept joins this game's versions unless it already belongs to a game.
                        if (!musicSearch && _database.Music.Album(existing) is { GameTitle: null, Section: MusicSection.Soundtracks })
                            _database.Music.SetGame(existing, target.Title, target.Platform);
                        existingIds.Add(existing);
                        continue;
                    }
                    Say(T($"Leyendo «{candidate.Title}» ({index + 1} de {picked.Count})…", $"Reading \"{candidate.Title}\" ({index + 1} of {picked.Count})…"));
                    var album = loaded.GetValueOrDefault(candidate.Url) ?? await Provider().ReadAsync(candidate, token);
                    album = await YouTubeMusic.WithCover(YouTube.Backend, album, candidate.Covers, token);
                    // A game's soundtrack is proposed as a game soundtrack, and ordinary music as an album; the user still
                    // confirms it. A soundtrack remembers its game and console, so one game's versions are shown together.
                    proposals.Add(musicSearch
                        ? album with { Suggested = album.Suggested.Section() == MusicSection.Albums ? album.Suggested : MusicKind.Album }
                        : album with { Suggested = target.Kind, GameTitle = target.Title, GamePlatform = target.Platform });
                }
            }
            catch (OperationCanceledException)
            {
                Say(T("Importación cancelada. No se importó nada nuevo.", "Import cancelled. Nothing new was imported."));
                return;
            }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                GD.Print($"Soundtrack import failed: {error.Message}");
                Say(T($"No se pudo leer: {error.Message}", $"It could not be read: {error.Message}"));
                return;
            }
            finally { End(token); }
            if (!Alive())
                return;
            IReadOnlyList<long> stored = [];
            if (proposals.Count == 0)
            {
                Finish();
                return;
            }
            ShowMusicClassification(import, proposals, Finish, ids =>
            {
                stored = ids;
                if (game is not null)
                    foreach (long id in ids)
                        _database.Music.LinkGame(game.Id, id);
                GD.Print($"YouTube {(musicSearch ? "albums" : "soundtracks")} imported: {ids.Count + existingIds.Count}");
            }, musicSearch ? MusicSection.Albums : MusicSection.Soundtracks);

            void Finish()
            {
                after = () => finished([.. stored, .. existingIds]);
                window.Dialog.Hide();
            }
        }
    }
}
