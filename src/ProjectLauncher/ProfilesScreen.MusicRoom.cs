using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The player of the interfaces after a console (instrucción del usuario, 2026-12-25): one way of doing everything, easy with a
/// controller, and a drawing of its own for each. LB and RB go through the sections; the d-pad only moves over what is played.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>What a frame of windows lends to the player.</summary>
    private interface IMusicHost
    {
        ProfilesScreen Screen { get; }
        LauncherProfile? Profile { get; }
        long ProfileId { get; }
        LauncherDatabase Data { get; }
        WiiCanvas Canvas { get; }
        double Clock { get; }
        bool Still { get; }
        bool Contrast { get; }
        string PlayingKey { get; }
        bool PlayRecord(WiiRecord record, int start = 0);
        void Say(string text);
        void Sound(WiiCue cue);
        Texture2D? Picture(string key, Func<Texture2D?> load);
        Action Return();
        void Redraw();
    }

    /// <summary>A page that is the player.</summary>
    private interface IMusicPage
    {
        MusicRoom Room { get; }
    }

    /// <summary>Where the player opens: a section, or the songs of a record.</summary>
    /// <param name="Direct">Back from the songs leaves the player: it was opened from a game.</param>
    private sealed record MusicSpot(string Section = "", string Record = "", bool Songs = false, int At = -1, bool Direct = false)
    {
        public static MusicSpot Of(MusicAlbum album) => new(album.Section == MusicSection.Soundtracks ? "soundtracks" : "albums", "album" + album.Id, Songs: true, Direct: true);
    }

    private int _roomSort;

    /// <summary>The signs of a player, whole; any other drawing is one of the program's.</summary>
    private static void PlayerGlyph(WiiCanvas canvas, string name, float size, Color ink)
    {
        float r = size / 2;
        void Triangle(float x, float side, float wide = 1) => canvas.Shape([new(x - r * 0.62f * side * wide, -r * 0.78f), new(x + r * 0.72f * side * wide, 0), new(x - r * 0.62f * side * wide, r * 0.78f)], ink, smooth: true);
        switch (name)
        {
            case "play": Triangle(r * 0.08f, 1); break;
            case "pause":
                canvas.Fill(new Rect2(-r * 0.62f, -r * 0.78f, r * 0.42f, r * 1.56f), 2, ink);
                canvas.Fill(new Rect2(r * 0.2f, -r * 0.78f, r * 0.42f, r * 1.56f), 2, ink);
                break;
            case "stop": canvas.Fill(new Rect2(-r * 0.68f, -r * 0.68f, r * 1.36f, r * 1.36f), 3, ink); break;
            case "next" or "previous":
                float side = name == "next" ? 1 : -1;
                Triangle(-r * 0.14f * side, side);
                canvas.Fill(new Rect2(side > 0 ? r * 0.58f : -r * 0.8f, -r * 0.78f, r * 0.22f, r * 1.56f), 1, ink);
                break;
            case "less" or "more":
                float way = name == "more" ? 1 : -1;
                Triangle(-r * 0.38f, way, 0.6f);
                Triangle(r * 0.38f, way, 0.6f);
                break;
            default:
                canvas.Fit(UniversalIcons.Get(name, Math.Max(8, (int)(size * canvas.Pixels * 1.25f))), new Rect2(-r, -r, size, size), ink);
                break;
        }
    }

    private abstract class MusicRoom
    {
        private sealed record Choice(string Key, string Text, Action Press, bool On = false, bool Stay = false);
        private const int MenuRows = 8;
        private readonly Dictionary<string, string> _last = [];
        private readonly HashSet<string> _covers = [];
        private string _section, _back = "", _menuFrom = "";
        private bool _direct, _opened;
        private int _changes, _menuAt, _menuFirst, _budget = 2, _trigger;
        private double _triggerFor;
        private float _come = 1;
        private (string Title, string About, Func<IReadOnlyList<Choice>> Read)? _menu;
        private IReadOnlyList<MusicTrack>? _songs;
        private (string, long?, int, int, bool, int) _read;
        private IReadOnlySet<long> _liked = new HashSet<long>();
        private float[] _levels = [];

        /// <param name="columns">How the records are placed: columns and rows, by pages or in one strip.</param>
        /// <param name="songs">How many songs are seen at once.</param>
        protected MusicRoom(IMusicHost host, MusicSpot spot, int columns, int rows, bool paged = false, bool across = false, int songs = 8)
        {
            Host = host;
            Records = new ConsoleList("rec", columns, rows, paged, across);
            List = new ConsoleList("song", 1, songs);
            _section = spot.Section.Length > 0 ? spot.Section : Player.Active ? "now" : Sections().First(name => name != "now");
            if (spot.Record.Length > 0)
                _last[_section] = spot.Record;
            Read();
            if (spot.Songs && Records.Count > 0 && Shown[Records.At] is { Key: not "new" } record && record.Key == spot.Record)
                (Open, _direct) = (record, spot.Direct);
            ToSong(spot.At);
        }

        protected IMusicHost Host { get; }
        protected ProfilesScreen Screen => Host.Screen;
        protected WiiCanvas Canvas => Host.Canvas;
        protected LauncherMusic Player => Screen._music;
        protected float Clock => Host.Still ? 0 : (float)Host.Clock;
        protected bool Contrast => Host.Contrast;
        protected string T(string spanish, string english) => Screen.T(spanish, english);
        protected ConsoleList Records { get; }
        protected ConsoleList List { get; }
        protected List<WiiRecord> Shown { get; } = [];
        /// <summary>The record whose songs are on the page.</summary>
        protected WiiRecord? Open { get; private set; }
        protected WiiRecord? Chosen => Open ?? Shown.ElementAtOrDefault(Records.At);
        public string Section => _section;
        public bool InMenu => _menu is not null;
        protected bool Now => _section == "now";
        protected bool Queue => _section == "queue";
        protected bool OnRecords => !Now && !Queue && Open is null;
        protected string PlayingTitle => Player.Track?.Title ?? T("No suena nada", "Nothing is playing");
        protected string PlayingAbout => Player.Track is not { } track ? T("Pon toda tu música o elige un disco.", "Play all your music or choose a record.")
            : Player.Loading ? T("Cargando…", "Loading…") : string.Join(" · ", new[] { track.Artist, Player.Album?.Title ?? "" }.Where(text => text.Length > 0).Distinct());
        protected string Elapsed => MusicTime(Player.PositionMs);
        protected string Length => MusicTime(Player.LengthMs);
        protected int Number => Player.Active ? Player.Queue.Current + 1 : 0;

        public MusicSpot Spot => new(_section, Open?.Key ?? Chosen?.Key ?? "", Open is not null, List.At, _direct);
        public string HintKey => $"{_section}{Open?.Key}{Records.At}{List.At}{_changes}{_menuAt}{InMenu}{Player.Playing}{Player.Active}";
        public string Spoken => InMenu ? $"{_menu!.Value.Title}. {Canvas.SelectedLabel}" : Now && Canvas.Selected == "play" ? $"{PlayingTitle}. {Canvas.SelectedLabel}" : Canvas.SelectedLabel;

        // ---- What there is to play ----

        private List<string> Sections()
        {
            var all = Host.Profile is null ? [] : Host.Data.Music.Albums();
            List<string> names = ["now"];
            if (all.Any(album => album.Section == MusicSection.Soundtracks))
                names.Add("soundtracks");
            if (names.Count == 1 || all.Any(album => album.Section == MusicSection.Albums))
                names.Add("albums");
            names.AddRange(["playlists", "queue"]);
            return names;
        }

        protected string NameOf(string section) => section switch
        {
            "now" => T("Sonando", "Now playing"), "soundtracks" => T("Bandas sonoras", "Soundtracks"), "albums" => T("Álbumes", "Albums"), "playlists" => "Playlists", _ => T("Cola", "Queue")
        };

        protected static string IconOf(string section) => section switch { "now" => "music", "soundtracks" => "controller", "albums" => "disc", "playlists" => "music-list", _ => "queue" };

        private string Songs(int count) => count == 1 ? T("1 canción", "1 song") : T($"{count} canciones", $"{count} songs");

        private void Read()
        {
            var music = Host.Data.Music;
            string wanted = _last.GetValueOrDefault(_section) ?? Chosen?.Key ?? "";
            Shown.Clear();
            if (Host.Profile is not null && _section is "soundtracks" or "albums")
            {
                var albums = music.Albums(_section == "albums" ? MusicSection.Albums : MusicSection.Soundtracks);
                var text = StringComparer.CurrentCultureIgnoreCase;
                Shown.AddRange((Screen._roomSort switch { 1 => albums.OrderBy(album => album.Artist, text).ThenBy(album => album.Title, text), 2 => albums.OrderByDescending(album => album.Id), _ => albums.OrderBy(album => album.GameTitle ?? album.Title, text) })
                    .Select(album => new WiiRecord("album" + album.Id, album.Title, string.Join(" · ", new[] { album.Artist, album.Year, Songs(album.TrackCount) }.Where(part => part.Length > 0)), () => music.Tracks(album.Id), album.Cover ?? album.Cd) { Album = album }));
            }
            else if (Host.Profile is not null && _section == "playlists")
            {
                if (music.FavoriteTracks(Host.ProfileId) is { Count: > 0 } favourites)
                    Shown.Add(new("favourites", T("Favoritas", "Favourites"), Songs(favourites.Count), () => [.. music.TracksById(music.FavoriteTracks(Host.ProfileId)).Values.OrderBy(track => track.Title, StringComparer.CurrentCultureIgnoreCase)], null) { Icon = "heart" });
                if (music.AllTracks() is { Count: > 0 } all)
                    Shown.Add(new("all", T("Todas las canciones", "All songs"), Songs(all.Count), music.AllTracks, null) { Icon = "music" });
                if (music.DownloadedTracks() is { Count: > 0 } kept)
                    Shown.Add(new("downloaded", T("Descargadas", "Downloaded"), Songs(kept.Count), music.DownloadedTracks, null) { Icon = "download" });
                Shown.AddRange(music.Playlists(Host.ProfileId).Select(list => new WiiRecord("list" + list.Id, list.Name, Songs(list.TrackCount), () => music.PlaylistTracks(list.Id), list.Image, list)));
                Shown.Add(new("new", T("Nueva playlist", "New playlist"), T("Crear una lista vacía", "Create an empty list"), () => [], null) { Icon = "plus" });
            }
            Records.Count = Shown.Count;
            int at = Shown.FindIndex(record => record.Key == wanted);
            if (at < 0)
                at = Shown.FindIndex(record => record.Key == Host.PlayingKey);
            Records.Jump(Math.Max(0, at));
            _changes++;
        }

        protected IReadOnlyList<MusicTrack> SongList
        {
            get
            {
                var queue = Player.Queue;
                var now = Queue ? ("queue", queue.CurrentTrack, queue.Tracks.Count, queue.Current, queue.Shuffle, _changes) : (Open?.Key ?? "", null, 0, 0, false, _changes);
                if (_songs is not null && now == _read)
                    return _songs;
                _read = now;
                _liked = Host.Data.Music.FavoriteTracks(Host.ProfileId);
                if (Queue)
                {
                    // In the order they will be heard, from the one playing.
                    var ahead = Player.Active ? queue.Upcoming : [];
                    var known = Host.Data.Music.TracksById(ahead);
                    _songs = [.. ahead.Select(id => known.GetValueOrDefault(id) ?? new MusicTrack(id, 0, "?", "", 0, 0, 0, ""))];
                }
                else
                    _songs = Open?.Songs() ?? [];
                List.Count = _songs.Count;
                List.Take(List.At);
                return _songs;
            }
        }

        private void ToSong(int at = -1)
        {
            var songs = SongList;
            if (at < 0 && !Queue && Player.Track is { } playing)
                at = songs.ToList().FindIndex(song => song.Id == playing.Id);
            List.Jump(Math.Max(0, at));
        }

        // ---- Going over it ----

        private static readonly string[] Keys = ["shuffle", "previous", "play", "next", "repeat"];
        /// <summary>What can be done with the song that sounds, after the buttons of the player.</summary>
        protected virtual string[] Extras => ["like", "list", "disc"];
        private string[] Actions => Queue ? SongList.Count > 0 ? ["save", "clear"] : [] : SongList.Count > 0 ? ["start", "mix", "options"] : [];

        private string[][] Rows()
        {
            if (Now)
                return Player.Active ? [["seek"], Keys, Extras, ["volume"]] : [["empty"]];
            if (OnRecords)
                return Records.Count > 0 ? [[Records.Key]] : [["empty"]];
            return SongList.Count > 0 ? [Actions, [List.Key]] : [["empty"]];
        }

        private string Home => Now ? Player.Active ? "play" : "empty" : OnRecords ? Records.Count > 0 ? Records.Key : "empty" : SongList.Count > 0 ? List.Key : "empty";

        public void Entered()
        {
            if (_opened)
            {
                // Something may have changed in another window.
                _last[_section] = Chosen?.Key ?? "";
                string open = Open?.Key ?? "";
                Read();
                if (open.Length > 0)
                    Open = Shown.Find(record => record.Key == open);
                _ = SongList;
            }
            _opened = true;
            if (!InMenu)
                Canvas.Choose(Rows().Any(row => row.Contains(Canvas.Selected)) ? Canvas.Selected : Home);
        }

        private void Arrive()
        {
            _come = 0;
            _changes++;
            Canvas.Choose(Home);
        }

        private void Show(string section)
        {
            if (Chosen is { } record && !Now && !Queue)
                _last[_section] = record.Key;
            (_section, Open, _direct, _back, _menu) = (section, null, false, "", null);
            Read();
            ToSong();
            Arrive();
        }

        public bool Turn(int step)
        {
            if (InMenu)
                return false;
            var names = Sections();
            Show(names[Wrap(Math.Max(0, names.IndexOf(_section)) + step, names.Count)]);
            return true;
        }

        public bool Back()
        {
            if (InMenu)
            {
                CloseMenu();
                return true;
            }
            if (Now && _back.Length > 0)
            {
                // Back to the list the song was chosen from.
                var (section, key) = (_back, _last.GetValueOrDefault(_back) ?? "");
                (_section, _back) = (section, "");
                Read();
                Open = Shown.Find(record => record.Key == key);
                ToSong();
                Arrive();
                return true;
            }
            if (Open is null || _direct)
                return false;
            Open = null;
            Arrive();
            return true;
        }

        public bool Move(int x, int y)
        {
            string at = Canvas.Selected;
            if (InMenu)
            {
                var choices = _menu!.Value.Read();
                int to = Math.Clamp(_menuAt + y, 0, choices.Count - 1);
                bool moved = to != _menuAt || at != "m:" + choices[to].Key;
                _menuAt = to;
                Canvas.Choose("m:" + choices[to].Key);
                return moved;
            }
            var rows = Rows();
            int row = Array.FindIndex(rows, keys => keys.Contains(at));
            if (row < 0 || !Canvas.Lit)
            {
                // After the mouse, the first move shows where it is.
                Canvas.Choose(row < 0 ? Home : at);
                return true;
            }
            if (Now && Player.Active)
            {
                if (x != 0 && at == "seek")
                {
                    Player.Seek(Math.Clamp(Player.PositionMs + x * 10_000, 0, Player.LengthMs));
                    return true;
                }
                if (x != 0 && at == "volume")
                    return Louder(x);
            }
            else if (OnRecords && Records.Count > 0)
            {
                if (!MoveRecord(x, y))
                    return false;
                Canvas.Choose(Records.Key);
                return true;
            }
            else if (List.Of(at) is not null)
            {
                // Left and right go a whole page along a long list.
                int to = Math.Clamp(List.At + (y != 0 ? y : x * List.Rows), 0, List.Count - 1);
                if (to != List.At)
                {
                    List.Take(to);
                    Canvas.Choose(List.Key);
                    return true;
                }
                if (y >= 0)
                    return false;
            }
            if (x != 0)
            {
                int to = Array.IndexOf(rows[row], at) + x;
                if (to < 0 || to >= rows[row].Length)
                    return false;
                Canvas.Choose(rows[row][to]);
                return true;
            }
            if (row + y < 0 || row + y >= rows.Length)
                return false;
            Canvas.Choose(rows[row + y] == Keys ? "play" : rows[row + y][0]);
            return true;
        }

        /// <summary>How the pad goes over the records, as they are placed.</summary>
        protected virtual bool MoveRecord(int x, int y) => Records.Step(x, y);

        /// <summary>Along a strip, with a way to go over several at once.</summary>
        protected bool Leap(int by, int many)
        {
            int to = Math.Clamp(Records.At + by + many, 0, Records.Count - 1);
            if (to == Records.At)
                return false;
            Records.Take(to);
            return true;
        }

        public void Scroll(int step)
        {
            if (InMenu)
                Move(0, step);
            else if (OnRecords)
            {
                if (Records.Count > 0 && (MoveRecord(0, step) || MoveRecord(step, 0)))
                    Canvas.Choose(Records.Key);
            }
            else if (!Now && List.Count > 0)
            {
                List.Take(List.At + step * 2);
                Canvas.Choose(List.Key);
            }
        }

        private bool Louder(int step)
        {
            int before = Player.Volume;
            Player.SetVolume(Math.Clamp(before + step * 5, 0, 100));
            return Player.Volume != before;
        }

        /// <summary>The triggers and − + change the volume from anywhere in the player.</summary>
        public bool Input(InputEvent input)
        {
            if (input is InputEventKey { Pressed: true, Keycode: Key.Minus or Key.KpSubtract or Key.Equal or Key.Plus or Key.KpAdd } key)
            {
                Louder(key.Keycode is Key.Minus or Key.KpSubtract ? -1 : 1);
                Host.Redraw();
                return true;
            }
            if (input is not InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft or JoyAxis.TriggerRight } motion)
                return false;
            int way = motion.Axis == JoyAxis.TriggerLeft ? -1 : 1;
            if (motion.AxisValue > 0.6f && _trigger != way)
            {
                (_trigger, _triggerFor) = (way, -0.35);
                Louder(way);
                Host.Redraw();
            }
            else if (motion.AxisValue < 0.4f && _trigger == way)
                _trigger = 0;
            return true;
        }

        public virtual void Tick(double delta)
        {
            _budget = 2;
            _come = Host.Still ? 1 : Math.Min(1, _come + (float)delta / 0.22f);
            Records.Tick(delta, Host.Still);
            List.Tick(delta, Host.Still);
            if (_trigger != 0 && !Canvas.HasFocus())
                _trigger = 0;
            if (_trigger != 0 && (_triggerFor += delta) > 0.09)
            {
                _triggerFor = 0;
                Louder(_trigger);
                Host.Redraw();
            }
            // The song ended or began: what was chosen may not be there any more.
            if (!InMenu && _opened && !Canvas.Keys.Contains(Canvas.Selected) && !Rows().Any(row => row.Contains(Canvas.Selected)))
                Canvas.Choose(Home);
        }

        public virtual void Left() { }

        // ---- What is done with it ----

        /// <summary>Play or pause, from anywhere in the player.</summary>
        public void Toggle()
        {
            if (Player.Active)
                Player.Toggle();
            else if (!Now && !Queue && Chosen is { Key: not "new" } record)
                Start(record);
            else
                Random();
            Host.Redraw();
        }

        private void Random()
        {
            if (Player.Queue.Tracks.Count > 0)
            {
                Player.Resume();
                return;
            }
            if (Host.Data.Music.AllTracks().Select(track => track.Id).ToArray() is not { Length: > 0 } all)
            {
                Library();
                return;
            }
            Player.SetShuffle(true);
            Player.Play(all, System.Random.Shared.Next(all.Length));
        }

        private void Library() => Screen.ShowMusic(Host.Profile!, Host.Return());

        private void Start(WiiRecord record, int at = 0)
        {
            if (Host.PlayRecord(record, at))
                Listen();
            else
                Host.Say(T("Todavía no tiene canciones.", "It has no songs yet."));
        }

        /// <summary>To the song that sounds, with the way back to the list.</summary>
        private void Listen()
        {
            if (Now)
                return;
            string from = _section;
            if (Chosen is { } record && !Queue)
                _last[from] = record.Key;
            bool open = Open is not null;
            (_section, _back) = ("now", open ? from : "");
            Open = null;
            Arrive();
        }

        private void Mix(WiiRecord record)
        {
            Player.SetShuffle(true);
            Start(record, System.Random.Shared.Next(Math.Max(1, record.Songs().Count)));
        }

        protected void Enter(int index)
        {
            Records.Take(index);
            if (Shown.ElementAtOrDefault(index) is not { } record)
                return;
            if (record.Key == "new")
            {
                NewList();
                return;
            }
            Open = record;
            ToSong();
            Arrive();
        }

        /// <summary>The mouse on a record that is not in front brings it; on the one in front, opens it.</summary>
        protected void Pick(int index)
        {
            if (index == Records.At)
                Enter(index);
            else
            {
                Records.Take(index);
                Canvas.Choose(Records.Key);
            }
        }

        private void NewList() => Screen.ShowPlaylistName(Host.ProfileId, Canvas, null, id =>
        {
            _last["playlists"] = "list" + id;
            if (_section == "playlists")
            {
                Read();
                Canvas.Choose(Home);
            }
            Host.Say(T("Playlist creada.", "Playlist created."));
        });

        private void PressSong(int index)
        {
            List.Take(index);
            if (!Queue)
                Start(Open!, index);
            else if (index > 0)
            {
                Player.JumpAhead(index);
                List.Jump(0);
                Canvas.Choose(List.Key);
            }
            else
                Player.Toggle();
        }

        private void ToDisc()
        {
            if (Player.Album is not { } album)
                return;
            _section = album.Section == MusicSection.Albums ? "albums" : "soundtracks";
            _last[_section] = "album" + album.Id;
            (_back, _direct) = ("", false);
            Read();
            Open = Shown.Find(record => record.Key == "album" + album.Id);
            ToSong();
            Arrive();
        }

        private void Like(long song)
        {
            bool on = !Host.Data.Music.FavoriteTracks(Host.ProfileId).Contains(song);
            Host.Data.Music.SetFavoriteTrack(Host.ProfileId, song, on);
            _changes++;
            Host.Say(on ? T("Añadida a favoritas.", "Added to favourites.") : T("Quitada de favoritas.", "Removed from favourites."));
        }

        private void ToList(long[] songs) => Screen.ShowAddToPlaylist(Host.ProfileId, Canvas, songs, () =>
        {
            _changes++;
            Host.Say(songs.Length == 1 ? T("Añadida a la playlist.", "Added to the playlist.") : T("Añadidas a la playlist.", "Added to the playlist."));
        });

        private void ClearQueue()
        {
            Player.Stop();
            Player.Queue.Clear();
            _changes++;
            Canvas.Choose(Home);
        }

        // ---- The options: one list, one direction ----

        public string? ExtraName => InMenu ? null : T("Opciones", "Options");

        public bool Extra()
        {
            if (InMenu)
            {
                CloseMenu();
                Host.Sound(WiiCue.Back);
                return true;
            }
            Host.Sound(WiiCue.Open);
            if (Now && Player.Track is { } playing)
                Menu(playing.Title, PlayingAbout, () => NowChoices(playing));
            else if (!Now && List.Of(Canvas.Selected) is { } at && at < SongList.Count)
                SongMenu(at);
            else if (Queue && SongList.Count > 0)
                Menu(T("Cola", "Queue"), Songs(SongList.Count), QueueChoices);
            else
                RecordMenu(Now || Queue ? null : Chosen);
            return true;
        }

        private void Menu(string title, string about, Func<IReadOnlyList<Choice>> read)
        {
            (_menu, _menuAt, _menuFirst, _menuFrom) = ((title, about, read), 0, 0, Canvas.Selected);
            _changes++;
            Canvas.Choose("m:" + read()[0].Key);
        }

        private void CloseMenu()
        {
            _menu = null;
            _changes++;
            Canvas.Choose(Rows().Any(row => row.Contains(_menuFrom)) ? _menuFrom : Home);
        }

        private Choice AddTo(long[] songs) => new("list", T("Añadir a una playlist", "Add to a playlist"), () => ToList(songs));
        private Choice Shelves => new("library", T("Biblioteca de música", "Music library"), Library);

        private List<Choice> NowChoices(MusicTrack song)
        {
            bool liked = Host.Data.Music.FavoriteTracks(Host.ProfileId).Contains(song.Id);
            return
            [
                new("like", liked ? T("Quitar de favoritas", "Remove from favourites") : T("Marcar favorita", "Mark as favourite"), () => Like(song.Id), liked), AddTo([song.Id]),
                new("disc", T("Ver el disco", "See the record"), ToDisc), new("queue", T("Ver la cola", "See the queue"), () => Show("queue")),
                new("stop", T("Detener la música", "Stop the music"), () =>
                {
                    Player.Stop();
                    Arrive();
                }), Shelves
            ];
        }

        private void SongMenu(int index)
        {
            var (song, record, queue) = (SongList[index], Open, Queue);
            var data = Host.Data.Music;
            Menu(song.Title, string.Join(" · ", new[] { song.Artist, song.DurationMs > 0 ? MusicTime(song.DurationMs) : "" }.Where(text => text.Length > 0)), () =>
            {
                bool liked = data.FavoriteTracks(Host.ProfileId).Contains(song.Id);
                List<Choice> choices = [new("play", T("Reproducir", "Play"), () => PressSong(index))];
                if (!queue || index > 1)
                    choices.Add(new("next", T("Reproducir después", "Play next"), () =>
                    {
                        if (queue && Player.Queue.Upcoming.ElementAtOrDefault(index) == song.Id)
                            Player.RemoveAhead(index);
                        Player.PlayNext(song.Id);
                        Host.Say(T("Sonará a continuación.", "It will play next."));
                    }));
                if (queue && index > 0)
                    choices.Add(new("remove", T("Quitar de la cola", "Remove from queue"), () =>
                    {
                        if (Player.Queue.Upcoming.ElementAtOrDefault(index) == song.Id)
                            Player.RemoveAhead(index);
                        _changes++;
                        Canvas.Choose(Home);
                    }));
                else if (!queue)
                    choices.Add(new("add", T("Añadir a la cola", "Add to the queue"), () =>
                    {
                        Player.Enqueue([song.Id]);
                        Host.Say(T("Añadida a la cola.", "Added to the queue."));
                    }));
                choices.Add(AddTo([song.Id]));
                choices.Add(new("like", liked ? T("Quitar de favoritas", "Remove from favourites") : T("Marcar favorita", "Mark as favourite"), () => Like(song.Id), liked));
                if (record?.List is { } list)
                {
                    bool Same() => data.PlaylistTracks(list.Id).ElementAtOrDefault(index)?.Id == song.Id;
                    void Carry(int to)
                    {
                        if (Same())
                            data.MoveInPlaylist(list.Id, index, to);
                        _changes++;
                        List.Take(to);
                        Canvas.Choose(List.Key);
                    }
                    if (index > 0)
                        choices.Add(new("up", T("Subir en la playlist", "Move up in the playlist"), () => Carry(index - 1)));
                    if (index < SongList.Count - 1)
                        choices.Add(new("down", T("Bajar en la playlist", "Move down in the playlist"), () => Carry(index + 1)));
                    choices.Add(new("remove", T("Quitar de la playlist", "Remove from playlist"), () =>
                    {
                        if (Same())
                            data.RemoveFromPlaylist(list.Id, index);
                        Entered();
                        Canvas.Choose(Home);
                    }));
                }
                return choices;
            });
        }

        private List<Choice> QueueChoices() =>
        [
            new("save", T("Guardar en una playlist", "Save to a playlist"), () => ToList([.. SongList.Select(song => song.Id)])), new("clear", T("Vaciar la cola", "Clear the queue"), ClearQueue), Shelves
        ];

        private void RecordMenu(WiiRecord? record)
        {
            var data = Host.Data.Music;
            if (record?.Key == "new")
                record = null;
            Menu(record?.Title ?? T("Música", "Music"), record?.About ?? "", () =>
            {
                List<Choice> choices = [];
                long[] songs = record is null ? [] : [.. record.Songs().Select(song => song.Id)];
                if (songs.Length > 0)
                    choices.AddRange(
                    [
                        new("play", T("Reproducir", "Play"), () => Start(record!)), new("mix", T("Reproducir en aleatorio", "Shuffle"), () => Mix(record!)),
                        new("add", T("Añadir a la cola", "Add to the queue"), () =>
                        {
                            Player.Enqueue(songs);
                            Host.Say(T("Añadidas a la cola.", "Added to the queue."));
                        }), AddTo(songs)
                    ]);
                if (record?.Album is { } album)
                {
                    bool liked = data.FavoriteAlbums(Host.ProfileId).Contains(album.Id);
                    choices.Add(new("like", liked ? T("Quitar disco de favoritos", "Remove record from favourites") : T("Marcar disco favorito", "Mark record as favourite"), () => data.SetFavoriteAlbum(Host.ProfileId, album.Id, !liked), liked, Stay: true));
                    if (data.AlbumGames(album.Id) is { Count: > 0 } games && Host.Data.Library.ListAll(Host.ProfileId).FirstOrDefault(game => game.Id == games[0]) is { } owner)
                        choices.Add(new("game", T("Ficha del juego", "Game details"), () => Screen.ShowMetadata(Host.Profile!, owner, Host.Return())));
                }
                if (record?.List is { } list)
                {
                    void Again()
                    {
                        _last[_section] = "list" + list.Id;
                        Entered();
                    }
                    choices.Add(new("rename", T("Cambiar nombre", "Rename"), () => Screen.ShowPlaylistName(Host.ProfileId, Canvas, list, _ => Again())));
                    choices.Add(new("image", T("Cambiar imagen", "Change image"), () => Screen.ShowPlaylistImage(Host.ProfileId, Canvas, list, Again)));
                    choices.Add(new("delete", T("Eliminar playlist", "Delete playlist"), () => Screen.ConfirmMusic(Canvas, "RoomPlaylistDelete", T($"¿Eliminar la playlist «{list.Name}»?", $"Delete the playlist \"{list.Name}\"?"), () =>
                    {
                        data.DeletePlaylist(Host.ProfileId, list.Id);
                        Open = null;
                        Read();
                        Arrive();
                    })));
                }
                if (Open is null && _section is "soundtracks" or "albums")
                {
                    string[] orders = [T("título", "title"), T("artista", "artist"), T("recientes", "recent")];
                    choices.Add(new("sort", T("Ordenar por: ", "Sort by: ") + orders[Screen._roomSort], () =>
                    {
                        Screen._roomSort = Wrap(Screen._roomSort + 1, 3);
                        _last[_section] = Chosen?.Key ?? "";
                        Read();
                    }, Stay: true));
                }
                if (_section == "playlists" && Open is null)
                    choices.Add(new("new", T("Nueva playlist", "New playlist"), NewList));
                choices.Add(Shelves);
                return choices;
            });
        }

        // ---- The keys at the foot ----

        public List<ControlHint> Hints()
        {
            bool controller = Screen._lastInput == InputKind.Controller;
            var symbols = Screen.CurrentSymbols();
            string confirm = controller ? LauncherInput.ButtonName((JoyButton)Screen._controls.Confirm, symbols) : "Enter", back = controller ? LauncherInput.ButtonName((JoyButton)Screen._controls.Back, symbols) : "Esc";
            if (InMenu)
                return [new(confirm, T("Elegir", "Choose"), null), new(back, T("Cerrar", "Close"), CloseMenu)];
            string act = OnRecords && Records.Count > 0 ? Chosen?.Key == "new" ? T("Crear", "Create") : T("Abrir", "Open") : !Now && List.Of(Canvas.Selected) is not null ? T("Reproducir", "Play") : T("Elegir", "Choose");
            string tabs = controller ? $"{LauncherInput.ButtonName(JoyButton.LeftShoulder, symbols)} {LauncherInput.ButtonName(JoyButton.RightShoulder, symbols)}" : "Q E";
            return
            [
                new(confirm, act, null), new(tabs, T("Secciones", "Sections"), () => Turn(1)), new(Screen.HintKey(ShortcutAction.Inspect), Player.Playing ? T("Pausa", "Pause") : T("Reproducir", "Play"), Toggle),
                new(Screen.HintKey(ShortcutAction.ViewOptions), T("Opciones", "Options"), () => Extra()), new(Screen.HintKey(ShortcutAction.Music), T("Música", "Music"), () => Screen.OpenMusicControls(Host.Profile!))
            ];
        }

        // ---- The look: what each interface draws ----

        /// <summary>The colours of the letters on the page, soft and of what is chosen.</summary>
        protected abstract Color Ink { get; }
        protected abstract Color Soft { get; }
        protected abstract Color Focus { get; }
        /// <summary>The letters of the menu and of the list of songs, that go over their own panel.</summary>
        protected virtual Color PanelInk => Ink;
        protected virtual Color PanelSoft => Soft;
        public abstract void Backdrop(WiiCanvas canvas);
        /// <summary>The tabs and what is always there.</summary>
        protected abstract void DrawFrame(WiiCanvas canvas);
        protected abstract void DrawRecords(WiiCanvas canvas);
        protected abstract void DrawNow(WiiCanvas canvas);
        protected abstract void Panel(WiiCanvas canvas, Rect2 area);
        /// <summary>A button around its middle; says the colour of its letters.</summary>
        protected abstract Color Button(WiiCanvas canvas, Rect2 own, float warm, bool on, string key);
        /// <summary>A row of the list of songs or of the options; says the colour of its letters.</summary>
        protected abstract Color Row(WiiCanvas canvas, Rect2 area, float warm, bool on);
        protected abstract (Color Bed, string[] Fill, float Radius) Bar { get; }
        /// <summary>The page of a record: its cover, its name, its buttons and the list, whose rows are the songs seen.</summary>
        protected abstract (Rect2 Cover, Rect2 Words, Rect2 Actions, Rect2 List) Sheet { get; }
        protected virtual float Rounding => 8;
        /// <summary>How much higher the page goes when there is nothing on it.</summary>
        protected virtual float Raise => 0;
        protected virtual WiiAlign WordsAlign => WiiAlign.Middle;

        public void Draw(WiiCanvas canvas)
        {
            bool asleep = canvas.Asleep;
            if (!asleep && !InMenu)
            {
                Records.Sync(canvas);
                List.Sync(canvas);
            }
            canvas.Asleep |= InMenu;
            DrawFrame(canvas);
            float eased = 1 - (1 - _come) * (1 - _come);
            using (canvas.Group(0, 18 * (1 - eased), alpha: eased))
                if (Now)
                    if (Player.Active)
                        DrawNow(canvas);
                    else
                        Nothing(canvas, T("No suena nada", "Nothing is playing"), Any ? T("Pon toda tu música o elige un disco en las otras secciones.", "Play all your music or choose a record in the other sections.")
                            : T("Añade música desde la biblioteca.", "Add music from the library."), Any ? T("Reproducir al azar", "Shuffle all") : T("Biblioteca de música", "Music library"), Random);
                else if (OnRecords)
                    if (Records.Count > 0)
                        DrawRecords(canvas);
                    else
                        Nothing(canvas, T("Aquí todavía no hay discos", "There are no records here yet"), T("Impórtalos desde la biblioteca de música.", "Import them from the music library."), T("Biblioteca de música", "Music library"), Library);
                else if (SongList.Count > 0)
                    DrawSheet(canvas);
                else if (Queue)
                    Nothing(canvas, T("La cola está vacía", "The queue is empty"), T("Añade canciones con sus opciones o pon toda tu música.", "Add songs from their options or play all your music."), Any ? T("Reproducir al azar", "Shuffle all") : T("Biblioteca de música", "Music library"), Random);
                else
                    Nothing(canvas, Open?.Title ?? "", T("Todavía no tiene canciones. Añádelas con las opciones de cualquier canción.", "It has no songs yet. Add them from the options of any song."), T("Opciones", "Options"), () => RecordMenu(Open));
            canvas.Asleep = asleep;
            if (InMenu)
                DrawMenu(canvas);
        }

        private bool Any => Host.Data.Music.Albums().Count > 0;

        private void Nothing(WiiCanvas canvas, string title, string text, string button, Action press)
        {
            using var _ = canvas.Group(0, -Raise);
            canvas.Text(720, 312, title, 46, Ink, WiiAlign.Middle, bold: true, max: 900);
            canvas.Words(720, 366, 760, text, 27, Soft, 2);
            Press(canvas, "empty", new Rect2(520, 446, 400, 72), button, button, press, size: 30);
        }

        private void DrawMenu(WiiCanvas canvas)
        {
            var (title, about, read) = _menu!.Value;
            var choices = read();
            _menuAt = Math.Clamp(_menuAt, 0, choices.Count - 1);
            if (canvas.Selected.StartsWith("m:") && choices.ToList().FindIndex(choice => "m:" + choice.Key == canvas.Selected) is >= 0 and var pointed)
                _menuAt = pointed;
            _menuFirst = Math.Clamp(Math.Clamp(_menuFirst, _menuAt - MenuRows + 1, _menuAt), 0, Math.Max(0, choices.Count - MenuRows));
            canvas.Fill(canvas.Full, 0, new Color(0, 0, 0, 0.5f));
            canvas.Target("m-out", canvas.Full, T("Cerrar", "Close"), CloseMenu, WiiCue.Back, mouse: true);
            int seen = Math.Min(MenuRows, choices.Count);
            const float tall = 56;
            float head = about.Length > 0 ? 112 : 84, high = head + seen * tall + 22;
            var area = new Rect2(420, 392 - high / 2, 600, high);
            // Some panels are of glass, and the options are read over a whole one.
            canvas.Fill(area.Grow(-3), Rounding, new Color(0, 0, 0, 0.88f));
            Panel(canvas, area);
            canvas.Text(720, area.Position.Y + 44, title, 33, PanelInk, WiiAlign.Middle, bold: true, max: 540);
            canvas.Text(720, area.Position.Y + 84, about, 23, PanelSoft, WiiAlign.Middle, max: 540);
            for (int index = _menuFirst; index < _menuFirst + seen; index++)
            {
                var choice = choices[index];
                string key = "m:" + choice.Key;
                var row = new Rect2(area.Position.X + 20, area.Position.Y + head + (index - _menuFirst) * tall, 560, tall - 4);
                float warm = canvas.Warm(key, canvas.Target(key, row, choice.Text + (choice.On ? T(", activado", ", on") : ""), () =>
                {
                    if (!choice.Stay)
                        CloseMenu();
                    choice.Press();
                    _changes++;
                }));
                var ink = Row(canvas, row, warm, false);
                canvas.Text(row.Position.X + 26, row.GetCenter().Y, choice.Text, 27, ink, bold: warm > 0.5f, max: 480);
                if (choice.On)
                    canvas.Text(row.End.X - 26, row.GetCenter().Y, "★", 26, ink, WiiAlign.Right);
            }
            if (choices.Count > seen)
                foreach (var (there, y, way) in new[] { (_menuFirst > 0, area.Position.Y + head - 8, -1), (_menuFirst + seen < choices.Count, area.End.Y - 14, 1) })
                    if (there)
                        canvas.Shape([new(710, y - 4 * way), new(730, y - 4 * way), new(720, y + 6 * way)], PanelInk);
        }

        // ---- The pieces ----

        protected float Press(WiiCanvas canvas, string key, Rect2 area, string face, string label, Action press, bool on = false, float size = 0, WiiCue cue = WiiCue.Select)
        {
            float warm = canvas.Warm(key, canvas.Target(key, area, label + (on ? T(", activado", ", on") : ""), press, cue));
            using var _ = canvas.Group(area.GetCenter().X, area.GetCenter().Y, 1 + 0.05f * warm);
            var ink = Button(canvas, new Rect2(-area.Size / 2, area.Size), warm, on, key);
            if (face.StartsWith('='))
                PlayerGlyph(canvas, face[1..], size > 0 ? size : Math.Min(area.Size.X, area.Size.Y) * 0.48f, ink);
            else
                canvas.Text(0, 0, face, size > 0 ? size : Math.Clamp(area.Size.Y * 0.42f, 21, 28), ink, WiiAlign.Middle, bold: true, max: area.Size.X - Math.Min(30, area.Size.X * 0.14f));
            return warm;
        }

        /// <summary>The sections, for the mouse; the shoulders go through them.</summary>
        protected void Tabs(WiiCanvas canvas, Func<int, int, Rect2> place, Action<Rect2, string, bool, float> draw)
        {
            var names = Sections();
            for (int index = 0; index < names.Count; index++)
            {
                string name = names[index];
                var area = place(index, names.Count);
                canvas.Target("tab-" + name, area, NameOf(name), () => Show(name), WiiCue.Page, mouse: true);
                draw(area, name, name == _section, canvas.Warm("tab-" + name, !canvas.Asleep && canvas.Selected == "tab-" + name));
            }
        }

        /// <summary>The names of the shoulders, beside the sections.</summary>
        protected void Shoulders(WiiCanvas canvas, Vector2 left, Vector2 right, Color ink)
        {
            bool controller = Screen._lastInput == InputKind.Controller;
            var symbols = Screen.CurrentSymbols();
            foreach (var (at, button, key) in new[] { (left, JoyButton.LeftShoulder, "Q"), (right, JoyButton.RightShoulder, "E") })
            {
                canvas.Edge(new Rect2(at.X - 24, at.Y - 16, 48, 32), 9, 2.5f, ink);
                canvas.Text(at.X, at.Y, controller ? LauncherInput.ButtonName(button, symbols) : key, 21, ink, WiiAlign.Middle, bold: true, max: 42);
            }
        }

        /// <summary>The five buttons of the player, the middle one larger.</summary>
        protected void Transport(WiiCanvas canvas, float x, float y, float size, float gap, float main = 1.3f, float wide = 1)
        {
            var repeat = Player.Queue.Repeat;
            for (int index = 0; index < Keys.Length; index++)
            {
                (string icon, string label, Action press, bool on) = Keys[index] switch
                {
                    "shuffle" => ("shuffle", Player.Queue.Shuffle ? T("Aleatorio: sí", "Shuffle: on") : T("Aleatorio: no", "Shuffle: off"), () => Player.SetShuffle(!Player.Queue.Shuffle), Player.Queue.Shuffle),
                    "previous" => ("previous", T("Canción anterior", "Previous song"), Player.Previous, false), "next" => ("next", T("Canción siguiente", "Next song"), Player.Next, false),
                    "repeat" => (repeat == MusicRepeat.One ? "repeat-one" : "repeat", repeat switch { MusicRepeat.Off => T("Repetir: no", "Repeat: off"), MusicRepeat.All => T("Repetir: todo", "Repeat: all"), _ => T("Repetir: una", "Repeat: one") },
                        () => Player.SetRepeat((MusicRepeat)(((int)repeat + 1) % 3)), repeat != MusicRepeat.Off),
                    _ => (Player.Playing ? "pause" : "play", Player.Playing ? T("Pausa", "Pause") : T("Reproducir", "Play"), (Action)Player.Toggle, false)
                };
                float own = index == 2 ? size * main : size, apart = (index - 2) * (size * wide + gap) + Math.Sign(index - 2) * size * wide * (main - 1) / 2;
                Press(canvas, Keys[index], new Rect2(x + apart - own * wide / 2, y - own / 2, own * wide, own), "=" + icon, label, press, on);
            }
        }

        /// <summary>What can be done with the song, in words, along a row.</summary>
        protected void ExtraRow(WiiCanvas canvas, Rect2 area, float gap = 14, float size = 0)
        {
            var keys = Extras;
            float wide = (area.Size.X - gap * (keys.Length - 1)) / keys.Length;
            for (int index = 0; index < keys.Length; index++)
            {
                bool liked = Player.Track is { } song && Liked(song.Id);
                var (text, press, on) = keys[index] switch
                {
                    "like" => (liked ? "★ " + T("Favorita", "Favourite") : T("Favorita", "Favourite"), (Action)(() => { if (Player.Track is { } track) Like(track.Id); }), liked),
                    "list" => (T("A una playlist", "To a playlist"), () => { if (Player.Track is { } track) ToList([track.Id]); }, false),
                    "disc" => (T("Ver el disco", "See record"), ToDisc, false),
                    var other => OwnExtra(other)
                };
                Press(canvas, keys[index], new Rect2(area.Position.X + index * (wide + gap), area.Position.Y, wide, area.Size.Y), text, text, press, on, size);
            }
        }
        protected virtual (string Text, Action Press, bool On) OwnExtra(string key) => (key, () => { }, false);

        protected bool Liked(long song)
        {
            _ = SongList;
            return _liked.Contains(song);
        }

        private void Line(WiiCanvas canvas, string key, Rect2 area, float part, string label, Action<float> to)
        {
            float warm = canvas.Warm(key, canvas.Target(key, area.Grow(12), label, () =>
            {
                // The mouse goes to where it points; with the controller, confirming pauses.
                if (Screen._lastInput == InputKind.Mouse)
                    to(Math.Clamp((canvas.MouseAt.X - area.Position.X) / area.Size.X, 0, 1));
                else
                    Player.Toggle();
            }));
            var (bed, fill, radius) = Bar;
            part = Math.Clamp(part, 0, 1);
            float y = area.GetCenter().Y, at = area.Position.X + area.Size.X * part;
            canvas.Fill(area, radius, Contrast ? Colors.DimGray : bed);
            if (part > 0.002f)
                canvas.Fill(area with { Size = new(Math.Max(Math.Min(area.Size.Y, 8), area.Size.X * part), area.Size.Y) }, radius, Contrast ? ["ffff00", "ffff00"] : fill);
            if (warm < 0.02f)
                return;
            canvas.Edge(area.Grow(5), radius + 4, 4, Focus with { A = warm });
            canvas.Dot(at, y, (area.Size.Y / 2 + 9) * warm, Focus);
            foreach (int side in new[] { -1, 1 })
            {
                float x = (side < 0 ? area.Position.X : area.End.X) + side * 20;
                canvas.Shape([new(x - 5 * side, y - 9), new(x + 6 * side, y), new(x - 5 * side, y + 9)], Focus with { A = warm });
            }
        }

        protected void Seek(WiiCanvas canvas, Rect2 area) => Line(canvas, "seek", area, Player.LengthMs > 0 ? Player.PositionMs / (float)Player.LengthMs : 0, $"{T("Tiempo", "Time")}: {Elapsed} / {Length}", to => Player.Seek((long)(to * Player.LengthMs)));

        /// <summary>The volume, with its sign before and its number after.</summary>
        protected void Volume(WiiCanvas canvas, Rect2 area, Color ink, float size = 24)
        {
            using (canvas.Group(area.Position.X - 52, area.GetCenter().Y))
                PlayerGlyph(canvas, "audio", size * 1.2f, ink);
            Line(canvas, "volume", area, Player.Volume / 100f, $"{T("Volumen", "Volume")}: {Player.Volume}", to => Player.SetVolume((int)MathF.Round(to * 20) * 5));
            canvas.Text(area.End.X + 34, area.GetCenter().Y, Player.Volume.ToString(), size, ink, bold: true);
        }

        private Texture2D? Load(string key, Func<Texture2D?> load)
        {
            // Few new covers in each frame, so that a page full of them does not stop the picture.
            if (!_covers.Contains(key))
            {
                if (_budget <= 0)
                    return null;
                _budget--;
                _covers.Add(key);
            }
            return Host.Picture(key, load);
        }

        protected Texture2D? Cover(WiiRecord record) => record.Cover is { } media ? Load("cover:" + media, () => Screen.LoadAlbumArt(media))
            : record.List is { TrackCount: > 0 } list ? Load($"list:{list.Id}:{list.TrackCount}", () => Screen.MusicEntryArt(new MusicEntry(MusicEntryKind.Playlist, $"playlist:{list.Id}", list.Name, "", Playlist: list))) : null;
        protected Texture2D? PlayingArt => (Player.Album?.Cover ?? Player.Album?.Cd) is { } media ? Load("cover:" + media, () => Screen.LoadAlbumArt(media)) : null;
        protected static Color Blank(string title) => ConsoleDeck.Blank(title);

        /// <summary>A cover whole in its place; what one of another shape leaves is filled with itself, soft.</summary>
        protected void Art(WiiCanvas canvas, Texture2D? art, string title, Rect2 own, float radius, string icon = "music")
        {
            canvas.Fill(own, radius, Contrast ? new Color("222222") : Blank(title));
            if (art is null)
            {
                using var _ = canvas.Group(own.GetCenter().X, own.GetCenter().Y);
                PlayerGlyph(canvas, icon, Math.Min(own.Size.X, own.Size.Y) * 0.44f, Colors.White);
                return;
            }
            var size = art.GetSize();
            if (Math.Abs(size.X / size.Y - own.Size.X / own.Size.Y) < 0.08f)
                canvas.Picture(art, own, radius);
            else
            {
                canvas.Picture(art, own, radius, alpha: 0.34f);
                canvas.Fit(art, own.Grow(-Math.Min(radius * 0.3f, 8)));
            }
        }

        protected void Sleeve(WiiCanvas canvas, WiiRecord record, Rect2 own, float radius) => Art(canvas, Cover(record), record.Title, own, radius, record.Icon);

        /// <summary>The record as a round thing: a planet or a bubble.</summary>
        protected void Orb(WiiCanvas canvas, WiiRecord record, float x, float y, float radius, float turn = 0)
        {
            var art = Cover(record);
            canvas.Disc(art, x, y, radius, turn, Contrast ? new Color("222222") : Blank(record.Title));
            if (art is not null)
                return;
            using var _ = canvas.Group(x, y);
            PlayerGlyph(canvas, record.Icon, radius * 0.86f, Colors.White);
        }

        protected bool Plays(WiiRecord record) => Player.Active && Host.PlayingKey == record.Key;

        /// <summary>Declares the place of a record and says how chosen it is.</summary>
        protected float Place(WiiCanvas canvas, int index, Rect2 area, bool pick = false)
        {
            // Where the records move, the mouse only brings one to the front when it is pressed.
            bool aside = pick && index != Records.At;
            var record = Shown[index];
            canvas.Target((aside ? "aside" : Records.Prefix) + index, area, $"{record.Title}. {record.About}", () => { if (pick) Pick(index); else Enter(index); }, aside ? WiiCue.Hover : WiiCue.Open, mouse: aside);
            return canvas.Warm(Records.Prefix + index, index == Records.At);
        }

        /// <summary>The bars of a song that sounds, small, over its record.</summary>
        protected void Beat(WiiCanvas canvas, float x, float y, float size, Color ink)
        {
            for (int bar = 0; bar < 3; bar++)
            {
                float tall = size * (Player.Playing && !Host.Still ? 0.35f + 0.65f * Math.Abs(MathF.Sin(Clock * (3.2f + bar) + bar * 1.7f)) : 0.4f + bar % 2 * 0.3f);
                canvas.Fill(new Rect2(x + (bar - 1.5f) * size * 0.36f, y + size / 2 - tall, size * 0.25f, tall), 1, ink);
            }
        }

        private void DrawSheet(WiiCanvas canvas)
        {
            var (cover, words, actions, list) = Sheet;
            var songs = SongList;
            string title = Open?.Title ?? T("Cola de reproducción", "Play queue"), about = Open?.About ?? $"{Songs(songs.Count)} · {MusicTime(songs.Sum(song => song.DurationMs))}";
            if (Open is { } record)
                Sleeve(canvas, record, cover, Rounding);
            else
                Art(canvas, PlayingArt, title, cover, Rounding, "queue");
            canvas.Edge(cover, Rounding, 3, Ink with { A = 0.55f });
            float x = WordsAlign == WiiAlign.Middle ? words.GetCenter().X : words.Position.X;
            int lines = canvas.Words(x, words.Position.Y + 20, words.Size.X, title, 34, Ink, 2, WordsAlign, bold: true, gap: 1.12f);
            canvas.Words(x, words.Position.Y + 28 + lines * 38, words.Size.X, about, 23, Soft, 2, WordsAlign);

            var keys = Actions;
            float wide = (actions.Size.X - 14 * (keys.Length - 1)) / keys.Length;
            for (int index = 0; index < keys.Length; index++)
            {
                var (text, press) = keys[index] switch
                {
                    "start" => (T("Reproducir", "Play"), (Action)(() => Start(Open!))), "mix" => (T("Aleatorio", "Shuffle"), () => Mix(Open!)), "options" => (T("Opciones", "Options"), () => RecordMenu(Open)),
                    "save" => (T("Guardar como playlist", "Save as playlist"), () => ToList([.. SongList.Select(song => song.Id)])), _ => (T("Vaciar la cola", "Clear the queue"), ClearQueue)
                };
                Press(canvas, keys[index], new Rect2(actions.Position.X + index * (wide + 14), actions.Position.Y, wide, actions.Size.Y), text, text, press);
            }

            Panel(canvas, list.Grow(12));
            float tall = list.Size.Y / List.Rows, size = Math.Clamp(tall * 0.5f, 21, 27);
            for (int index = List.From; index < List.Until; index++)
            {
                var (song, at) = (songs[index], index);
                var area = new Rect2(list.Position.X, list.Position.Y + (index - List.From) * tall, list.Size.X - (List.Lines > List.Rows ? 16 : 0), tall - 3);
                bool now = Queue ? index == 0 && Player.Active : Player.Track?.Id == song.Id;
                string key = List.Prefix + index, time = song.DurationMs > 0 ? MusicTime(song.DurationMs) : "";
                float warm = canvas.Warm(key, canvas.Target(key, area, $"{song.Title}. {song.Artist}", () => PressSong(at), WiiCue.Big));
                var ink = Row(canvas, area, warm, now);
                float y = area.GetCenter().Y;
                if (now)
                    Beat(canvas, area.Position.X + 34, y, size * 0.8f, ink);
                else
                    canvas.Text(area.Position.X + 34, y, (Queue ? index : index + 1).ToString(), size * 0.92f, ink, WiiAlign.Middle);
                // Whose the song is, when the list mixes several.
                bool mixed = Queue || Open?.Album is null;
                float right = 24 + canvas.Wide("00:00", size) + (_liked.Contains(song.Id) ? 34 : 0), room = area.Size.X - 70 - right;
                float taken = canvas.Text(area.Position.X + 70, y, song.Title, size, ink, bold: now || warm > 0.5f, max: mixed && song.Artist.Length > 0 ? room * 0.66f : room);
                if (mixed && song.Artist.Length > 0 && room - taken > 90)
                    canvas.Text(area.Position.X + 88 + taken, y, song.Artist, size * 0.86f, ink with { A = ink.A * 0.82f }, max: room - taken - 22);
                if (_liked.Contains(song.Id))
                    canvas.Text(area.End.X - right + 8, y, "★", size, ink);
                canvas.Text(area.End.X - 16, y, time, size, ink, WiiAlign.Right);
            }
            ScrollLine(canvas, List, new Rect2(list.End.X - 7, list.Position.Y, 7, list.Size.Y - 3));
        }

        protected void ScrollLine(WiiCanvas canvas, ConsoleList list, Rect2 area)
        {
            if (list.Lines <= list.Rows)
                return;
            float all = area.Size.Y, size = Math.Max(32, all * list.Rows / list.Lines);
            canvas.Fill(area, 3, PanelInk with { A = 0.22f });
            canvas.Fill(new Rect2(area.Position.X, area.Position.Y + (all - size) * list.Shown / (list.Lines - list.Rows), area.Size.X, size), 3, Focus);
        }

        /// <summary>How the song sounds now, in bands from 0 to 1; still when nothing plays.</summary>
        protected float[] Levels(int bands)
        {
            if (_levels.Length != bands)
                _levels = new float[bands];
            var heard = Player.Playing ? Player.Spectrum(bands) : null;
            float step = Math.Min(0.05f, (float)Screen.GetProcessDeltaTime()) * 5;
            for (int index = 0; index < bands; index++)
                _levels[index] = Math.Max(_levels[index] - step, Math.Clamp(heard?.ElementAtOrDefault(index) ?? 0, 0, 1));
            return _levels;
        }
    }
}
