using Godot;
using ProjectLauncher.Core;

/// <summary>The rest of the menu: collections, music, videos, the message board and the options with the settings.</summary>
public partial class ProfilesScreen
{
    // ---- Collections (the SD card menu) -------------------------------------------------------------------------------

    private sealed class WiiCollections(WiiDeck deck, string start = "") : WiiPage(deck)
    {
        public override bool Night => true;
        private sealed record Shelf(string Key, string Name, IReadOnlyList<GameEntry> Games);
        private List<Shelf>? _shelves;
        private int _page;

        public override string HintKey => _page.ToString();
        public override string Music => WiiSounds.Shop;
        public override Func<WiiDeck, WiiPage> Again()
        {
            string kept = Canvas.Selected;
            return deck => new WiiCollections(deck, kept) { Origin = Origin };
        }

        public override void Entered()
        {
            bool first = _shelves is null;
            Read();
            if (first)
                Canvas.Choose(start.Length > 0 ? start : "c0");
            if (Canvas.Selected.StartsWith('c') && int.TryParse(Canvas.Selected[1..], out int at))
                _page = Math.Clamp(at, 0, _shelves!.Count) / 12;
        }

        private void Read()
        {
            var games = Deck.Tiles.Where(tile => !tile.Own).Select(tile => tile.Game!).ToList();
            _shelves = [];
            if (Deck.Profile is null)
                return;
            var library = Deck.Data.Library.ListAll(Deck.ProfileId);
            if (library.Where(game => game.Personal.Favorite).ToArray() is { Length: > 0 } favourites)
                _shelves.Add(new("favourites", T("Favoritos", "Favourites"), favourites));
            foreach (var own in Deck.Data.UserCollections.List(Deck.ProfileId))
                _shelves.Add(new("own" + own.Id, own.Name, Deck.Data.UserCollections.Games(Deck.ProfileId, own, library)));
            foreach (var platform in games.GroupBy(game => game.Platform).OrderByDescending(group => group.Count()))
                _shelves.Add(new("platform" + platform.Key, platform.Key, [.. platform]));
        }

        private int Pages => (_shelves!.Count + 1 + 11) / 12;
        public override bool Turn(int step)
        {
            if (_page + step < 0 || _page + step >= Pages)
                return false;
            _page += step;
            if (Canvas.Selected.StartsWith('c'))
                Canvas.Choose("c" + _page * 12);
            return true;
        }

        public override bool Move(int x, int y)
        {
            bool shelf = Canvas.Selected.StartsWith('c') && int.TryParse(Canvas.Selected[1..], out int at) && at % 4 == (x > 0 ? 3 : 0);
            return x != 0 && shelf && Turn(x) || base.Move(x, y);
        }

        private void New() => Screen.ShowCollectionEditor(Deck.ProfileId, Canvas, null, _ => Read());

        public override void Draw(WiiCanvas canvas)
        {
            var ink = canvas.Ink;
            canvas.Stripes(true);
            for (int slot = 0; slot < 12; slot++)
            {
                int index = _page * 12 + slot;
                var at = new Vector2(120 + slot % 4 * 304, 72 + slot / 4 * 170);
                var area = new Rect2(at, new Vector2(288, 158));
                if (index > _shelves!.Count)
                {
                    WiiMenu.Empty(canvas, at, true);
                    continue;
                }
                string key = "c" + index;
                if (index == _shelves.Count)
                {
                    float light = canvas.Warm(key, canvas.Target(key, area, T("Nueva colección", "New collection"), New));
                    canvas.Fill(area, 22, ink.Contrast ? Colors.Black : new Color("333335"));
                    canvas.Edge(area.Grow(-2 - light * 2), 20, 4 + 4 * light, light > 0.3f ? ink.Accent : ink.Contrast ? Colors.White : new Color("8b9099"));
                    canvas.Text(at.X + 144, at.Y + 62, "+", 64, Colors.White, WiiAlign.Middle, bold: true);
                    canvas.Text(at.X + 144, at.Y + 122, T("Nueva colección", "New collection"), 25, Colors.White, WiiAlign.Middle, bold: true, max: 260);
                    continue;
                }
                var shelf = _shelves[index];
                float warm = canvas.Warm(key, canvas.Target(key, area, $"{shelf.Name}, {shelf.Games.Count}", () => Deck.Open(new WiiMenu(Deck, "", (shelf.Name, Tiles(shelf))) { Origin = key }), WiiCue.Open));
                // Its first four games, four times smaller.
                if (Deck.Face("shelf:" + shelf.Key, new Vector2(288, 158), canvas.Pixels, !Deck.Still && Deck.Look.Motion == WiiMotion.Always, face =>
                    {
                        face.Fill(new Rect2(0, 0, 288, 158), 0, new Color("26282c"));
                        for (int part = 0; part < Math.Min(4, shelf.Games.Count); part++)
                        {
                            // One alone fills the square; two or three leave no holes.
                            bool one = shelf.Games.Count == 1;
                            using var _ = face.Group(one ? 0 : part % 2 * 144, one ? 0 : part / 2 * 79, one ? 1 : 0.5f);
                            WiiArt.IconOf(Deck, face, shelf.Games[part], Deck.Clock + part * 1.7, Deck.Channel(shelf.Games[part].Id, WiiPart.Icon));
                        }
                        face.Fill(new Rect2(0, 112, 288, 46), 0, new Color(0, 0, 0, 0.72f));
                    }) is { } picture)
                    canvas.Picture(picture, area.Grow(-1), 21, new Rect2(0, 0, 1, 1));
                canvas.Text(at.X + 144, at.Y + 133, shelf.Name, 27, Colors.White, WiiAlign.Middle, bold: true, max: 264);
                canvas.Edge(area.Grow(-2 - warm * 2), 20 - warm * 2, 4 + 4 * warm, warm > 0.3f ? ink.Accent : ink.Edge);
            }
            WiiMenu.Bar(canvas, true);
            canvas.Text(720, 634, $"{_page + 1} / {Pages}", 40, Colors.White, WiiAlign.Middle, bold: true);
            canvas.Text(720, 720, T("Menú de colecciones", "Collections Menu"), 38, Colors.White, WiiAlign.Middle);
            canvas.Round("wii", 130, 694, 138, T("Menú Wii", "Wii Menu"), () => Deck.Close(), face => face.Text(0, 0, "Wii", 40, ink.Contrast ? Colors.White : new Color("8b9099"), WiiAlign.Middle, bold: true), WiiCue.Back);
            canvas.Round("help", 1310, 694, 138, T("Ayuda", "Help"), () => Deck.Say(T("Tus colecciones, los favoritos y cada plataforma. Pulsa una para ver sus canales.", "Your collections, the favourites and each platform. Press one to see its channels.")),
                face => face.Text(0, 0, "?", 52, ink.Contrast ? Colors.White : new Color("8b9099"), WiiAlign.Middle, bold: true));
            if (_page < Pages - 1)
                canvas.Arrow("next", true, 1366, 268, T("Página siguiente", "Next page"), () => Turn(1), Deck.Clock);
            if (_page > 0)
                canvas.Arrow("previous", false, 10, 268, T("Página anterior", "Previous page"), () => Turn(-1), Deck.Clock);
        }

