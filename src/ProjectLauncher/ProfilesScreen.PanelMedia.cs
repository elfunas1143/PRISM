using Godot;
using ProjectLauncher.Core;

/// <summary>The panel's music, videos and settings (see <see cref="PanelDeck"/>).</summary>
public partial class ProfilesScreen
{
    // ---- The music collection -------------------------------------------------------------------------------------

    private enum PanelMusicList { Root, Soundtracks, Albums, Playlists, Game }

    private sealed class PanelMusic : PanelPage
    {
        /// <summary>A line of the collection: what its card says and what opens or plays it.</summary>
        private sealed record Line(string Name, string Title, string Artist, Func<IReadOnlyList<MusicTrack>>? Songs, Action? Open, int Count = 0, long Length = 0);

        private static readonly PanelWarp Warp = new(330, -0.0003f, 410);
        public override (float Size, float About) Wide => (1.12f, 512);
        private static readonly float[] Rows = [205, 236, 266, 298, 328, 360, 392, 426];
        private readonly PanelMusicList _list;
        private readonly long _game;
        private readonly List<Line> _lines = [];
        private readonly Dictionary<int, (int Count, long Length)> _sizes = [];
        private int _at, _first;

        public PanelMusic(PanelDeck deck, PanelMusicList list, long game = 0, int at = 0) : base(deck)
        {
            (_list, _game, _at) = (list, game, at);
            Read();
        }

        private void Read()
        {
            _lines.Clear();
            _sizes.Clear();
            var music = Deck.Data.Music;
            Line Album(MusicAlbum album) => new(album.Title, album.Title, album.Artist.Length > 0 ? album.Artist : T("Varios", "Various"),
                () => music.Tracks(album.Id), null, album.TrackCount, album.DurationMs);
            var albums = _list == PanelMusicList.Playlists ? [] : _list == PanelMusicList.Game ? music.GameAlbums(_game) : music.Albums();
            switch (_list)
            {
                case PanelMusicList.Root:
                    if (Screen._music is { Active: true, Track: { } track })
                        _lines.Add(new(T("Audio en curso", "Current audio"), Screen._music.Album?.Title ?? track.Title, track.Artist, null, () => Deck.Open(new PanelPlayer(Deck)),
                            Screen._music.Queue.Tracks.Count, 0));
                    _lines.Add(Folder(T("Bandas sonoras", "Soundtracks"), PanelMusicList.Soundtracks, [.. albums.Where(album => album.Section == MusicSection.Soundtracks)]));
                    var own = albums.Where(album => album.Section == MusicSection.Albums).ToArray();
                    _lines.Add(Folder(T("Álbumes", "Albums"), PanelMusicList.Albums, own));
                    int lists = music.Playlists(Deck.ProfileId).Count;
                    _lines.Add(new("Playlists", "Playlists", lists == 1 ? T("1 lista", "1 list") : T($"{lists} listas", $"{lists} lists"), null,
                        () => Deck.Open(new PanelMusic(Deck, PanelMusicList.Playlists)), music.Playlists(Deck.ProfileId).Sum(item => item.TrackCount)));
                    _lines.Add(new(T("Favoritas", "Favourites"), T("Favoritas", "Favourites"), T("Varios", "Various"),
                        () => [.. music.TracksById(music.FavoriteTracks(Deck.ProfileId)).Values.OrderBy(song => song.Title, StringComparer.CurrentCultureIgnoreCase)], null));
                    if (Screen._music.Active)
                        _lines.Add(new(T("Cola", "Queue"), T("Cola", "Queue"), T("En espera", "Up next"), null, () => Deck.Open(new PanelPlayer(Deck, queue: true)),
                            Math.Max(0, Screen._music.Queue.Upcoming.Count - 1)));
                    _lines.Add(new(T("Abrir Música", "Open Music"), T("Música", "Music"), T("Biblioteca completa", "Full library"), null,
                        () => Screen.ShowMusic(Deck.Profile!, Deck.Return()), albums.Sum(album => album.TrackCount), albums.Sum(album => album.DurationMs)));
                    break;
                case PanelMusicList.Playlists:
                    _lines.Add(new(T("Descargadas", "Downloaded"), T("Descargadas", "Downloaded"), T("Sin conexión", "Offline"), music.DownloadedTracks, null));
                    _lines.AddRange(music.Playlists(Deck.ProfileId).Select(item => new Line(item.Name, item.Name, T("Lista", "List"), () => music.PlaylistTracks(item.Id), null)));
                    break;
                default:
                    _lines.AddRange(albums.Where(album => _list == PanelMusicList.Game || album.Section == (_list == PanelMusicList.Albums ? MusicSection.Albums : MusicSection.Soundtracks))
                        .OrderBy(album => album.GameTitle ?? album.Title, StringComparer.CurrentCultureIgnoreCase).ThenBy(album => album.Title, StringComparer.CurrentCultureIgnoreCase).Select(Album));
                    break;
            }
            _at = Math.Clamp(_at, 0, Math.Max(0, _lines.Count - 1));

            Line Folder(string name, PanelMusicList list, IReadOnlyList<MusicAlbum> inside) => new(name, name,
                inside.Count == 1 ? T("1 disco", "1 record") : T($"{inside.Count} discos", $"{inside.Count} records"), null,
                () => Deck.Open(new PanelMusic(Deck, list)), inside.Sum(album => album.TrackCount), inside.Sum(album => album.DurationMs));
        }