        private IReadOnlyList<WiiTile> Tiles(Shelf shelf) => [.. shelf.Games.Select(game => new WiiTile("g" + game.Id, game.Title, game))];
    }

    // ---- The music channel ----------------------------------------------------------------------------------------------

    private sealed class WiiRecords : WiiPage
    {
        private sealed record Record(string Key, string Title, string About, Func<IReadOnlyList<long>> Songs, string? Cover, long Game);
        private readonly long _game;
        private readonly List<Record> _records = [];
        private int _at;
        private float _shown;
        private bool _opened;

        public WiiRecords(WiiDeck deck, long game = 0, string at = "") : base(deck)
        {
            _game = game;
            var music = deck.Data.Music;
            if (deck.Profile is not null)
            {
                var albums = game > 0 ? music.GameAlbums(game) : music.Albums();
                if (game == 0 && music.FavoriteTracks(deck.ProfileId) is { Count: > 0 } favourites)
                    _records.Add(new("favourites", T("Favoritas", "Favourites"), Songs(favourites.Count, 0), () => [.. favourites], null, 0));
                _records.AddRange(albums.OrderBy(album => album.GameTitle ?? album.Title, StringComparer.CurrentCultureIgnoreCase)
                    .Select(album => new Record("album" + album.Id, album.Title, Songs(album.TrackCount, album.DurationMs), () => [.. music.Tracks(album.Id).Select(track => track.Id)], album.Cover ?? album.Cd, album.Id)));
                if (game == 0)
                    _records.AddRange(music.Playlists(deck.ProfileId).Where(list => list.TrackCount > 0).Select(list => new Record("list" + list.Id, list.Name, Songs(list.TrackCount, 0),
                        () => [.. music.PlaylistTracks(list.Id).Select(track => track.Id)], list.Image, 0)));
            }
            string start = at.Length > 0 ? at : Screen._music.Album is { } playing ? "album" + playing.Id : "";
            _shown = _at = Math.Max(0, _records.FindIndex(record => record.Key == start));
        }

        private string Songs(int count, long length)
        {
            string songs = count == 1 ? T("1 canción", "1 song") : T($"{count} canciones", $"{count} songs");
            var time = TimeSpan.FromMilliseconds(length);
            return length < 60_000 ? songs : songs + " · " + (time.TotalHours >= 1 ? $"{(int)time.TotalHours} h {time.Minutes} min" : $"{time.Minutes} min");
        }

        public override string HintKey => _at.ToString();
        public override string Music => WiiSounds.Mii;
        public override string? ExtraName => T("Abrir Música", "Open Music");
        public override string Spoken => _records.Count == 0 ? T("Sin música todavía", "No music yet") : $"{_records[_at].Title}. {Canvas.SelectedLabel}";
        public override Func<WiiDeck, WiiPage> Again()
        {
            string kept = _records.Count > 0 ? _records[_at].Key : "";
            return deck => new WiiRecords(deck, _game, kept) { Origin = Origin };
        }

        public override void Entered()
        {
            if (!_opened)
                Canvas.Choose("play");
            _opened = true;
        }

        public override bool Extra()
        {
            Screen.ShowMusic(Deck.Profile!, Deck.Return());
            return true;
        }

        public override void Tick(double delta)
        {
            float to = _at;
            // Round the end, by the short way.
            if (Math.Abs(to - _shown) > _records.Count / 2f && _records.Count > 2)
                _shown += to > _shown ? _records.Count : -_records.Count;
            _shown = Deck.Still ? to : Mathf.Lerp(_shown, to, 1 - MathF.Exp(-(float)delta * 9));
        }

        public override bool Turn(int step)
        {
            if (_records.Count < 2)
                return false;
            _at = Wrap(_at + step, _records.Count);
            return true;
        }

        public override bool Move(int x, int y) => x != 0 && Canvas.Selected == "disc" ? Turn(x) : base.Move(x, y);

        private bool Mine => _records.Count > 0 && Screen._music.Active && _playing == _records[_at].Key || Screen._music is { Active: true, Album: { } album } && _records.Count > 0 && _records[_at].Key == "album" + album.Id;
        private string _playing = "";

        private void Play()
        {
            if (_records.Count == 0)
            {
                Extra();
                return;
            }
            if (Mine)
            {
                Screen._music.Toggle();
                return;
            }
            var songs = _records[_at].Songs();
            if (songs.Count == 0)
                return;
            _playing = _records[_at].Key;
            Screen._music.Play(songs);
        }

        private Texture2D? Cover(Record record) => record.Cover is { } media ? Deck.Picture("cover:" + media, () => Screen.LoadAlbumArt(media)) : null;

        public override void Draw(WiiCanvas canvas)
        {
            var (ink, full) = (canvas.Ink, canvas.Full);
            canvas.Fill(full, 0, ink.Paper);
            var curve = new List<Vector2> { new(570, full.Position.Y) };
            for (int step = 0; step <= 20; step++)
                curve.Add(new Vector2(570, 0).BezierInterpolate(new(760, 0), new(860, 84), new(1100, 84), step / 20f));
            curve.AddRange([new(full.End.X, 84), new(full.End.X, full.Position.Y)]);
            if (full.Position.Y > -1)
                curve.RemoveAt(0);
            canvas.Shape([.. curve], ink.Contrast ? new Color("222222") : ink.Head);
            canvas.Text(1400, 44, T("Canal Música", "Music Channel"), 34, Colors.White, WiiAlign.Right);
            canvas.Foot(610);
            if (_records.Count == 0)
            {
                WiiArt.Disc(canvas, null, 720, 262, 190, (float)Deck.Clock * 0.4f);
                canvas.Text(720, 520, T("Sin música todavía", "No music yet"), 46, ink.Strong, WiiAlign.Middle, bold: true);
                canvas.Text(720, 574, T("Impórtala desde Música.", "Import it from Music."), 28, ink.Soft, WiiAlign.Middle);
            }
            else
            {
                // The two at the sides first, then the one in front.
                foreach (int step in new[] { -2, 2, -1, 1, 0 })
                {
                    int whole = (int)MathF.Round(_shown);
                    float off = whole + step - _shown;
                    if (_records.Count < 3 && (whole + step < 0 || whole + step >= _records.Count) || Math.Abs(off) > 1.8f)
                        continue;
                    var record = _records[Wrap(whole + step, _records.Count)];
                    float near = Math.Max(0, 1 - Math.Abs(off)), radius = Mathf.Lerp(123, 198, near), x = 720 + off * 440;
                    bool playing = Screen._music.Playing && (record.Key == _playing || Screen._music.Album is { } on && record.Key == "album" + on.Id);
                    float seen = Math.Clamp(2.2f - Math.Abs(off) * 1.2f, 0, 1);
                    using var _ = canvas.Group(alpha: seen);
                    canvas.Shadow(new Rect2(x - radius, 270 - radius, radius * 2, radius * 2), radius, 14, 0.25f);
                    WiiArt.Disc(canvas, Cover(record), x, 270, radius, playing && !Deck.Still ? (float)Deck.Clock * 0.9f : 0, Color.FromHsv(Math.Abs(record.Key.GetHashCode() % 360) / 360f, 0.45f, 0.75f));
                }
                var chosen = _records[_at];
                float warm = canvas.Warm("disc", canvas.Target("disc", new Rect2(522, 72, 396, 396), chosen.Title, Play));
                if (warm > 0)
                    canvas.Ring(720, 270, 204, 6, ink.Accent with { A = warm });
                canvas.Text(720, 526, chosen.Title, 46, ink.Strong, WiiAlign.Middle, bold: true, max: 1100);
                string about = Mine && Screen._music.Track is { } track ? $"♪ {track.Title} · {MusicTime(Screen._music.PositionMs)}" : chosen.About;
                canvas.Text(720, 580, about, 30, ink.Soft, WiiAlign.Middle, max: 1100);
                if (_records.Count > 1)
                {
                    canvas.Arrow("previous", false, 72, 220, T("Disco anterior", "Previous record"), () => Turn(-1), Deck.Clock);
                    canvas.Arrow("next", true, 1328, 220, T("Disco siguiente", "Next record"), () => Turn(1), Deck.Clock);
                }
            }
            canvas.Pill("menu", 250, 652, 430, 110, _game > 0 ? T("Volver", "Back") : T("Menú Wii", "Wii Menu"), 42, () => Deck.Close(_game > 0 ? 1 : 9), WiiCue.Back);
            canvas.Pill("play", 760, 652, 430, 110, _records.Count == 0 ? T("Abrir Música", "Open Music") : Mine && Screen._music.Playing ? T("Pausa", "Pause") : T("Reproducir", "Play"), 42, Play, WiiCue.Big);
        }
    }

    // ---- The video channel ------------------------------------------------------------------------------------------------

    private sealed class WiiFilms : WiiPage
    {
        private readonly List<(GameVideo Video, GameEntry Game)> _videos;
        private readonly string _start;
        private int _page;
        private bool _opened;

        public WiiFilms(WiiDeck deck, long selected = 0) : base(deck)
        {
            var games = deck.Tiles.Where(tile => !tile.Own).ToDictionary(tile => tile.Game!.Id, tile => tile.Game!);
            _videos = deck.Profile is null ? [] : [.. deck.Data.Videos.All().Where(video => games.ContainsKey(video.GameId)).Select(video => (video, games[video.GameId])).OrderBy(item => item.Item2.Title, StringComparer.CurrentCultureIgnoreCase)];
            int at = Math.Max(0, _videos.FindIndex(item => item.Video.Id == selected));
            (_page, _start) = (at / 6, "v" + at);
        }

        private int Pages => Math.Max(1, (_videos.Count + 5) / 6);
        private int At => Canvas.Selected.StartsWith('v') && int.TryParse(Canvas.Selected[1..], out int at) && at < _videos.Count ? at : -1;
        public override GameEntry? Game => At >= 0 ? _videos[At].Game : null;
        public override string HintKey => _page.ToString();
        public override string Music => WiiSounds.Photo;
        public override string? ExtraName => Game is null ? null : T("Opciones", "Options");
        public override Func<WiiDeck, WiiPage> Again()
        {
            long kept = At >= 0 ? _videos[At].Video.Id : 0;
            return deck => new WiiFilms(deck, kept) { Origin = Origin };
        }

        public override void Entered()
        {
            if (!_opened)
                Canvas.Choose(_videos.Count > 0 ? _start : "menu");
            _opened = true;
        }

        public override bool Turn(int step)
        {
            if (_page + step < 0 || _page + step >= Pages)
                return false;
            _page += step;
            if (At >= 0)
                Canvas.Choose("v" + _page * 6);
            return true;
        }

        public override bool Move(int x, int y) => x != 0 && At >= 0 && At % 3 == (x > 0 ? 2 : 0) && Turn(x) || base.Move(x, y);

        private void Play(int at) => Deck.Open(new WiiFilm(Deck, _videos, at) { Origin = "v" + at });

        public override void Draw(WiiCanvas canvas)
        {
            var ink = canvas.Ink;
            canvas.Fill(canvas.Full, 0, ink.Contrast ? ["000000", "000000"] : ["f5a94f", "ec8430"]);
            var dark = ink.Contrast ? Colors.White : new Color("4a2408");
            canvas.Text(70, 60, T("Canal Vídeos", "Video Channel"), 46, dark, bold: true);
            canvas.Text(1370, 60, _videos.Count == 1 ? T("1 vídeo", "1 video") : T($"{_videos.Count} vídeos", $"{_videos.Count} videos"), 30, dark, WiiAlign.Right);
            if (_videos.Count == 0)
                canvas.Words(720, 290, 900, T("Todavía no hay vídeos. Se añaden desde las opciones de cada juego.", "There are no videos yet. They are added from the options of each game."), 34, dark, 3);
            for (int slot = 0; slot < 6 && _page * 6 + slot < _videos.Count; slot++)
            {
                int at = _page * 6 + slot;
                var (video, game) = _videos[at];
                var middle = new Vector2(299 + slot % 3 * 421, 224 + slot / 3 * 250);
                string key = "v" + at;
                float warm = canvas.Warm(key, canvas.Target(key, new Rect2(middle - new Vector2(187, 112), new Vector2(374, 224)), $"{video.Title}, {game.Title}", () => Play(at), WiiCue.Open));
                using var _ = canvas.Group(middle.X, middle.Y, 1 + 0.05f * warm, Mathf.DegToRad((slot is 0 or 4 ? -1.8f : slot is 1 or 3 ? 1.2f : slot == 2 ? 2 : -1.4f) * (1 - warm)));
                var paper = new Rect2(-187, -112, 374, 224);
                canvas.Shadow(paper, 3, 10, 0.3f);
                canvas.Fill(paper, 3, ink.Contrast ? Colors.Black : Colors.White);
                var place = new Rect2(-175, -100, 350, 162);
                canvas.Fill(place, 0, new Color("26282c"));
                if ((Deck.Picture("video:" + video.Id, () => VideoThumbnail(video.Thumbnail, 480)) ?? Deck.Art(game, 512, ResourceKind.Background, ResourceKind.Card, ResourceKind.FrontCover)) is { } still)
                    canvas.Picture(still, place);
                canvas.Text(0, 88, video.Title, 25, ink.Text, WiiAlign.Middle, max: 344);
                if (warm > 0.02f || ink.Contrast)
                    canvas.Edge(paper.Grow(-2), 3, 3 + 4 * warm, ink.Accent with { A = ink.Contrast ? 1 : warm });
            }
            canvas.Foot(650);
            canvas.Pill("menu", 250, 682, 430, 96, T("Menú Wii", "Wii Menu"), 38, () => Deck.Close(9), WiiCue.Back);
            canvas.Pill("play", 760, 682, 430, 96, T("Reproducir", "Play"), 38, () => { if (_videos.Count > 0) Play(_page * 6); }, WiiCue.Big);
            if (_page < Pages - 1)
                canvas.Arrow("next", true, 1372, 300, T("Página siguiente", "Next page"), () => Turn(1), Deck.Clock);
            if (_page > 0)
                canvas.Arrow("previous", false, 4, 300, T("Página anterior", "Previous page"), () => Turn(-1), Deck.Clock);
        }
    }