        public override void Entered() => Read();
        public override PanelView View => new(Turn: 16, Cell: 0.05f, Bright: 0.7f, X: 420, Near: "000a01", Middle: "011303", Far: "011c04");
        public override (PanelCue In, PanelCue Out) Sound => (PanelCue.MusicIn, PanelCue.MusicOut);
        public override string Spoken => _lines.Count > 0 ? _lines[_at].Name : T("Sin música", "No music");
        public override Func<PanelDeck, PanelPage> Again()
        {
            var (list, game, at) = (_list, _game, _at);
            return deck => new PanelMusic(deck, list, game, at);
        }

        public override bool Move(int x, int y)
        {
            if (y == 0 || _lines.Count < 2)
                return false;
            _at = Wrap(_at + y, _lines.Count);
            return true;
        }

        public override void Accept()
        {
            if (_lines.Count == 0)
                return;
            var line = _lines[_at];
            if (line.Open is { } open)
            {
                open();
                return;
            }
            var songs = line.Songs?.Invoke() ?? [];
            if (songs.Count == 0)
            {
                Deck.Say(T("Aquí todavía no hay canciones.", "There are no songs here yet."));
                return;
            }
            Screen._music.Play([.. songs.Select(song => song.Id)]);
            Deck.Open(new PanelPlayer(Deck));
        }

        private string Name() => _list switch
        {
            PanelMusicList.Soundtracks => T("BANDAS SONORAS", "SOUNDTRACKS"), PanelMusicList.Albums => T("ÁLBUMES", "ALBUMS"), PanelMusicList.Playlists => "PLAYLISTS", _ => T("MÚSICA", "MUSIC")
        };

        public override void Draw(PanelCanvas canvas)
        {
            canvas.Piece("music-back");
            _first = Math.Clamp(_first, Math.Max(0, _at - 7), _at);
            int shown = Math.Min(8, _lines.Count - _first);
            for (int row = 0; row < shown; row++)
                canvas.Piece($"music-{(row + _first == _at ? "on" : "off")}{row}");
            canvas.Rest("music");
            using (canvas.Group(-285.56f, -212.92f, 1.555f))
            {
                canvas.Title(328, 186, Name(), 18, "#a6e03a", slope: 0.075f, wide: 1.25f, max: 180);
                canvas.Text(520, 188 + (_list is PanelMusicList.Soundtracks ? 2 : 0), _lines.Count == 1 ? T("1 ELEMENTO", "1 ITEM") : T($"{_lines.Count} ELEMENTOS", $"{_lines.Count} ITEMS"), 14, "#d3e6c0", slope: 0.075f, max: 96);
                for (int row = 0; row < shown; row++)
                {
                    float y = Rows[row], height = row == 0 ? 31 : 27, x = 314 - row * 0.8f;
                    bool on = row + _first == _at;
                    canvas.Text(Warp, x + 16, y + height - 8, Capitals(_lines[row + _first].Name), 16.5f, on ? "#1c3a06" : "#a6d85a", wide: 0.96f, max: 158);
                    int own = row + _first;
                    canvas.Zone(310, y - 1, 186, 29.6f, () => _at = own, Deck.Accept);
                }
                Arrow(canvas, 476, 214, 0.62f, up: true, _first > 0, on: _at == _first);
                Arrow(canvas, 480, 440, 0.62f, up: false, _first + 8 < _lines.Count, on: _at == _first + 7);
                if (_lines.Count > 0)
                    Card(canvas, _lines[_at], _at);
                else
                    canvas.Text(596, 484, T("Sin música todavía", "No music yet"), 18, "#e6f0dc", max: 176);
                Deck.Button(canvas, 'B', 340, 554, 18, Deck.BackWord, 302, 565, 15, scale: 0.72f);
                Deck.Button(canvas, 'A', 679, 581, -22, Deck.SelectWord, 712, 583, 14, -0.04f, 0.72f);
            }
        }

        private void Card(PanelCanvas canvas, Line line, int index)
        {
            if (!_sizes.TryGetValue(index, out var size))
            {
                // Read only when a line is reached: a long list does not open every album.
                size = (line.Count, line.Length);
                if (line.Count == 0 && line.Songs?.Invoke() is { } songs)
                    size = (songs.Count, songs.Sum(song => song.DurationMs));
                _sizes[index] = size;
            }
            canvas.Text(596, 449, Capitals(line.Title), 21, "#e6f0dc", wide: 0.98f, max: 176);
            canvas.Text(596, 465, T("ARTISTA:", "ARTIST:"), 11, "#8fd63a");
            canvas.Text(597, 479, Capitals(line.Artist.Length > 0 ? line.Artist : "—"), 15, "#e6f0dc", max: 176);
            canvas.Text(597, 494, T("CANCIONES:", "SONGS:"), 11, "#8fd63a");
            canvas.Text(598, 510, size.Count.ToString(Screen.PlayCulture()), 15, "#e6f0dc");
            if (size.Length <= 0)
                return;
            canvas.Text(598, 524, T("DURACIÓN:", "LENGTH:"), 11, "#8fd63a");
            canvas.Text(599, 541, MusicTime(size.Length), 16, "#e6f0dc");
        }
    }

    /// <summary>The arrow of a list that goes on; nothing when it ends there.</summary>
    private static void Arrow(PanelCanvas canvas, float x, float y, float size, bool up, bool shown, bool on)
    {
        if (!shown)
            return;
        float down = up ? -size : size;
        canvas.Fill(on ? "#1c3a06" : "#a9e03a", 1, new(x - 13 * size, y - 13 * down), new(x - 5 * size, y - 13 * down), new(x, y - down), new(x + 5 * size, y - 13 * down),
            new(x + 13 * size, y - 13 * down), new(x + 3 * size, y + 13 * down), new(x - 3 * size, y + 13 * down));
    }

    // ---- The music player -----------------------------------------------------------------------------------------