    /// <summary>A video on the whole screen; its buttons go away while nobody moves.</summary>
    private sealed class WiiFilm(WiiDeck deck, IReadOnlyList<(GameVideo Video, GameEntry Game)> queue, int start) : WiiPage(deck)
    {
        private const double Rest = 3;
        private int _at = start;
        private double _idle;
        private float _chrome = 1;
        private bool _ended, _playing;

        private LauncherVideo Video => Screen._video;
        private bool Shown => _idle < Rest || _ended || !Video.Playing;
        public override bool HidesHints => true;
        public override string Music => "";
        public override string HintKey => $"film{_at}{Shown}";
        public override string Spoken => $"{queue[_at].Video.Title}. {Canvas.SelectedLabel}";
        /// <summary>Another screen returns to the list, not to a video that would start by itself.</summary>
        public override Func<WiiDeck, WiiPage> Again()
        {
            long video = queue[_at].Video.Id;
            return deck => new WiiFilms(deck, video);
        }

        public override void Entered()
        {
            Video.Finished += Ended;
            Canvas.Choose("pause");
            Play(_at);
        }

        public override void Left()
        {
            Video.Finished -= Ended;
            if (_playing)
                Video.Stop();
            _playing = false;
        }

        private void Ended()
        {
            _ended = true;
            Screen._music.ResumeAfterVideo();
            Deck.Redraw();
        }

        private void Play(int index)
        {
            _at = Wrap(index, queue.Count);
            (_ended, _playing, _idle) = (false, true, 0);
            var preferences = Deck.Data.GetVideoPreferences(Deck.ProfileId);
            Video.Volume = preferences.Volume;
            Video.Play(queue[_at].Video, preferences.Height);
        }

        public override void Tick(double delta)
        {
            _idle += delta;
            // A window over the menu holds the video.
            if (_playing && Video.Playing && Screen._windowLayer.Count > 0)
                Video.Pause();
            _chrome = Mathf.MoveToward(_chrome, Shown ? 1 : 0, Deck.Still ? 1 : (float)delta * 4);
            Deck.Redraw();
        }

        public override bool Woken()
        {
            bool asleep = !Shown;
            _idle = 0;
            return asleep;
        }

        public override bool Turn(int step)
        {
            Video.SeekBy(step * 10_000);
            return false;
        }

        private void NextSubtitle()
        {
            int[] choices = [-1, .. Video.Subtitles.Select(item => item.Id).Where(id => id >= 0)];
            if (choices.Length == 1)
            {
                Deck.Say(T("Este vídeo no tiene subtítulos.", "This video has no subtitles."));
                return;
            }
            Video.Subtitle = choices[(Array.IndexOf(choices, Video.Subtitle) + 1) % choices.Length];
            Deck.Say(Video.Subtitle < 0 ? T("Sin subtítulos", "Subtitles off") : Video.Subtitles.First(item => item.Id == Video.Subtitle).Name);
        }

        public override void Draw(WiiCanvas canvas)
        {
            var (ink, full) = (canvas.Ink, canvas.Full);
            canvas.Fill(full, 0, Colors.Black);
            if (Video.Texture is { } picture && !_ended)
                canvas.Fit(picture, full);
            string? state = Video.Error is not null ? T("No se pudo reproducir el vídeo.", "The video could not be played.") : _ended ? T("Fin del vídeo", "End of the video") : Video.Loading ? T("Cargando…", "Loading…") : null;
            if (state is not null)
                canvas.Text(720, 340, state, 38, Colors.White, WiiAlign.Middle);
            if (_chrome < 0.01f)
                return;
            using var _ = canvas.Group(0, (1 - _chrome) * 190, alpha: _chrome);
            canvas.Foot(640);
            canvas.Text(70, 672, queue[_at].Video.Title, 26, ink.Strong, bold: true, max: 700);
            string at = MusicTime(Video.PositionMs) + (Video.LengthMs > 0 ? " / " + MusicTime(Video.LengthMs) : "");
            canvas.Text(1370, 672, at, 26, ink.Strong, WiiAlign.Right, bold: true);
            float part = _ended ? 1 : Video.LengthMs > 0 ? Math.Clamp(Video.PositionMs / (float)Video.LengthMs, 0, 1) : 0;
            canvas.Fill(new Rect2(70, 694, 1300, 8), 4, ink.Contrast ? Colors.White : new Color("9aa0a8"));
            canvas.Fill(new Rect2(70, 694, Math.Max(8, 1300 * part), 8), 4, ink.Accent);
            canvas.Pill("back", 70, 716, 230, 76, T("Volver", "Back"), 30, () => Deck.Close(), WiiCue.Back);
            canvas.Pill("less", 330, 716, 150, 76, "−10 s", 30, () => Video.SeekBy(-10_000));
            canvas.Pill("pause", 500, 716, 230, 76, _ended ? T("Repetir", "Again") : Video.Playing ? T("Pausa", "Pause") : T("Seguir", "Resume"), 30, () => { if (_ended) Play(_at); else Video.Toggle(); });
            canvas.Pill("more", 750, 716, 150, 76, "+10 s", 30, () => Video.SeekBy(10_000));
            canvas.Pill("next", 920, 716, 210, 76, T("Siguiente", "Next"), 30, () => Play(_at + 1), WiiCue.Page);
            canvas.Pill("subtitles", 1150, 716, 220, 76, T("Subtítulos", "Subtitles"), 30, NextSubtitle);
        }
    }

    // ---- The message board ------------------------------------------------------------------------------------------------

    private sealed class WiiBoard(WiiDeck deck, DateOnly? day = null) : WiiPage(deck)
    {
        private enum View { Board, Letter, Month, Note }
        private DateOnly _day = day ?? DateOnly.FromDateTime(DateTime.Now), _month;
        private View _view;
        private WiiNote? _note;
        private List<(GameEntry? Game, string Title, TimeSpan Time)> _played = [];
        private IReadOnlyList<WiiNote> _notes = [];
        private HashSet<DateOnly> _marked = [];
        private int _downloads;
        private double _since, _swept = 1;
        private int _way;

        private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);
        public override string Music => WiiSounds.News;
        public override string HintKey => $"{_view}{_day}";
        public override Func<WiiDeck, WiiPage> Again()
        {
            var kept = _day;
            return deck => new WiiBoard(deck, kept) { Origin = Origin };
        }

        public override void Entered()
        {
            Read();
            Canvas.Choose("letter");
        }

        public override void Tick(double delta) => (_since, _swept) = (_since + delta, Math.Min(1, _swept + delta * 3.4));

        private IReadOnlyList<SessionRecord> History() => Deck.Profile is null ? [] : Deck.Data.Sessions.History(Deck.ProfileId, limit: 2000);