    private sealed class PanelPlayer(PanelDeck deck, bool queue = false) : PanelPage(deck)
    {
        private static readonly PanelWarp Warp = new(330, 0.00021f, 380);
        private static readonly (float X, float Width)[] Keys = [(359, 48), (411, 50), (466, 51), (521, 52), (580, 92), (678, 98), (782, 108)];
        private static readonly Vector2 Sphere = new(252, 287);
        private readonly float[] _loop = new float[96];
        private double _still;
        private IReadOnlyList<MusicTrack> _songs = [];
        private IReadOnlyList<long> _read = [];
        private int _key = 1, _song = -1, _first;
        private bool _list = queue;

        private LauncherMusic Music => Screen._music;
        public override PanelView View => new(Yaw: -0.2f, Turn: 12, Cell: 0.055f, X: 430);
        public override (float Size, float About) Wide => (1.2f, 540);
        public override (PanelCue In, PanelCue Out) Sound => (PanelCue.PlayerIn, PanelCue.PlayerOut);
        public override string Spoken => _list && _song >= 0 && _song < _songs.Count ? _songs[_song].Title : KeyName(_key);
        public override Func<PanelDeck, PanelPage> Again()
        {
            bool list = _list;
            return deck => new PanelPlayer(deck, list);
        }

        private string KeyName(int key) => key switch
        {
            0 => T("Anterior", "Previous"), 1 => Music.Playing ? T("Pausa", "Pause") : T("Reproducir", "Play"), 2 => T("Parar", "Stop"), 3 => T("Siguiente", "Next"),
            4 => T("Repetir", "Repeat"), 5 => T("Aleatorio", "Shuffle"), _ => T("Visualizador", "Visualizer")
        };

        public override string? ExtraName => T("Visualizador", "Visualizer");
        public override bool Extra()
        {
            if (Music.Active)
                Deck.Open(new PanelVisualizer(Deck));
            return true;
        }
        public override void Entered() => _still = 0;
        public override bool Woken()
        {
            _still = 0;
            return false;
        }

        public override void Tick(double delta)
        {
            // The queue is the same list while nobody changes it.
            var tracks = Music.Queue.Tracks;
            if (!_read.SequenceEqual(tracks))
            {
                _read = [.. tracks];
                var found = Deck.Data.Music.TracksById(_read);
                _songs = [.. _read.Select(id => found.GetValueOrDefault(id)).OfType<MusicTrack>()];
                _song = -1;
            }
            if (_song < 0 || !_list)
                _song = Math.Max(0, Music.Queue.Current);
            Deck.Hear();
            // Left alone, the song takes the whole screen, as in the original.
            if (!Deck.Still && Music.Playing && Screen._windowLayer.Count == 0 && Deck.Canvas.HasFocus() && (_still += delta) >= VisualizerIdleSeconds)
                Extra();
        }

        public override bool Move(int x, int y)
        {
            if (_list)
            {
                if (y == 0)
                    return false;
                if (_song + y >= _songs.Count)
                    _list = false;
                else if (_song + y < 0)
                    return false;
                else
                    _song += y;
                return true;
            }
            if (y < 0 && _songs.Count > 0)
            {
                _list = true;
                return true;
            }
            int next = Math.Clamp(_key + x, 0, Keys.Length - 1);
            (bool moved, _key) = (next != _key, next);
            return moved;
        }

        public override bool Wheel(int step)
        {
            if (_songs.Count == 0)
                return false;
            _list = true;
            _song = Math.Clamp(_song + step, 0, _songs.Count - 1);
            return true;
        }

        public override void Accept()
        {
            if (_list)
            {
                if (_song >= 0 && _song < _songs.Count)
                    Music.JumpTo(_song);
                return;
            }
            switch (_key)
            {
                case 0: Music.Previous(); break;
                case 1: Music.Toggle(); break;
                case 2:
                    Music.Stop();
                    Deck.Close();
                    break;
                case 3: Music.Next(); break;
                case 4: Music.SetRepeat(Music.Queue.Repeat switch { MusicRepeat.Off => MusicRepeat.All, MusicRepeat.All => MusicRepeat.One, _ => MusicRepeat.Off }); break;
                case 5: Music.SetShuffle(!Music.Queue.Shuffle); break;
                default: Extra(); break;
            }
        }

        /// <summary>The sphere is one more visualizer: threads of light around a heart that beats with the bass.</summary>
        private void DrawSphere(PanelCanvas canvas)
        {
            var heard = Deck.Heard;
            float bass = (heard[1] + heard[2] + heard[3] + heard[4]) / 4, time = Deck.Still ? 0 : (float)Deck.Clock;
            canvas.Piece("player-glow", 0.72f + 0.28f * bass, about: Sphere, size: 0.82f + 0.3f * bass);
            const int rays = 48;
            for (int ray = 0; ray < rays; ray++)
            {
                // The same music on both sides, from the bass at the foot to the treble at the top.
                float side = Math.Abs(ray - rays / 2) / (rays / 2f), level = heard[Math.Clamp((int)((1 - side) * 26) + 1, 0, heard.Length - 1)];
                canvas.Ray(Sphere, ray * MathF.Tau / rays, 104, 108 + 34 * level, 3, "#c6ee3a", 0.25f + 0.6f * level);
            }
            foreach (var (radius, swing, waves, speed, width, colour, alpha) in new[]
                { (78f, 30f, 3, 0.5f, 5f, "#3a0526", 0.85f), (62f, 34f, 5, -0.8f, 2.2f, "#ff9ad6", 0.9f), (44f, 26f, 4, 1.3f, 1.8f, "#fff0fa", 0.85f) })
            {
                for (int point = 0; point < _loop.Length; point++)
                {
                    float angle = point * MathF.Tau / _loop.Length, side = MathF.Abs(MathF.Sin(angle / 2));
                    float level = Mathf.Lerp(heard[(int)(side * 20)], heard[Math.Min(heard.Length - 1, (int)(side * 20) + 1)], side * 20 % 1);
                    _loop[point] = Math.Min(118, radius * (0.9f + 0.25f * bass) + MathF.Sin(angle * waves + time * speed * 3) * (3 + swing * level));
                }
                canvas.Loop(Sphere, _loop, time * speed * 0.35f, width, colour, alpha);
            }
            canvas.Dot(Sphere, 9 + 12 * bass, "#fff0fa", 0.55f + 0.4f * bass);
        }

        public override void Draw(PanelCanvas canvas)
        {
            canvas.Piece("player-back");
            DrawSphere(canvas);
            canvas.Piece("player-glass");
            canvas.Piece("player-frame");
            int count = _songs.Count;
            canvas.Text(Warp, 438, 83, count == 1 ? T("1 canción", "1 song") : T($"{count} canciones", $"{count} songs"), 24, "#a9b8a2", wide: 0.92f);
            canvas.Title(Warp, 396, 115, Music.Album?.Title ?? T("MÚSICA", "MUSIC"), 21, "#86d02a", 1.12f, 440);
            _first = Math.Clamp(Math.Clamp(_first, _song - 7, Math.Max(0, _song)), 0, Math.Max(0, count - 8));
            for (int row = 0; row < Math.Min(8, count - _first); row++)
            {
                int index = row + _first;
                float y = 134 + row * 44;
                bool current = index == Music.Queue.Current, on = _list && index == _song;
                if (on)
                    canvas.Fill("#858d00", 0.85f, Warp.Points(386, y + 3, 850, y + 3, 850, y + 42, 386, y + 42));
                string colour = on ? "#f3f7c8" : current ? "#e6f0dc" : "#8fc83a";
                canvas.Text(Warp, 404, y + 33, $"{index + 1}. {_songs[index].Title}", 25, colour, wide: 0.92f, max: 340);
                canvas.Text(Warp, 828, y + 33, MusicTime(_songs[index].DurationMs), 25, colour, PanelAlign.Right, 0.92f);
                if (current)
                    canvas.Text(Warp, 390, y + 32, "›", 25, "#e6f0dc");
                canvas.Zone(386, y, 470, 44, () => (_list, _song) = (true, index), Deck.Accept);
            }
            Arrow(canvas, 868, 150, 0.8f, up: true, _first > 0, on: false);
            Arrow(canvas, 868, 466, 0.8f, up: false, _first + 8 < count, on: false);

            canvas.Title(306, 449, MusicTime(Music.PositionMs), 25, "#a6d83a", PanelAlign.Right, wide: 0.62f, stroke: 0.8f, max: 126);
            if (Music.Playing)
                canvas.Fill("#a6d83a", 1, new(146, 423), new(170, 436), new(146, 449));
            else
                foreach (float x in new[] { 147f, 158f })
                    canvas.Fill("#a6d83a", 1, new(x, 424), new(x + 7, 424), new(x + 7, 448), new(x, 448));
            float part = Music.LengthMs > 0 ? Math.Clamp(Music.PositionMs / (float)Music.LengthMs, 0, 1) : 0;
            if (part > 0.005f)
                canvas.Line("#c6ee7a", 8, new(146, 464.5f), new(146 + 158 * part, 464.5f + 4 * part));
            canvas.Zone(140, 454, 170, 22, null, () => Music.Seek((long)(Music.LengthMs * Math.Clamp((canvas.MouseX - 146) / 158, 0, 1))));

            for (int key = 0; key < Keys.Length; key++)
            {
                var (x, width) = Keys[key];
                float y = 518 + (x - 359) * 0.027f;
                bool on = !_list && key == _key, held = key == 4 && Music.Queue.Repeat != MusicRepeat.Off || key == 5 && Music.Queue.Shuffle;
                string ink = on ? "#1c3a06" : held ? "#eaf03a" : "#8fe03a";
                canvas.Piece($"player-{(on ? "on" : "off")}{key}");
                if (key == 1 && Music.Playing)
                    foreach (float bar in new[] { 16f, 28f })
                        canvas.Fill(ink, 1, new(x + bar, y + 11), new(x + bar + 7, y + 11), new(x + bar + 7, y + 34), new(x + bar, y + 34));
                else if (key == 1)
                    canvas.Fill(ink, 1, new(x + 16, y + 10), new(x + 38, y + 22.5f), new(x + 16, y + 35));
                else if (key == 4)
                    canvas.Text(x + width / 2, y + 31, Music.Queue.Repeat == MusicRepeat.One ? T("REPETIR 1", "REPEAT 1") : T("REPETIR", "REPEAT"), 20, ink, PanelAlign.Middle, 0.02f, max: width - 12);
                else if (key == 5)
                    canvas.Text(x + width / 2, y + 31, T("ALEATORIO", "SHUFFLE"), 20, ink, PanelAlign.Middle, 0.02f, max: width - 12);
                else if (key == 6)
                    canvas.Text(x + width / 2, y + 31, T("VISUALIZADOR", "VISUALIZER"), 20, ink, PanelAlign.Middle, 0.02f, max: width - 10);
                int own = key;
                canvas.Zone(x, y, width, 48, () => (_list, _key) = (false, own), Deck.Accept);
            }
            canvas.Rest("player");
            Deck.Button(canvas, 'B', 235, 648, 14, Deck.BackWord, 190, 688, slope: -0.045f);
            Deck.Button(canvas, 'A', 760, 650, -14, Deck.SelectWord, 806, 690, slope: 0.045f);
        }
    }