        private void Read()
        {
            var games = Deck.Tiles.Where(tile => !tile.Own).ToDictionary(tile => tile.Game!.Id, tile => tile.Game!);
            _played = [.. History().Where(session => DateOnly.FromDateTime(session.LaunchedAt.LocalDateTime) == _day).GroupBy(session => session.GameId)
                .Select(group => (games.GetValueOrDefault(group.Key), group.First().Title, TimeSpan.FromTicks(group.Sum(session => session.Duration?.Ticks ?? 0)))).OrderByDescending(item => item.Item3)];
            _notes = Deck.Profile is null ? [] : Deck.Data.Wii.Notes(Deck.ProfileId, _day, _day);
            _downloads = Deck.Profile is null || _day != Today ? 0 : Screen.DownloadCards(Deck.Profile).Count(card => card.State is DownloadState.Active or DownloadState.Pending);
        }

        private void Go(DateOnly day)
        {
            if (day > Today)
                return;
            _way = day > _day ? 1 : -1;
            (_day, _swept) = (day, Deck.Still ? 1 : 0);
            Read();
        }

        public override bool Turn(int step)
        {
            if (_view == View.Month)
            {
                Month(_month.AddMonths(step));
                return true;
            }
            if (_view != View.Board || step > 0 && _day >= Today)
                return false;
            Go(_day.AddDays(step));
            return true;
        }

        private void Month(DateOnly month)
        {
            _month = new DateOnly(month.Year, month.Month, 1);
            var last = _month.AddMonths(1).AddDays(-1);
            _marked = [.. History().Select(session => DateOnly.FromDateTime(session.LaunchedAt.LocalDateTime)).Where(day => day >= _month && day <= last),
                .. Deck.Profile is null ? [] : Deck.Data.Wii.Notes(Deck.ProfileId, _month, last).Select(note => note.Day)];
        }

        private void Show(View view, string choose)
        {
            (_view, _since) = (view, 0);
            Canvas.Choose(choose);
        }

        public override bool Back()
        {
            if (_view == View.Board)
                return false;
            Show(View.Board, _view == View.Month ? "calendar" : _view == View.Note && _note is { } note ? "note" + note.Id : "letter");
            return true;
        }

        private void Write()
        {
            var (window, ui, column, close) = Screen.CreateMusicBox("WiiNote", T("Nueva nota", "New note"), Canvas, 820);
            var text = ui.Input("WiiNoteText", "", T("Escribe tu nota", "Write your note"));
            text.MaxLength = WiiStore.MaxNote;
            column.AddChild(ui.Field(Deck.Day(_day.ToDateTime(default)), text));
            var (status, apply) = MusicFoot(ui, column, "WiiNoteStatus", T("Guardar", "Save"), "check");
            void Save()
            {
                if (text.Text.Trim().Length == 0)
                {
                    status.Text = T("La nota está vacía.", "The note is empty.");
                    return;
                }
                Deck.Data.Wii.AddNote(Deck.ProfileId, _day, text.Text.Trim());
                window.Dialog.Hide();
                Read();
                Deck.Sounds?.Play(WiiCue.Letter);
            }
            apply.Pressed += Save;
            text.TextSubmitted += _ => Save();
            SetFocusRows(null, [close], [text], [apply]);
            Screen.OpenFullScreenWindow(window.Dialog, text);
        }

        public override void Draw(WiiCanvas canvas)
        {
            if (_view == View.Month)
            {
                DrawMonth(canvas);
                return;
            }
            canvas.Asleep = _view != View.Board;
            DrawBoard(canvas);
            canvas.Asleep = false;
            if (_view == View.Board)
                return;
            canvas.Fill(canvas.Full, 0, new Color(0.157f, 0.172f, 0.196f, 0.45f * (float)Math.Min(1, _since * 5)));
            float land = Deck.Still ? 1 : (float)Math.Min(1, _since / 0.35);
            using var _ = canvas.Group(720, 395 - (1 - land) * (1 - land) * 760);
            if (_view == View.Letter)
                DrawLetter(canvas);
            else
                DrawNote(canvas);
        }

        private void DrawBoard(WiiCanvas canvas)
        {
            var (ink, full) = (canvas.Ink, canvas.Full);
            canvas.Fill(full, 0, ink.Contrast ? ["000000", "000000"] : ["f7f8f9", "e4e7ea"]);
            using (canvas.Group((1 - (float)_swept) * (1 - (float)_swept) * _way * 900))
            {
                if (_played.FirstOrDefault() is { Title: not null } most)
                    Paper(canvas, "most", new Rect2(200, 110, 300, 190), -5, new Color("ffffff"), $"{most.Title}, {Time(most.Time)}", () => { if (most.Game is { } game) Deck.Open(new WiiInside(Deck, "g" + game.Id) { Origin = "most" }); }, own =>
                    {
                        var place = new Rect2(own.Position + new Vector2(9, 9), new Vector2(282, 136));
                        canvas.Fill(place, 0, new Color("3b4048"));
                        if (most.Game is { } game && Deck.Art(game, 512, ResourceKind.Background, ResourceKind.Card, ResourceKind.FrontCover) is { } picture)
                            canvas.Picture(picture, place);
                        canvas.Text(own.GetCenter().X, own.End.Y - 23, most.Title, 25, ink.Text, WiiAlign.Middle, max: 276);
                    });
                Paper(canvas, "letter", new Rect2(605, 250, 240, 156), -2, Colors.White, T("Lo que has jugado", "What you played"), () =>
                {
                    Deck.Sounds?.Play(WiiCue.Letter);
                    Show(View.Letter, "close");
                }, own =>
                {
                    var line = ink.Contrast ? Colors.White : new Color("d3d6da");
                    canvas.Line([own.Position + new Vector2(3, 3), own.Position + new Vector2(120, 84), own.Position + new Vector2(237, 3)], 4, line);
                    canvas.Line([own.Position + new Vector2(3, 153), own.Position + new Vector2(88, 62)], 4, line);
                    canvas.Line([own.Position + new Vector2(237, 153), own.Position + new Vector2(152, 62)], 4, line);
                    canvas.Text(own.GetCenter().X, own.End.Y - 26, _day == Today ? T("Hoy", "Today") : Deck.Day(_day.ToDateTime(default)), 27, ink.Text, WiiAlign.Middle);
                });
                if (_downloads > 0)
                    Paper(canvas, "downloads", new Rect2(1010, 380, 260, 150), -3, new Color("d8f2fb"), T($"Descargas: {_downloads}", $"Downloads: {_downloads}"), () => Screen.ShowDownloads(Deck.Profile!, Deck.Return()), own =>
                    {
                        canvas.Text(own.GetCenter().X, own.Position.Y + 58, T("Descargas", "Downloads"), 30, ink.Text, WiiAlign.Middle, bold: true);
                        canvas.Text(own.GetCenter().X, own.Position.Y + 100, _downloads == 1 ? T("1 en curso", "1 running") : T($"{_downloads} en curso", $"{_downloads} running"), 27, ink.Text, WiiAlign.Middle);
                    });
                Rect2[] places = [new(985, 130, 280, 180), new(240, 390, 260, 170), new(640, 40, 260, 160), .. _downloads > 0 ? Array.Empty<Rect2>() : [new Rect2(1010, 380, 260, 160)]];
                float[] turns = [4, 3, -3, -4];
                for (int index = 0; index < Math.Min(places.Length, _notes.Count); index++)
                {
                    // The newest are the ones that fit.
                    var note = _notes[_notes.Count - 1 - index];
                    Paper(canvas, "note" + note.Id, places[index], turns[index], new Color("fff2a8"), T("Nota: ", "Note: ") + note.Text, () =>
                    {
                        _note = note;
                        Show(View.Note, "close");
                    }, own =>
                    {
                        canvas.Text(own.GetCenter().X, own.Position.Y + 42, T("Nota", "Note"), 28, ink.Text, WiiAlign.Middle, bold: true);
                        canvas.Words(own.GetCenter().X, own.Position.Y + 80, own.Size.X - 36, note.Text, 25, ink.Text, 3);
                    });
                }
            }
            canvas.Fill(new Rect2(full.Position.X, 640, full.Size.X, full.End.Y - 640), 0, ink.Contrast ? ["000000", "000000"] : ["e1e4e8", "c3c7ce"]);
            if (ink.Contrast)
                canvas.Fill(new Rect2(full.Position.X, 640, full.Size.X, 3), 0, Colors.White);
            canvas.Text(720, 726, Deck.Day(_day.ToDateTime(default)), 46, ink.Contrast ? Colors.White : new Color("6f737b"), WiiAlign.Middle, bold: true);
            canvas.Round("calendar", 120, 716, 112, T("Calendario", "Calendar"), () =>
            {
                Month(_day);
                Show(View.Month, "d" + _day.Day);
            }, WiiArt.Calendar);
            canvas.Round("write", 262, 716, 112, T("Nueva nota", "New note"), Write, WiiArt.Pen);
            canvas.Round("wii", 1320, 716, 112, T("Menú Wii", "Wii Menu"), () => Deck.Close(), face => face.Text(0, 0, "Wii", 34, ink.Contrast ? Colors.White : new Color("8b9099"), WiiAlign.Middle, bold: true), WiiCue.Back);
            canvas.Arrow("previous", false, 30, 290, T("Día anterior", "Previous day"), () => Turn(-1), Deck.Clock);
            if (_day < Today)
                canvas.Arrow("next", true, 1346, 290, T("Día siguiente", "Next day"), () => Turn(1), Deck.Clock);
        }