    // ---- The frame with six rows: videos and settings ---------------------------------------------------------------

    private abstract class PanelRows(PanelDeck deck, int at) : PanelPage(deck)
    {
        private static readonly PanelWarp Warp = new(385, 0.00024f, 416);
        public override (float Size, float About) Wide => (1.1f, 512);
        private static readonly float[] Rows = [188, 246, 303, 361, 418, 472];
        private int _first;
        protected int At { get; private set; } = at;
        protected abstract int Count { get; }
        protected abstract string Name(int row);
        protected abstract string Value(int row);
        protected abstract string Heading { get; }
        protected abstract string Plate { get; }

        public override PanelView View => new(Yaw: 0.12f, Pitch: -0.05f, Cell: 0.06f, Turn: 14);
        public override (PanelCue In, PanelCue Out) Sound => (PanelCue.SettingsIn, PanelCue.SettingsOut);
        public override string Spoken => Count > 0 ? Name(At) : Heading;

        public override bool Move(int x, int y)
        {
            if (y == 0 || Count < 2)
                return false;
            At = Wrap(At + y, Count);
            return true;
        }

        protected void DrawRows(PanelCanvas canvas, string accept)
        {
            canvas.Title(Warp, 416, 137, Heading, 32, "#86c832", max: 400);
            _first = Math.Clamp(Math.Clamp(_first, At - 5, At), 0, Math.Max(0, Count - 6));
            for (int row = 0; row < Math.Min(6, Count - _first); row++)
            {
                int index = row + _first;
                bool on = index == At;
                float y = Rows[row];
                canvas.Piece($"row-{(on ? "on" : "off")}{row}");
                bool more = row == 5 && _first + 6 < Count, less = row == 0 && _first > 0;
                string value = Value(index);
                float width = value.Length == 0 ? 0 : 90;
                canvas.Text(Warp, 831 - (more || less ? 60 : 26), y + 33, value, 24, on ? "#1c3a06" : "#6fa82c", PanelAlign.Right, 0.94f, 180);
                canvas.Text(Warp, 437, y + 33, Name(index), 31, on ? "#1c3a06" : "#8fc83a", wide: 0.94f, max: 355 - width - (more || less ? 34 : 0));
                var arrow = Warp.At(794, y + 25);
                Arrow(canvas, arrow.X, arrow.Y, 1, less, more || less, on);
                canvas.Zone(410, y - 3, 425, 52, () => At = index, Deck.Accept);
            }
            canvas.Text(196, 580, Plate, 27, "#94cc3e", slope: 0.035f, wide: 0.93f, max: 282);
            Deck.Button(canvas, 'B', 265, 660, 14, Deck.BackWord, 227, 687, slope: -0.045f);
            Deck.Button(canvas, 'A', 697, 662, -14, accept, 737, 689, slope: 0.045f);
        }
    }

    private sealed class PanelVideos : PanelRows
    {
        private readonly List<(GameVideo Video, GameEntry Game)> _videos;

        public PanelVideos(PanelDeck deck, long selected = 0) : base(deck, Find(deck, selected))
            => _videos = Read(deck);

        private static List<(GameVideo, GameEntry)> Read(PanelDeck deck)
        {
            var games = deck.Data.Library.ListAll(deck.ProfileId).ToDictionary(game => game.Id);
            return [.. deck.Data.Videos.All().Where(video => games.ContainsKey(video.GameId)).Select(video => (video, games[video.GameId])).OrderBy(item => item.Item2.Title, StringComparer.CurrentCultureIgnoreCase)];
        }

        private static int Find(PanelDeck deck, long selected) => selected == 0 ? 0 : Math.Max(0, Read(deck).FindIndex(item => item.Item1.Id == selected));

        protected override int Count => _videos.Count;
        protected override string Name(int row) => _videos[row].Game.Title;
        protected override string Value(int row) => _videos[row].Video.DurationMs > 0 ? MusicTime(_videos[row].Video.DurationMs) : "";
        protected override string Heading => T("VÍDEOS", "VIDEOS");
        protected override string Plate => _videos.Count == 0 ? T("Sin vídeos todavía", "No videos yet") : _videos[At].Video.Title;
        public override GameEntry? Game => _videos.Count > 0 ? _videos[At].Game : null;
        public override void Details() => Screen.ShowMetadata(Deck.Profile!, Game!, Deck.Return());
        public override string? ExtraName => Game is null ? null : T("Opciones", "Options");
        public override Func<PanelDeck, PanelPage> Again()
        {
            long selected = _videos.Count > 0 ? _videos[At].Video.Id : 0;
            return deck => new PanelVideos(deck, selected);
        }

        public override void Accept()
        {
            if (_videos.Count > 0)
                Deck.Open(new PanelTrailer(Deck, _videos, At));
        }

        private static readonly Vector2[] Glass = Curve(new(212, 272), (new(250, 262), new(290, 258), new(320, 260)), (new(324, 310), new(324, 366), new(320, 412)),
            (new(286, 414), new(246, 410), new(212, 404)), (new(206, 360), new(206, 314), new(212, 272)));
        private static readonly Vector2[] Glare = Curve(new(218, 278), (new(250, 268), new(288, 264), new(314, 266)), (new(300, 310), new(260, 330), new(214, 334)), (new(212, 314), new(214, 296), new(218, 278)));

        private static Vector2[] Curve(Vector2 start, params (Vector2 A, Vector2 B, Vector2 To)[] parts)
        {
            var points = new List<Vector2>();
            foreach (var (a, b, to) in parts)
            {
                for (int step = 0; step < 10; step++)
                    points.Add(start.BezierInterpolate(a, b, to, step / 10f));
                start = to;
            }
            return [.. points];
        }

        public override void Draw(PanelCanvas canvas)
        {
            canvas.Piece("videos-back");
            if (_videos.Count > 0)
            {
                var (video, game) = _videos[At];
                var still = Deck.Picture("video:" + video.Id, () => VideoThumbnail(video.Thumbnail, 480)) ?? Deck.Art(game, 512, ResourceKind.Background, ResourceKind.Card, ResourceKind.FrontCover);
                if (still is not null)
                {
                    canvas.Picture(still, Glass);
                    canvas.Fill("#ffffff", 0.12f, Glare);
                    canvas.Line("#dff0cf", 3, [.. Glass, Glass[0]]);
                }
            }
            canvas.Rest("videos");
            DrawRows(canvas, T("VER", "WATCH"));
        }
    }

    // ---- The settings ---------------------------------------------------------------------------------------------

    private sealed class PanelSettings(PanelDeck deck, int at = 0) : PanelRows(deck, at)
    {
        protected override int Count => 8;
        protected override string Heading => T("AJUSTES", "SETTINGS");
        protected override string Name(int row) => row switch
        {
            0 => T("Reloj", "Clock"), 1 => T("Idioma", "Language"), 2 => "Audio", 3 => T("Vídeo", "Video"), 4 => T("Controles", "Controls"), 5 => T("Personalizar", "Customise"),
            6 => T("Perfil", "Profile"), _ => T("Todos los ajustes", "All settings")
        };
        protected override string Value(int row) => "";
        protected override string Plate => At switch
        {
            0 => DateTime.Now.ToString("g", Screen.PlayCulture()),
            1 => Screen._language == LauncherLanguage.Spanish ? "Español" : "English",
            2 => Volume(),
            3 => Screen.GetWindow().Mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen ? T("Pantalla completa", "Full screen") : T("Ventana", "Window"),
            4 => Godot.Input.GetConnectedJoypads().Count > 0 ? T("Mando", "Controller") + " · " + Screen.CurrentSymbols() : T("Teclado y ratón", "Keyboard and mouse"),
            5 => ToneName(Deck, Deck.Look.Tone),
            6 => Deck.Profile!.Name,
            _ => "PRISM"
        };

        private string Volume() => Screen.MenuVolumeNow() is { Level: { } level } now ? now.Muted ? T("Silencio", "Muted") : T("Volumen", "Volume") + $" {Math.Round(level * 100)} %" : T("Sin salida", "No output");

        public static string ToneName(PanelDeck deck, PanelTone tone) => tone switch
        {
            PanelTone.Amber => deck.T("Ámbar", "Amber"), PanelTone.Blue => deck.T("Azul cristal", "Crystal blue"), PanelTone.Magenta => "Magenta", _ => deck.T("Verde original", "Original green")
        };

        public override Func<PanelDeck, PanelPage> Again()
        {
            int kept = At;
            return deck => new PanelSettings(deck, kept);
        }

        public override void Accept()
        {
            var profile = Deck.Profile!;
            switch (At)
            {
                case 0: Screen.OpenWindowsPage("clock"); break;
                case 1:
                    var again = Deck.Return();
                    Screen.SaveProfileSettings(profile.Id, settings => settings with { Language = settings.Language == LauncherLanguage.Spanish ? LauncherLanguage.English : LauncherLanguage.Spanish });
                    again();
                    break;
                case 2: Screen.ShowAudioPanel(profile, Deck.Canvas); break;
                case 3: Screen.ShowSettings(profile, "SettingsDisplay"); break;
                case 4: Screen.ShowControls(profile); break;
                case 5: Deck.Open(new PanelLook(Deck)); break;
                case 6: Screen.ShowSettings(profile, "SettingsUsers"); break;
                default: Screen.ShowSettings(profile); break;
            }
        }

        public override void Draw(PanelCanvas canvas)
        {
            canvas.Piece("row-back");
            canvas.Piece($"settings-object{At}");
            canvas.Piece("settings-frame");
            canvas.Rest("row");
            DrawRows(canvas, Deck.SelectWord);
        }
    }

    // ---- Customise ------------------------------------------------------------------------------------------------

    private sealed class PanelLook(PanelDeck deck) : PanelPage(deck)
    {
        private static readonly PanelWarp Warp = new(303, -0.000265f, 170);
        private static readonly float[] Rows = [172, 264, 358, 448];
        private static readonly string[] Swatches = ["2fae1c", "d8581c", "1c8ad8", "b81c8a"];
        private PanelPreferences _before = deck.Look;
        private int _at;

        public override PanelView View => new(Yaw: -0.1f, Turn: 22, Cell: 0.058f, X: 470);
        public override (float Size, float About) Wide => (1.12f, 520);
        public override (PanelCue In, PanelCue Out) Sound => (PanelCue.LookIn, PanelCue.LookOut);
        public override string Spoken => _at == 4 ? T("Guardar", "Save") : $"{Name(_at)}: {Value(_at)}";
        public override Func<PanelDeck, PanelPage> Again() => deck => new PanelLook(deck);