        /// <summary>A paper held by a pin.</summary>
        private static void Paper(WiiCanvas canvas, string key, Rect2 area, float turn, Color colour, string label, Action press, Action<Rect2> draw)
        {
            float warm = canvas.Warm(key, canvas.Target(key, area, label, press));
            using var _ = canvas.Group(area.GetCenter().X, area.GetCenter().Y, 1 + 0.06f * warm, Mathf.DegToRad(turn * (1 - 0.6f * warm)));
            var own = new Rect2(-area.Size / 2, area.Size);
            canvas.Shadow(own, 4, 12, 0.26f, 8);
            canvas.Fill(own, 4, canvas.Ink.Contrast ? Colors.Black : colour);
            draw(own);
            if (canvas.Ink.Contrast || warm > 0.02f)
                canvas.Edge(own.Grow(-1.5f), 4, 3 + 2 * warm, canvas.Ink.Accent with { A = canvas.Ink.Contrast ? 1 : warm });
            canvas.Dot(2, own.Position.Y + 3, 14, new Color(0, 0, 0, 0.2f));
            canvas.Dot(0, own.Position.Y, 13.5f, new Color("d8431f"));
            canvas.Dot(-3, own.Position.Y - 3, 6.5f, new Color("ffa37c"));
        }

        private string Time(TimeSpan time) => time > TimeSpan.Zero ? Screen.FormatPlayTime(time) : T("sin medir", "not measured");

        private void Sheet(WiiCanvas canvas, string title)
        {
            var (ink, sheet) = (canvas.Ink, new Rect2(-430, -345, 860, 690));
            canvas.Shadow(sheet, 12, 30, 0.4f, 16);
            canvas.Fill(sheet, 12, ink.Contrast ? Colors.Black : Colors.White);
            canvas.Fill(new Rect2(-430, -345, 860, 96), 12, ink.Head);
            canvas.Fill(new Rect2(-430, -300, 860, 51), 0, ink.Head);
            if (ink.Contrast)
                canvas.Edge(sheet, 12, 3, Colors.White);
            canvas.Text(0, -297, title, 38, Colors.White, WiiAlign.Middle, bold: true, max: 780);
        }

        private void DrawLetter(WiiCanvas canvas)
        {
            var ink = canvas.Ink;
            Sheet(canvas, _day == Today ? T("Lo que has jugado hoy", "What you played today") : Deck.Day(_day.ToDateTime(default)));
            if (_played.Count == 0)
                canvas.Words(0, -110, 640, _day == Today ? T("Hoy todavía no has jugado.", "You have not played today yet.") : T("Ese día no jugaste.", "You did not play that day."), 36, ink.Text, 3);
            else
            {
                float y = -196;
                foreach (var (_, title, time) in _played.Take(5))
                {
                    canvas.Text(-350, y, title, 34, ink.Text, max: 470);
                    canvas.Text(350, y, Time(time), 34, ink.Text, WiiAlign.Right);
                    canvas.Fill(new Rect2(-350, y + 34, 700, 3), 0, ink.Contrast ? Colors.White : new Color("d5dade"));
                    y += 74;
                }
                if (_played.Count > 5)
                    canvas.Text(-350, y, T($"y {_played.Count - 5} más", $"and {_played.Count - 5} more"), 27, ink.Soft);
                canvas.Text(-350, 200, "Total", 36, ink.Strong, bold: true);
                canvas.Text(350, 200, Time(TimeSpan.FromTicks(_played.Sum(item => item.Time.Ticks))), 36, ink.Strong, WiiAlign.Right, bold: true);
            }
            canvas.Pill("close", -380, 240, 270, 84, T("Volver", "Back"), 34, () => Back(), WiiCue.Back);
            canvas.Pill("statistics", 80, 240, 300, 84, T("Estadísticas", "Statistics"), 34, () => Screen.ShowStatistics(Deck.Profile!));
        }

        private void DrawNote(WiiCanvas canvas)
        {
            Sheet(canvas, T("Nota", "Note") + " · " + Deck.Day(_note!.Day.ToDateTime(default)));
            canvas.Words(0, -190, 720, _note.Text, _note.Text.Length > 220 ? 27 : 36, canvas.Ink.Text, _note.Text.Length > 220 ? 11 : 8);
            canvas.Pill("close", -380, 240, 270, 84, T("Volver", "Back"), 34, () => Back(), WiiCue.Back);
            canvas.Pill("remove", 80, 240, 300, 84, T("Quitar nota", "Remove note"), 34, () =>
            {
                Deck.Data.Wii.RemoveNote(Deck.ProfileId, _note!.Id);
                Read();
                Show(View.Board, "letter");
            });
        }