        private string Name(int row) => row switch { 0 => "COLOR", 1 => T("EMBLEMA", "EMBLEM"), 2 => T("FONDO", "BACKGROUND"), _ => T("SONIDOS", "SOUNDS") };
        private string Value(int row) => row switch
        {
            0 => PanelSettings.ToneName(Deck, Deck.Look.Tone),
            1 => Deck.Look.Emblem == PanelEmblem.Prism ? T("Prisma", "Prism") : T("Equis original", "Original X"),
            2 => Deck.Look.MovingMesh ? T("Malla animada", "Moving mesh") : T("Malla quieta", "Still mesh"),
            _ => !Deck.Look.Sounds ? T("Sin sonidos", "No sounds") : Deck.Look.Ambience ? T("Panel original", "Original dashboard") : T("Solo botones", "Buttons only")
        };
        private string[] Help(int row) => row switch
        {
            0 => [T("Cambia el tono de", "Changes the tint of"), T("todo el panel: orbe,", "the whole dashboard: orb,"), T("marcos, malla y texto.", "frames, mesh and text.")],
            1 => [T("Elige qué va grabado", "Chooses what is engraved"), T("en el orbe del menú", "on the orb of the main"), T("principal.", "menu.")],
            2 => [T("La malla se mueve", "The mesh drifts slowly."), T("despacio. Con movimiento", "With reduced motion"), T("reducido queda quieta.", "it stays still.")],
            3 => [T("Ambiente de fondo,", "Background ambience,"), T("voces lejanas y clics", "far voices and the clicks"), T("de los botones.", "of the buttons.")],
            _ => [T("Guarda el aspecto del", "Saves the look of the"), T("panel. Volver lo deja", "dashboard. Back leaves"), T("como estaba.", "it as it was.")]
        };

        public override bool Move(int x, int y)
        {
            if (y != 0)
            {
                int next = Math.Clamp(_at + y, 0, 4);
                (bool moved, _at) = (next != _at, next);
                return moved;
            }
            if (_at == 4)
                return false;
            Change(x);
            return true;
        }

        private void Change(int step)
        {
            var look = Deck.Look;
            Deck.ApplyLook(_at switch
            {
                0 => look with { Tone = (PanelTone)Wrap((int)look.Tone + step, 4) },
                1 => look with { Emblem = look.Emblem == PanelEmblem.Cross ? PanelEmblem.Prism : PanelEmblem.Cross },
                2 => look with { MovingMesh = !look.MovingMesh },
                _ => (look.Sounds, look.Ambience, step) switch
                {
                    (true, true, > 0) or (false, _, < 0) => look with { Sounds = true, Ambience = false },
                    (true, false, > 0) or (true, true, _) => look with { Sounds = false, Ambience = false },
                    _ => look with { Sounds = true, Ambience = true }
                }
            });
        }

        public override void Accept()
        {
            if (_at < 4)
            {
                Change(1);
                return;
            }
            _before = Deck.Look;
            Deck.Data.Panel.SavePreferences(Deck.ProfileId, _before);
            Deck.Close();
        }

        public override void Left()
        {
            if (Deck.Look != _before)
                Deck.ApplyLook(_before);
        }

        public override void Draw(PanelCanvas canvas)
        {
            canvas.Piece("look-back");
            for (int row = 0; row < 4; row++)
                canvas.Piece($"look-{(row == _at ? "on" : "off")}{row}");
            canvas.Rest("look");
            canvas.Title(Warp, 172, 146, T("PERSONALIZAR", "CUSTOMISE"), 21, "#86d02a", 1.12f);
            for (int row = 0; row < 4; row++)
            {
                float y = Rows[row];
                bool on = row == _at;
                canvas.Text(Warp, 226, y + 39, Name(row), 27, on ? "#1c3a06" : "#94cc3e", wide: 0.95f, max: 150);
                canvas.Text(Warp, 552, y + 38, Value(row), 20, on ? "#1c3a06" : "#7fb832", PanelAlign.Right, 0.92f, 170);
                int own = row;
                canvas.Zone(174, Warp.At(180, y).Y - 2, 424, 80, () => _at = own, Deck.Accept);
            }
            if (_at == 4)
                canvas.Fill("#c6ce1e", 1, new(335, 556), new(551, 543), new(551, 572), new(335, 585));
            canvas.Text(443, 573, T("GUARDAR", "SAVE"), 26, _at == 4 ? "#1c3a06" : "#94cc3e", PanelAlign.Middle, -0.055f, 0.95f);
            canvas.Zone(330, 540, 226, 48, () => _at = 4, Deck.Accept);
            var help = Help(_at);
            for (int line = 0; line < help.Length; line++)
                canvas.Text(658, 431 + line * 29, help[line], 25, "#94cc3e", slope: -0.008f, wide: 0.92f, max: 270);
            canvas.Text(666, 616, _at == 4 ? "" : Value(_at), 24, "#94cc3e", slope: -0.07f, wide: 0.95f, max: 240);
            if (_at == 0)
                for (int tone = 0; tone < Swatches.Length; tone++)
                {
                    var centre = new Vector2(684 + tone * 52, 542);
                    // The four samples keep their own colours whatever the tone in use.
                    canvas.Sample(centre, 20, Swatches[tone], tone == (int)Deck.Look.Tone);
                    var chosen = (PanelTone)tone;
                    canvas.Zone(centre.X - 24, centre.Y - 24, 48, 48, null, () => Deck.ApplyLook(Deck.Look with { Tone = chosen }));
                }
            Deck.Button(canvas, 'B', 236, 652, 14, Deck.BackWord, 203, 672, slope: -0.045f);
            Deck.Button(canvas, 'A', 787, 650, -14, _at == 4 ? T("GUARDAR", "SAVE") : T("CAMBIAR", "CHANGE"), 816, 673, slope: 0.045f);
        }
    }

    // ---- The trailer player -----------------------------------------------------------------------------------------

    private sealed class PanelTrailer(PanelDeck deck, IReadOnlyList<(GameVideo Video, GameEntry Game)> queue, int start) : PanelPage(deck)
    {
        private static readonly float[] Widths = [54, 54, 54, 54, 54, 54, 146, 118];
        private const double Rest = 3;
        private int _at = start, _key = 2;
        private double _idle;
        private float _chrome = 1;
        private bool _ended, _fill, _playing;

        private LauncherVideo Video => Screen._video;
        private bool Shown => _idle < Rest || _ended || !Video.Playing;
        public override PanelView View => new();
        public override bool HidesMesh => true;
        public override bool HidesHints => true;
        public override string HintKey => $"trailer{_at}{Shown}";
        public override string Spoken => queue[_at].Video.Title;
        /// <summary>Another screen returns to the list, not to a video that would start by itself.</summary>
        public override Func<PanelDeck, PanelPage> Again()
        {
            long video = queue[_at].Video.Id;
            return deck => new PanelVideos(deck, video);
        }

        public override void Entered()
        {
            Video.Finished += Ended;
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
            // A window over the panel holds the trailer.
            if (_playing && Video.Playing && Screen._windowLayer.Count > 0)
                Video.Pause();
            _chrome = Mathf.MoveToward(_chrome, Shown ? 1 : 0, Deck.Still ? 1 : (float)delta * 4);
            if (Video.Playing)
                Deck.Redraw();
        }

        public override bool Woken()
        {
            bool asleep = !Shown;
            _idle = 0;
            return asleep;
        }

        public override bool Move(int x, int y)
        {
            int next = Math.Clamp(_key + x, 0, Widths.Length - 1);
            (bool moved, _key) = (next != _key, next);
            return moved;
        }
        public override bool Wheel(int step)
        {
            Video.SeekBy(-step * 10_000);
            return true;
        }

        public override void Accept()
        {
            switch (_key)
            {
                case 0: Play(_at - 1); break;
                case 1: Video.SeekBy(-10_000); break;
                case 2 when _ended: Play(_at); break;
                case 2: Video.Toggle(); break;
                case 3: Deck.Close(); break;
                case 4: Video.SeekBy(10_000); break;
                case 5: Play(_at + 1); break;
                case 6: NextSubtitle(); break;
                default: _fill = !_fill; break;
            }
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

        public override void Draw(PanelCanvas canvas)
        {
            var (video, game) = queue[_at];
            canvas.DrawRect(new Rect2(Vector2.Zero, canvas.Size), Colors.Black);
            if (Video.Texture is { } picture && !_ended)
            {
                var size = picture.GetSize();
                float scale = _fill ? Math.Max(canvas.Size.X / size.X, canvas.Size.Y / size.Y) : Math.Min(canvas.Size.X / size.X, canvas.Size.Y / size.Y);
                canvas.DrawTextureRect(picture, new Rect2((canvas.Size - size * scale) / 2, size * scale), false);
            }
            string? state = Video.Error is not null ? T("No se pudo reproducir el tráiler.", "The trailer could not be played.")
                : _ended ? T("Fin del tráiler", "End of the trailer") : Video.Loading ? T("Cargando…", "Loading…") : null;
            if (state is not null)
                canvas.Text(512, 350, state, 28, "#a6d83a", PanelAlign.Middle);
            using (canvas.Group(alpha: _chrome))
            {
                canvas.Piece("trailer-chrome");
                canvas.Title(-78, 82, game.Title, 17, "#86d02a", wide: 1.15f, max: 350);
                canvas.Text(-78, 110, video.Title, 21, "#b9c8b4", wide: 0.92f, max: 350);
                canvas.Title(252, 627, MusicTime(Video.PositionMs), 25, "#a6d83a", PanelAlign.Right, wide: 0.62f, stroke: 0.8f, max: 180);
                if (Video.Playing)
                    canvas.Fill("#a6d83a", 1, new(34, 600), new(58, 614), new(34, 628));
                else
                    foreach (float bar in new[] { 36f, 48f })
                        canvas.Fill("#a6d83a", 1, new(bar, 602), new(bar + 7, 602), new(bar + 7, 626), new(bar, 626));
                float part = _ended ? 1 : Video.LengthMs > 0 ? Math.Clamp(Video.PositionMs / (float)Video.LengthMs, 0, 1) : 0;
                if (part > 0.005f)
                    canvas.Line("#c6ee7a", 7, new(39, 643.5f), new(39 + 211 * part, 643.5f));
                float x = 290;
                for (int key = 0; key < Widths.Length; key++)
                {
                    bool on = key == _key;
                    string ink = on ? "#1c3a06" : key == 7 && _fill || key == 6 && Video.Subtitle >= 0 ? "#eaf03a" : "#8fe03a";
                    canvas.Piece($"trailer-{(on ? "on" : "off")}{key}");
                    if (key == 2 && Video.Playing)
                        foreach (float bar in new[] { 17f, 30f })
                            canvas.Fill(ink, 1, new(x + bar, 610), new(x + bar + 7, 610), new(x + bar + 7, 632), new(x + bar, 632));
                    else if (key == 2)
                        canvas.Fill(ink, 1, new(x + 17, 609), new(x + 40, 621), new(x + 17, 633));
                    else if (key > 5)
                        canvas.Text(x + Widths[key] / 2, 629, key == 6 ? T("SUBTÍTULOS", "SUBTITLES") : T("AMPLIAR", "ENLARGE"), 21, ink, PanelAlign.Middle, wide: 0.9f, max: Widths[key] - 16);
                    int own = key;
                    if (_chrome > 0.5f)
                        canvas.Zone(x, 598, Widths[key], 46, () => _key = own, Deck.Accept);
                    x += Widths[key] + 8;
                }
                canvas.Rest("trailer");
                if (_chrome > 0.5f)
                {
                    Deck.Button(canvas, 'B', 215, 720, 14, Deck.BackWord, 178, 738, slope: -0.045f);
                    Deck.Button(canvas, 'A', 786, 720, -14, Deck.SelectWord, 826, 742, slope: 0.045f);
                }
            }
        }
    }
}