        private void DrawMonth(WiiCanvas canvas)
        {
            var ink = canvas.Ink;
            canvas.Fill(canvas.Full, 0, ink.Contrast ? Colors.Black : new Color("e9ebee"));
            var culture = Screen.PlayCulture();
            int lead = ((int)_month.DayOfWeek + 6) % 7, rows = (lead + DateTime.DaysInMonth(_month.Year, _month.Month) + 6) / 7;
            const float wide = 1060 / 7f;
            float tall = 566f / rows;
            for (int column = 0; column < 7; column++)
            {
                canvas.Fill(new Rect2(190 + column * wide, 34, wide, 46), 0, ink.Contrast ? new Color("333333") : new Color("8b9099"));
                string name = culture.DateTimeFormat.GetAbbreviatedDayName((DayOfWeek)((column + 1) % 7)).TrimEnd('.');
                canvas.Text(190 + (column + 0.5f) * wide, 57, char.ToUpper(name[0], culture) + name[1..], 27, Colors.White, WiiAlign.Middle);
            }
            for (int cell = 0; cell < rows * 7; cell++)
            {
                var day = _month.AddDays(cell - lead);
                var area = new Rect2(190 + cell % 7 * wide, 80 + cell / 7 * tall, wide, tall);
                bool inside = day.Month == _month.Month;
                canvas.Fill(area, 0, ink.Contrast ? Colors.Black : day == Today ? new Color("ffef8a") : Colors.White);
                canvas.Edge(area, 0, 2, ink.Contrast ? new Color("777777") : new Color("c9cdd3"));
                var colour = ink.Contrast ? inside ? Colors.White : new Color("777777") : !inside ? new Color("c4c8ce") : cell % 7 == 5 ? new Color("1f7fb0") : cell % 7 == 6 ? new Color("c8402f") : new Color("5c6067");
                canvas.Text(area.Position.X + 16, area.Position.Y + 28, day.Day.ToString(culture), 32, colour, bold: true);
                if (inside && _marked.Contains(day))
                    canvas.Dot(area.End.X - 26, area.Position.Y + 28, 9, ink.Accent);
                if (!inside || day > Today)
                    continue;
                float warm = canvas.Warm("d" + day.Day, canvas.Target("d" + day.Day, area, day.ToString("D", culture), () =>
                {
                    Go(day);
                    Show(View.Board, "letter");
                }));
                if (warm > 0.02f)
                    canvas.Edge(area.Grow(-3), 4, 7, ink.Accent with { A = warm });
            }
            canvas.Pill("close", 190, 682, 290, 88, T("Volver", "Back"), 36, () => Back(), WiiCue.Back);
            string month = _month.ToDateTime(default).ToString("MMMM yyyy", culture);
            canvas.Text(1250, 726, char.ToUpper(month[0], culture) + month[1..], 44, ink.Soft, WiiAlign.Right, bold: true);
            canvas.Arrow("previous", false, 60, 320, T("Mes anterior", "Previous month"), () => Turn(-1), Deck.Clock);
            canvas.Arrow("next", true, 1316, 320, T("Mes siguiente", "Next month"), () => Turn(1), Deck.Clock);
        }
    }

    // ---- The options and the settings ---------------------------------------------------------------------------------------

    /// <summary>The black pages of the options: the tab with the name and the word at the other side.</summary>
    private static void WiiBlack(WiiCanvas canvas, string title)
    {
        var (full, light) = (canvas.Full, new Color("f1f2f4"));
        canvas.Stripes(true, black: true);
        float width = WiiCanvas.Width(title, 36) + 110;
        canvas.Shape([new(70, 104), new(70, 60), new(78, 46), new(92, 44), new(70 + width - 60, 44), new(70 + width - 26, 54), new(70 + width - 6, 78), new(70 + width, 104)], canvas.Ink.Contrast ? new Color("333333") : light);
        canvas.Text(106, 75, title, 36, canvas.Ink.Contrast ? Colors.White : new Color("3c3f44"));
        canvas.Text(1370, 66, "Wii", 50, Colors.White, WiiAlign.Right, bold: true);
        foreach (float y in new[] { 102f, 638f })
            canvas.Fill(new Rect2(full.Position.X, y, full.Size.X, 5), 0, light);
    }

    private sealed class WiiOptions(WiiDeck deck) : WiiPage(deck)
    {
        public override bool Night => true;
        public override Func<WiiDeck, WiiPage> Again()
        {
            string? origin = Origin;
            return deck => new WiiOptions(deck) { Origin = origin };
        }
        private bool _opened;
        public override void Entered()
        {
            if (!_opened)
                Canvas.Choose("settings");
            _opened = true;
        }

        public override void Draw(WiiCanvas canvas)
        {
            WiiBlack(canvas, T("Opciones de Wii", "Wii Options"));
            Big("library", 190, T("Biblioteca de juegos", "Game library"), () => Screen.ShowLibrary(Deck.Profile!, returnTo: Deck.Return()), () =>
            {
                for (int index = 0; index < 4; index++)
                    canvas.Edge(new Rect2(-86 + index * 38, -54, 30, 108), 4, 7, canvas.Ink.Accent);
                using var _ = canvas.Group(84, 2, 1, -0.22f);
                canvas.Edge(new Rect2(-15, -54, 30, 108), 4, 7, canvas.Ink.Accent);
            });
            Big("settings", 750, T("Ajustes de la interfaz", "Interface settings"), () => Deck.Open(new WiiSettings(Deck) { Origin = "settings" }), () =>
            {
                // A spanner, as the one of the console.
                using var _ = canvas.Group(0, 0, 1, -0.75f);
                canvas.Line([new(-34, 0), new(82, 0)], 26, canvas.Ink.Accent);
                canvas.Line([.. Enumerable.Range(0, 25).Select(step => new Vector2(-62, 0) + Vector2.Right.Rotated(-2.35f + step * 4.7f / 24) * 30)], 22, canvas.Ink.Accent);
                canvas.Dot(82, 0, 13, canvas.Ink.Accent);
            });
            canvas.Pill("back", 120, 682, 300, 86, T("Volver", "Back"), 36, () => Deck.Close(), WiiCue.Back);

            void Big(string key, float x, string text, Action press, Action draw)
            {
                float warm = canvas.Warm(key, canvas.Target(key, new Rect2(x, 180, 500, 390), text, press, WiiCue.Open));
                using var _ = canvas.Group(x + 250, 375, 1 + 0.035f * warm);
                var own = new Rect2(-250, -195, 500, 390);
                canvas.Fill(own, 14, canvas.Ink.Card);
                canvas.Edge(own.Grow(-3), 12, 6 + 2 * warm, canvas.Ink.Accent);
                using (canvas.Group(0, -40, 1.25f))
                    draw();
                canvas.Text(0, 132, text, 38, canvas.Ink.Text, WiiAlign.Middle, max: 440);
            }
        }
    }

    private sealed class WiiSettings(WiiDeck deck) : WiiPage(deck)
    {
        public override bool Night => true;
        private WiiPreferences _look = deck.Look;
        private WiiMenu? _sample;
        private int _page;
        private const int Pages = 3;
        private double _since = -30;
        private bool _opened;

        public override string HintKey => _page.ToString();
        public override Func<WiiDeck, WiiPage> Again()
        {
            string? origin = Origin;
            return deck => new WiiSettings(deck) { Origin = origin };
        }

        public override void Entered()
        {
            if (!_opened)
                Canvas.Choose("row0");
            _opened = true;
        }

        private static T Next<T>(T value, int step) where T : struct, Enum => Enum.GetValues<T>()[Wrap(Convert.ToInt32(value) + step, Enum.GetValues<T>().Length)];

        private (string Name, string Value, Action<int> Turn)[] Rows() =>
        [
            (T("Color de la interfaz", "Interface colour"), new[] { T("Azul", "Blue"), T("Verde", "Green"), T("Rosa", "Pink"), T("Naranja", "Orange"), T("Violeta", "Violet") }[(int)_look.Colour], step => _look = _look with { Colour = Next(_look.Colour, step) }),
            (T("Fondo", "Background"), _look.Dark ? T("Oscuro", "Dark") : T("Claro", "Light"), _ => _look = _look with { Dark = !_look.Dark }),
            (T("Reloj", "Clock"), _look.Clock24 ? T("24 horas", "24 hours") : T("12 horas", "12 hours"), _ => _look = _look with { Clock24 = !_look.Clock24 }),
            (T("Nombre del canal", "Channel name"), _look.Names ? T("En un globo", "In a balloon") : T("Oculto", "Hidden"), _ => _look = _look with { Names = !_look.Names }),
            (T("El icono muestra", "The icon shows"), Screen.WiiShowName(_look.IconShows, WiiPart.Icon), step => _look = _look with { IconShows = Next(_look.IconShows, step) }),
            (T("La presentación muestra", "The presentation shows"), Screen.WiiShowName(_look.BannerShows, WiiPart.Banner), step => (_look, _since) = (_look with { BannerShows = Next(_look.BannerShows, step) }, Deck.Clock)),
            (T("Animar los canales", "Animate the channels"), new[] { T("Siempre", "Always"), T("Solo el elegido", "Only the chosen one"), T("Nunca", "Never") }[(int)_look.Motion], step => _look = _look with { Motion = Next(_look.Motion, step) }),
            (T("Color de la manita", "Hand colour"), new[] { T("Azul", "Blue"), T("Roja", "Red"), T("Verde", "Green"), T("Amarilla", "Yellow") }[(int)_look.Hand], step => _look = _look with { Hand = Next(_look.Hand, step) }),
            (T("Música de fondo", "Background music"), _look.Music ? T("Sí", "Yes") : "No", _ => _look = _look with { Music = !_look.Music }),
            (T("Sonidos", "Sounds"), _look.Sounds ? T("Sí", "Yes") : "No", _ => _look = _look with { Sounds = !_look.Sounds })
        ];

        public override bool Turn(int step)
        {
            if (_page + step is < 0 or >= Pages)
                return false;
            _page += step;
            if (Canvas.Selected.StartsWith("row"))
                Canvas.Choose("row" + _page * 4);
            return true;
        }

        public override bool Move(int x, int y)
        {
            if (x != 0 && Canvas.Selected.StartsWith("row"))
            {
                Rows()[int.Parse(Canvas.Selected[3..])].Turn(x);
                return true;
            }
            return base.Move(x, y);
        }

        private void Save()
        {
            if (Deck.Profile is not null && !Deck.Preview)
                Deck.Data.Wii.SavePreferences(Deck.ProfileId, _look);
            Deck.ApplyLook(_look);
            Deck.Say(T("Ajustes guardados.", "Settings saved."));
            Deck.Close();
        }

        public override void Draw(WiiCanvas canvas)
        {
            WiiBlack(canvas, T("Ajustes de la interfaz ", "Interface settings ") + (_page + 1));
            var rows = Rows();
            for (int index = _page * 4; index < Math.Min(rows.Length, _page * 4 + 4); index++)
            {
                var row = rows[index];
                canvas.Pill("row" + index, 70, 148 + index % 4 * 118, 680, 96, row.Name, 34, () => row.Turn(1), value: row.Value);
            }
            // The whole menu, small, with what is being chosen.
            _sample ??= new WiiMenu(Deck);
            var frame = new Vector2(1440, 810);
            var place = new Rect2(806, 180, 562, 316);
            // The presentation, while that is what is being chosen, starts again with each change.
            var shown = Canvas.Selected == "row5" ? Deck.Tiles.FirstOrDefault(tile => !tile.Own)?.Game : null;
            var stage = new Vector2(1440, 612);
            if (shown is not null && Deck.Face("sampleBanner", frame, canvas.Pixels * 562 / 1440, !Deck.Still, face => Deck.With(_look, () =>
                {
                    face.Fill(new Rect2(Vector2.Zero, frame), 0, new WiiInk(_look.Colour, _look.Dark, canvas.Ink.Contrast).Paper);
                    WiiArt.Presentation(Deck, face, shown, new Rect2(Vector2.Zero, stage), Deck.Still ? 30 : Deck.Clock - _since, null);
                })) is { } inside)
                canvas.Picture(inside, place, 16, new Rect2(0, 0, 1, 1));
            else if (shown is null && Deck.Face("sample", frame, canvas.Pixels * 562 / 1440, !Deck.Still, face => Deck.With(_look, () =>
                {
                    face.Ink = new WiiInk(_look.Colour, _look.Dark, canvas.Ink.Contrast);
                    if (face.Selected.Length == 0)
                        face.Choose(Deck.Tiles.ElementAtOrDefault(5)?.Name ?? "music");
                    _sample.Draw(face);
                    WiiPointer.Paint(face, new Vector2(600, 330), _look.Hand);
                })) is { } picture)
                canvas.Picture(picture, place, 16, new Rect2(0, 0, 1, 1));
            canvas.Edge(place, 16, 5, canvas.Ink.Edge);
            canvas.Text(1087, 534, shown is null ? T("Así se verá el menú", "How the menu will look") : T("Así se verá un canal", "How a channel will look"), 28, Colors.White, WiiAlign.Middle);
            canvas.Pill("back", 70, 682, 260, 84, T("Volver", "Back"), 34, () => Deck.Close(), WiiCue.Back);
            canvas.Pill("reset", 360, 682, 300, 84, T("Restablecer", "Reset"), 34, () => _look = WiiPreferences.Default);
            canvas.Pill("save", 690, 682, 260, 84, T("Guardar", "Save"), 34, Save, WiiCue.Big);
            for (int page = 0; page < Pages; page++)
            {
                var spot = new Rect2(1050 + page * 78, 692, 64, 64);
                int own = page;
                float warm = canvas.Warm("page" + page, canvas.Target("page" + page, spot, T($"Página {page + 1}", $"Page {page + 1}"), () => Turn(own - _page), WiiCue.Page));
                canvas.Fill(spot, 10, page == _page ? Colors.White : new Color("5c6067"));
                canvas.Text(spot.GetCenter().X, spot.GetCenter().Y, (page + 1).ToString(), 34, page == _page ? new Color("3c3f44") : Colors.White, WiiAlign.Middle, bold: true);
                if (warm > 0.02f)
                    canvas.Edge(spot.Grow(3), 12, 5, canvas.Ink.Accent with { A = warm });
            }
            bool more = _page < Pages - 1;
            canvas.Arrow(more ? "next" : "previous", more, 1318, 674, more ? T("Página siguiente", "Next page") : T("Página anterior", "Previous page"), () => Turn(more ? 1 : -1), Deck.Clock);
        }
    }
}
