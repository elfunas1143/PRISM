using Godot;
using ProjectLauncher.Core;

/// <summary>The players of the interfaces after a console: what they do; each console draws its own.</summary>
public partial class ProfilesScreen
{
    private abstract class ConsoleMusic : ConsolePage
    {
        private List<WiiRecord> _records = [];
        private int _part, _changes;
        private IReadOnlyList<MusicTrack>? _songs;
        private (string, long?, int, int, bool, int) _read;
        private IReadOnlySet<long> _liked = new HashSet<long>();
        private string _wanted;
        private bool _seen;
        protected ConsoleList List { get; }
        protected ConsoleList Discs { get; }

        protected ConsoleMusic(ConsoleDeck deck, string at, int part, int rows, int columns = 1, int discs = 5) : base(deck)
        {
            _wanted = at.Length > 0 ? at : deck.PlayingKey;
            _part = part >= 0 ? part : _wanted.StartsWith("list") || _wanted == "favourites" ? 1 : 0;
            List = new ConsoleList("song", columns, rows);
            Discs = new ConsoleList("disc", discs, 1, across: true);
            Lists.AddRange([List, Discs]);
            Read();
            if (Player.Track is { } playing)
                List.Jump(Math.Max(0, Songs.ToList().FindIndex(song => song.Id == playing.Id)));
        }

        protected LauncherMusic Player => Screen._music;
        protected bool Queue => _part == 2;
        protected int Part => _part;
        protected WiiRecord? Chosen => Queue ? null : _records.ElementAtOrDefault(Discs.At);
        protected string Name => Chosen?.Title ?? (Queue ? T("Cola de reproducción", "Play queue") : T("Sin música todavía", "No music yet"));
        protected string PlayingName => Player.Track?.Title ?? Chosen?.Title ?? Name;
        protected string PlayingAbout => Player.Track is { } track ? Player.Loading ? T("Cargando…", "Loading…") : string.Join(" · ", new[] { track.Artist, Player.Album?.Title ?? "" }.Where(text => text.Length > 0).Distinct()) : Chosen?.About ?? "";
        protected int Number => Player.Active ? Player.Queue.Current + 1 : Songs.Count == 0 ? 0 : List.At + 1;
        protected string Now => MusicTime(Player.PositionMs);
        protected string Length => MusicTime(Player.LengthMs);
        private bool OnSong => List.Of(Canvas.Selected) is not null;
        private int Song => List.At;
        public override string HintKey => $"{_part}{Discs.At}{Song}{_changes}";
        public override string? ExtraName => OnSong ? T("Opciones de la canción", "Song options") : T("Opciones del disco", "Record options");
        public override string Spoken => OnSong && Song < Songs.Count ? $"{Songs[Song].Title}. {Songs[Song].Artist}" : Canvas.SelectedLabel;
        protected override string Start => Songs.Count > 0 ? List.Key : "tab" + _part;
        protected override bool Returns(ConsoleList list) => true;

        protected override Func<ConsoleDeck, ConsolePage> Remake()
        {
            var (key, part) = (Chosen?.Key ?? _wanted, _part);
            return deck => deck.Skin.Music(key, part);
        }

        private void Read()
        {
            var music = Deck.Data.Music;
            _records = [];
            string Count(int count) => count == 1 ? T("1 canción", "1 song") : T($"{count} canciones", $"{count} songs");
            if (Deck.Profile is not null && _part == 0)
                _records.AddRange(music.Albums().OrderBy(album => album.GameTitle ?? album.Title, StringComparer.CurrentCultureIgnoreCase)
                    .Select(album => new WiiRecord("album" + album.Id, album.Title, Count(album.TrackCount), () => music.Tracks(album.Id), album.Cover ?? album.Cd)));
            else if (Deck.Profile is not null && _part == 1)
            {
                if (music.FavoriteTracks(Deck.ProfileId) is { Count: > 0 } favourites)
                    _records.Add(new("favourites", T("Favoritas", "Favourites"), Count(favourites.Count), () => [.. music.TracksById(music.FavoriteTracks(Deck.ProfileId)).Values.OrderBy(track => track.Title, StringComparer.CurrentCultureIgnoreCase)], null));
                _records.AddRange(music.Playlists(Deck.ProfileId).Select(list => new WiiRecord("list" + list.Id, list.Name, Count(list.TrackCount), () => music.PlaylistTracks(list.Id), list.Image, list)));
            }
            Discs.Count = _records.Count;
            Discs.Take(Math.Max(0, _records.FindIndex(record => record.Key == _wanted)));
            _changes++;
        }

        protected IReadOnlyList<MusicTrack> Songs
        {
            get
            {
                var queue = Player.Queue;
                var now = Queue ? ("queue", queue.CurrentTrack, queue.Tracks.Count, queue.Current, queue.Shuffle, _changes) : (Chosen?.Key ?? "", null, 0, 0, false, _changes);
                if (_songs is not null && now == _read)
                    return _songs;
                _read = now;
                _liked = Deck.Data.Music.FavoriteTracks(Deck.ProfileId);
                if (Queue)
                {
                    // In the order they will be heard, from the one playing.
                    var ahead = queue.Upcoming;
                    var known = Deck.Data.Music.TracksById(ahead);
                    _songs = [.. ahead.Select(id => known.GetValueOrDefault(id) ?? new MusicTrack(id, 0, "?", "", 0, 0, 0, ""))];
                }
                else
                    _songs = Chosen?.Songs() ?? [];
                List.Count = _songs.Count;
                List.Take(List.At);
                return _songs;
            }
        }

        public override void Entered()
        {
            if (_seen)
            {
                // A record or a playlist may have changed inside.
                _wanted = Chosen?.Key ?? _wanted;
                Read();
            }
            _seen = true;
            _ = Songs;
            base.Entered();
        }

        private void Show(int part)
        {
            if (_part == part)
                return;
            _wanted = Chosen?.Key ?? _wanted;
            _part = part;
            Discs.Jump(0);
            Read();
            List.Jump(0);
        }

        public override bool Turn(int step)
        {
            Show(Wrap(_part + step, 3));
            Canvas.Choose("tab" + _part);
            return true;
        }

        public override bool Move(int x, int y)
        {
            if (Canvas.Lit && x != 0)
            {
                if (Canvas.Selected == "seek" && Player.Active)
                {
                    Player.Seek(Math.Clamp(Player.PositionMs + x * 10_000, 0, Player.LengthMs));
                    return true;
                }
                if (Canvas.Selected == "volume")
                {
                    int before = Player.Volume;
                    Player.SetVolume(before + x * 5);
                    return Player.Volume != before;
                }
            }
            int disc = Discs.At;
            if (!base.Move(x, y))
                return false;
            if (Discs.At != disc)
                List.Jump(0);
            return true;
        }

        private void PressSong(int index)
        {
            List.Take(index);
            if (!Queue)
                Deck.PlayRecord(Chosen!, index);
            else if (index > 0)
            {
                Player.JumpAhead(index);
                List.Jump(0);
                Canvas.Choose(List.Key);
            }
            else
                Player.Toggle();
        }

        protected void Play()
        {
            if (Player.Active)
                Player.Toggle();
            else if (Queue || Chosen is null)
                Deck.ToggleMusic();
            else if (!Deck.PlayRecord(Chosen, Song))
                Deck.Say(T("Todavía no tiene canciones.", "It has no songs yet."));
        }

        private void Skip(Action how)
        {
            if (Player.Active)
                how();
            else
                Deck.Say(T("No hay nada en reproducción.", "Nothing is playing."));
        }

        private void NewList() => Screen.ShowPlaylistName(Deck.ProfileId, Canvas, null, id =>
        {
            _wanted = "list" + id;
            Read();
            Canvas.Choose(Discs.Key);
        });

        // ---- What can be done with a song or with a record ----

        public override bool Extra()
        {
            Deck.Sounds?.Play(WiiCue.Open);
            if (OnSong && Song < Songs.Count)
                SongOptions();
            else
                RecordOptions();
            return true;
        }

        private void SongOptions()
        {
            var (index, song, record, queue) = (Song, Songs[Song], Chosen, Queue);
            Deck.Open(new ConsoleSheet(Deck, deck =>
            {
                string T(string spanish, string english) => deck.T(spanish, english);
                var (music, data) = (deck.Screen._music, deck.Data.Music);
                bool liked = data.FavoriteTracks(deck.ProfileId).Contains(song.Id);
                void Done(string text, Action what)
                {
                    what();
                    deck.Say(text);
                    deck.Close();
                }
                List<ConsoleSheet.Choice> choices =
                [
                    new("play", T("Reproducir", "Play"), () =>
                    {
                        if (!queue && record is not null)
                            deck.PlayRecord(record, index);
                        else if (index > 0 && music.Queue.Upcoming.ElementAtOrDefault(index) == song.Id)
                            music.JumpAhead(index);
                        else if (!music.Playing)
                            music.Toggle();
                        deck.Close();
                    }),
                    new("next", T("Reproducir después", "Play next"), () => Done(T("Sonará a continuación.", "It will play next."), () => music.PlayNext(song.Id))),
                    new("add", T("Añadir a la cola", "Add to the queue"), () => Done(T("Añadida a la cola.", "Added to the queue."), () => music.Enqueue([song.Id]))),
                    new("list", T("Añadir a una playlist", "Add to a playlist"), () => deck.Screen.ShowAddToPlaylist(deck.ProfileId, deck.Canvas, [song.Id], () => deck.Say(T("Añadida a la playlist.", "Added to the playlist.")))),
                    new("like", liked ? T("Favorita ★", "Favourite ★") : T("Marcar favorita", "Mark as favourite"), () =>
                    {
                        data.SetFavoriteTrack(deck.ProfileId, song.Id, !liked);
                        deck.Page.Entered();
                    }, liked)
                ];
                if (queue && index > 0)
                    choices.Add(new("remove", T("Quitar de la cola", "Remove from queue"), () => Done(T("Quitada de la cola.", "Removed from the queue."), () =>
                    {
                        if (music.Queue.Upcoming.ElementAtOrDefault(index) == song.Id)
                            music.RemoveAhead(index);
                    })));
                else if (record?.List is { } list)
                    choices.Add(new("remove", T("Quitar de la playlist", "Remove from playlist"), () => Done(T("Quitada de la playlist.", "Removed from the playlist."), () =>
                    {
                        if (data.PlaylistTracks(list.Id).ElementAtOrDefault(index)?.Id == song.Id)
                            data.RemoveFromPlaylist(list.Id, index);
                    })));
                return (song.Title, string.Join(" · ", new[] { song.Artist, song.DurationMs > 0 ? MusicTime(song.DurationMs) : "" }.Where(text => text.Length > 0)), choices);
            }) { Origin = List.Key });
        }

        private void RecordOptions()
        {
            var (record, queue) = (Chosen, Queue);
            string origin = Canvas.Selected;
            Deck.Open(new ConsoleSheet(Deck, deck =>
            {
                string T(string spanish, string english) => deck.T(spanish, english);
                var (screen, music, canvas) = (deck.Screen, deck.Screen._music, deck.Canvas);
                long[] songs = queue ? [.. music.Queue.Upcoming] : [.. record?.Songs().Select(song => song.Id) ?? []];
                List<ConsoleSheet.Choice> choices = [];
                if (songs.Length > 0)
                {
                    if (!queue)
                    {
                        choices.Add(new("play", T("Reproducir", "Play"), () =>
                        {
                            deck.PlayRecord(record!);
                            deck.Close();
                        }));
                        choices.Add(new("add", T("Añadir a la cola", "Add to the queue"), () =>
                        {
                            music.Enqueue(songs);
                            deck.Say(T("Añadidas a la cola.", "Added to the queue."));
                        }));
                    }
                    choices.Add(new("list", queue ? T("Guardar en una playlist", "Save to a playlist") : T("Añadir a una playlist", "Add to a playlist"),
                        () => screen.ShowAddToPlaylist(deck.ProfileId, canvas, songs, () => deck.Say(T("Añadidas a la playlist.", "Added to the playlist.")))));
                    if (queue)
                        choices.Add(new("clear", T("Vaciar la cola", "Clear the queue"), () =>
                        {
                            music.Stop();
                            music.Queue.Clear();
                            deck.Close();
                        }));
                }
                if (record?.List is { } list)
                {
                    choices.Add(new("rename", T("Cambiar nombre", "Rename"), () => screen.ShowPlaylistName(deck.ProfileId, canvas, list, _ => deck.Close())));
                    choices.Add(new("delete", T("Eliminar playlist", "Delete playlist"), () => screen.ConfirmMusic(canvas, "ConsolePlaylistDelete", T($"¿Eliminar la playlist «{list.Name}»?", $"Delete the playlist \"{list.Name}\"?"), () =>
                    {
                        deck.Data.Music.DeletePlaylist(deck.ProfileId, list.Id);
                        deck.Close();
                    })));
                }
                choices.Add(new("new", T("Nueva playlist", "New playlist"), () => screen.ShowPlaylistName(deck.ProfileId, canvas, null, _ => deck.Say(T("Playlist creada.", "Playlist created.")))));
                choices.Add(new("open", T("Abrir Música", "Open Music"), () => screen.ShowMusic(deck.Profile!, deck.Return())));
                return (record?.Title ?? (queue ? T("Cola de reproducción", "Play queue") : T("Música", "Music")), songs.Length == 1 ? T("1 canción", "1 song") : T($"{songs.Length} canciones", $"{songs.Length} songs"), choices);
            }) { Origin = origin });
        }

        // ---- The pieces each console places where it wants ----

        protected Texture2D? Cover(WiiRecord? record) => record?.Cover is { } media ? Media(media)
            : record?.List is { TrackCount: > 0 } list ? Deck.Picture($"list:{list.Id}:{list.TrackCount}", () => Screen.MusicEntryArt(new MusicEntry(MusicEntryKind.Playlist, $"playlist:{list.Id}", list.Name, "", Playlist: list))) : null;
        private Texture2D? Media(string media) => Deck.Picture("cover:" + media, () => Screen.LoadAlbumArt(media));

        protected Texture2D? Art => Queue ? (Player.Album?.Cover ?? Player.Album?.Cd) is { } media ? Media(media) : null : Cover(Chosen);

        /// <summary>The cover of the record, whole (instrucción del usuario, 2026-12-25: the cover, not a disc).</summary>
        protected float CoverAt(WiiCanvas canvas, Rect2 place, float radius)
        {
            float warm = canvas.Warm("cover", canvas.Target("cover", place, $"{Name}. {T("Opciones", "Options")}", RecordOptions, WiiCue.Open));
            using var _ = canvas.Group(place.GetCenter().X, place.GetCenter().Y, 1 + 0.03f * warm);
            var own = new Rect2(-place.Size / 2, place.Size);
            canvas.Fill(own, radius, Skin.Contrast ? new Color("222222") : ConsoleDeck.Blank(Name));
            if (Art is { } art)
            {
                var size = art.GetSize();
                if (Math.Abs(size.X / size.Y - own.Size.X / own.Size.Y) < 0.08f)
                    canvas.Picture(art, own, radius);
                else
                {
                    // What a cover of another shape leaves is filled with itself, soft.
                    canvas.Picture(art, own, radius, alpha: 0.3f);
                    canvas.Fit(art, own.Grow(-radius * 0.4f));
                }
            }
            else
                canvas.Text(0, 0, "♪", Math.Min(own.Size.X, own.Size.Y) * 0.5f, Colors.White, WiiAlign.Middle, bold: true);
            if (warm > 0.02f)
                canvas.Edge(own.Grow(6), radius + 6, 6, Skin.Focus with { A = warm });
            return warm;
        }

        protected void Tabs(WiiCanvas canvas, Rect2 first, Vector2 step, float size = 0)
        {
            string[] names = [T("Discos", "Records"), "Playlists", T("Cola", "Queue")];
            for (int index = 0; index < 3; index++)
            {
                int part = index;
                Press(canvas, "tab" + index, first with { Position = first.Position + step * index }, names[index], names[index], () => Show(part), Plate.Second, index == _part, WiiCue.Page, size);
            }
        }

        /// <summary>The records in a row, and the button of a new playlist after them.</summary>
        protected void Records(WiiCanvas canvas, float x, float y, float size, float gap, float radius)
        {
            for (int index = Discs.From; index < Discs.Until; index++)
            {
                var (record, at) = (_records[index], index);
                string key = Discs.Prefix + index;
                var area = new Rect2(x + (index - Discs.First) * (size + gap), y, size, size);
                float warm = canvas.Warm(key, canvas.Target(key, area, record.Title, () =>
                {
                    if (at != Discs.At)
                    {
                        Discs.Take(at);
                        List.Jump(0);
                    }
                    if (Player.Playing && Deck.PlayingKey == record.Key)
                        return;
                    if (!Deck.PlayRecord(record))
                        Deck.Say(T("Todavía no tiene canciones.", "It has no songs yet."));
                }, WiiCue.Big));
                using var _ = canvas.Group(area.GetCenter().X, area.GetCenter().Y, 1 + 0.08f * warm);
                var own = new Rect2(-area.Size / 2, area.Size);
                canvas.Fill(own, radius, ConsoleDeck.Blank(record.Title));
                if (Cover(record) is { } cover)
                    canvas.Picture(cover, own, radius);
                else
                    canvas.Text(0, 0, "♪", size * 0.5f, Colors.White, WiiAlign.Middle);
                canvas.Edge(own, radius, index == Discs.At ? 5 : 2, index == Discs.At ? Skin.Focus : Skin.Over with { A = 0.6f });
                if (warm > 0.02f)
                    canvas.Edge(own.Grow(6), radius + 5, 5, Skin.Focus with { A = warm });
            }
            if (_part == 1)
                Press(canvas, "new", new Rect2(x + Math.Min(Discs.Columns, _records.Count) * (size + gap), y, size, size), "+", T("Nueva playlist", "New playlist"), NewList, size: size * 0.6f);
        }

        /// <summary>The songs of the record, in one or more columns, by rows.</summary>
        protected void SongRows(WiiCanvas canvas, Rect2 area, float size, float gap = 0)
        {
            var songs = Songs;
            List.Sync(canvas);
            if (songs.Count == 0)
            {
                canvas.Words(area.GetCenter().X, area.Position.Y + area.Size.Y * 0.36f, area.Size.X * 0.86f, Queue ? T("La cola está vacía.", "The queue is empty.") : Chosen is not null ? T("Todavía no tiene canciones.", "It has no songs yet.")
                    : Part == 1 ? T("Crea una playlist con el botón +.", "Create a playlist with the + button.") : T("Impórtala desde las opciones del disco, en «Abrir Música».", "Import it from the record options, in «Open Music»."), size, Skin.Ink, 4);
                return;
            }
            float wide = (area.Size.X - gap * (List.Columns - 1)) / List.Columns, tall = area.Size.Y / List.Rows;
            for (int index = List.From; index < List.Until; index++)
            {
                var (song, at) = (songs[index], index);
                int place = index - List.From;
                var row = new Rect2(area.Position.X + place % List.Columns * (wide + gap), area.Position.Y + place / List.Columns * tall, wide, tall - 3);
                bool now = Queue ? index == 0 && Player.Active : Player.Track?.Id == song.Id, liked = _liked.Contains(song.Id);
                string key = List.Prefix + index, time = song.DurationMs > 0 ? MusicTime(song.DurationMs) : "";
                float warm = canvas.Warm(key, canvas.Target(key, row, $"{song.Title}. {song.Artist}", () => PressSong(at)));
                var ink = Skin.Row(canvas, row, warm, now);
                float y = row.GetCenter().Y, left = canvas.Wide("00", size, true) + 28, right = time.Length > 0 ? canvas.Wide("00:00", size) + 24 : 14;
                canvas.Text(row.Position.X + 14, y, (Queue ? index : index + 1).ToString(), size, ink, bold: true);
                canvas.Text(row.Position.X + left, y, (liked ? "★ " : "") + song.Title, size, ink, bold: now, max: wide - left - right);
                canvas.Text(row.End.X - 12, y, time, size, ink, WiiAlign.Right);
            }
            if (List.Lines > List.Rows)
                ScrollMark(canvas, List, new Rect2(area.End.X + 7, area.Position.Y, 6, area.Size.Y - 3));
        }

        protected void SeekBar(WiiCanvas canvas, Rect2 area) => Bar(canvas, "seek", area, Player.LengthMs > 0 ? Player.PositionMs / (float)Player.LengthMs : 0, $"{T("Tiempo", "Time")}: {Now} / {Length}", to =>
        {
            if (Player.Active)
                Player.Seek((long)(to * Player.LengthMs));
        }, Play);

        protected void VolumeBar(WiiCanvas canvas, Rect2 area, Color ink, float size = 22)
        {
            canvas.Text(area.Position.X - 14, area.GetCenter().Y, T("Volumen", "Volume"), size, ink, WiiAlign.Right);
            Bar(canvas, "volume", area, Player.Volume / 100f, $"{T("Volumen", "Volume")}: {Player.Volume}", to => Player.SetVolume((int)MathF.Round(to * 20) * 5), Play);
            canvas.Text(area.End.X + 14, area.GetCenter().Y, Player.Volume.ToString(), size, ink);
        }

        /// <summary>One of the buttons of the player: repeat, previous, stop, play, next or shuffle.</summary>
        protected void Key(WiiCanvas canvas, string key, Rect2 area, Plate role = Plate.Usual, string? text = null)
        {
            var repeat = Player.Queue.Repeat;
            (string icon, string label, Action press, bool on) = key switch
            {
                "repeat" => (repeat == MusicRepeat.One ? "repeat-one" : "repeat", repeat switch { MusicRepeat.Off => T("Repetir: no", "Repeat: off"), MusicRepeat.All => T("Repetir: todo", "Repeat: all"), _ => T("Repetir: una", "Repeat: one") },
                    () => Player.SetRepeat((MusicRepeat)(((int)repeat + 1) % 3)), repeat != MusicRepeat.Off),
                "previous" => ("previous", T("Canción anterior", "Previous song"), () => Skip(Player.Previous), false),
                "stop" => ("stop", T("Parar", "Stop"), Player.Stop, false),
                "next" => ("next", T("Canción siguiente", "Next song"), () => Skip(Player.Next), false),
                "shuffle" => ("shuffle", Player.Queue.Shuffle ? T("Aleatorio: sí", "Shuffle: on") : T("Aleatorio: no", "Shuffle: off"), () => Player.SetShuffle(!Player.Queue.Shuffle), Player.Queue.Shuffle),
                _ => (Player.Playing ? "pause" : "play", Player.Playing ? T("Pausa", "Pause") : T("Reproducir", "Play"), (Action)Play, false)
            };
            Press(canvas, key, area, text ?? "=" + icon, label, press, role, on);
        }

        private float[] _levels = [];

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

    // ---- The trailers -----------------------------------------------------------------------------------------------

    private abstract class ConsoleFilms : ConsolePage
    {
        private const double Rest = 3;
        private static readonly string[] Buttons = ["previous", "less", "play", "stop", "more", "next", "subtitles", "full"];
        private readonly List<(GameVideo Video, GameEntry Game)> _videos;
        private int _at;
        private bool _full, _playing, _ended, _start;
        private double _idle;
        private float _chrome = 1;
        protected ConsoleList List { get; }

        protected ConsoleFilms(ConsoleDeck deck, long selected, bool play, int columns, int rows) : base(deck)
        {
            var games = deck.Games.ToDictionary(game => game.Id);
            _videos = deck.Profile is null ? [] : [.. deck.Data.Videos.All().Where(video => games.ContainsKey(video.GameId)).Select(video => (video, games[video.GameId])).OrderBy(item => item.Item2.Title, StringComparer.CurrentCultureIgnoreCase)];
            (_at, _start) = (Math.Max(0, _videos.FindIndex(item => item.Video.Id == selected)), play);
            List = new ConsoleList("film", columns, rows, across: rows == 1) { Count = _videos.Count };
            List.Jump(_at);
            Lists.Add(List);
        }

        protected LauncherVideo Video => Screen._video;
        /// <summary>The controls over a video on the whole screen go away while nobody moves.</summary>
        private bool Shown => !_full || _idle < Rest || _ended || !Video.Playing;
        internal bool Whole => _full;
        protected bool Going => _playing && !_ended;
        protected string Title => _videos.ElementAtOrDefault(_at).Video?.Title ?? "";
        protected GameEntry? Owner => _videos.ElementAtOrDefault(_at).Game;
        protected string Now => MusicTime(_playing ? Video.PositionMs : 0);
        protected string Length => _playing && Video.LengthMs > 0 ? MusicTime(Video.LengthMs) : "--:--";
        public override GameEntry? Game => _full ? null : Owner;
        public override bool HidesHints => _full;
        public override bool Black => _full;
        public override string HintKey => $"{_full}{Shown}{_at}";
        public override string Spoken => _videos.Count > 0 ? $"{Title}. {Canvas.SelectedLabel}" : Canvas.SelectedLabel;
        protected override string Start => _videos.Count == 0 ? "back" : _start ? "play" : List.Key;
        protected override bool Returns(ConsoleList list) => true;

        /// <summary>Another screen returns to the list, not to a video that would start by itself.</summary>
        protected override Func<ConsoleDeck, ConsolePage> Remake()
        {
            long video = _videos.ElementAtOrDefault(_at).Video?.Id ?? 0;
            return deck => deck.Skin.Films(video);
        }

        public override void Backdrop(WiiCanvas canvas)
        {
            if (!_full)
                base.Backdrop(canvas);
        }

        public override void Entered()
        {
            Video.Finished += Ended;
            base.Entered();
            if (_start && _videos.Count > 0)
                Play(_at);
            _start = false;
        }

        public override void Left()
        {
            Video.Finished -= Ended;
            Stop();
            _full = false;
        }

        private void Stop()
        {
            if (_playing)
                Video.Stop();
            (_playing, _ended) = (false, false);
        }

        private void Ended()
        {
            _ended = true;
            Screen._music.ResumeAfterVideo();
            Deck.Redraw();
        }

        private void Play(int index)
        {
            _at = Wrap(index, _videos.Count);
            List.Take(_at);
            (_ended, _playing, _idle) = (false, true, 0);
            var preferences = Deck.Data.GetVideoPreferences(Deck.ProfileId);
            Video.Volume = preferences.Volume;
            Video.Play(_videos[_at].Video, preferences.Height);
        }

        private void Toggle()
        {
            if (!Going)
                Play(_at);
            else
                Video.Toggle();
        }

        protected void Expand()
        {
            if (!_playing)
                Play(_at);
            (_full, _idle) = (!_full, 0);
            if (_full && !Buttons.Contains(Canvas.Selected))
                Canvas.Choose("play");
        }

        private void Next(int step)
        {
            if (_playing)
                Play(_at + step);
            else
                List.Take(_at = Wrap(_at + step, _videos.Count));
        }

        public override void Tick(double delta)
        {
            base.Tick(delta);
            _idle += delta;
            // A window over the menu holds the video.
            if (_playing && Video.Playing && Screen._windowLayer.Count > 0)
                Video.Pause();
            _chrome = Mathf.MoveToward(_chrome, Shown ? 1 : 0, Deck.Still ? 1 : (float)delta * 4);
            if (_playing)
                Deck.Redraw();
        }

        public override bool Woken()
        {
            bool asleep = !Shown;
            _idle = 0;
            return asleep;
        }

        public override bool Back()
        {
            if (!_full)
                return false;
            _full = false;
            Canvas.Choose("full");
            return true;
        }

        public override bool Turn(int step)
        {
            if (_videos.Count == 0)
                return false;
            Next(step);
            if (List.Of(Canvas.Selected) is not null)
                Canvas.Choose(List.Key);
            return true;
        }

        public override void Scroll(int step)
        {
            if (!_full)
                base.Scroll(step);
        }

        public override bool Move(int x, int y)
        {
            if (Canvas.Lit && Canvas.Selected == "seek" && x != 0 && _playing)
            {
                Video.SeekBy(x * 10_000);
                return true;
            }
            return base.Move(x, y);
        }

        private void NextSubtitle()
        {
            int[] choices = [-1, .. Video.Subtitles.Select(item => item.Id).Where(id => id >= 0)];
            if (!_playing || choices.Length == 1)
            {
                Deck.Say(T("Este vídeo no tiene subtítulos.", "This video has no subtitles."));
                return;
            }
            Video.Subtitle = choices[(Array.IndexOf(choices, Video.Subtitle) + 1) % choices.Length];
            Deck.Say(Video.Subtitle < 0 ? T("Sin subtítulos", "Subtitles off") : Video.Subtitles.First(item => item.Id == Video.Subtitle).Name);
        }

        private Texture2D? Still(int index)
        {
            var (video, game) = _videos[index];
            return Deck.Picture("video:" + video.Id, () => VideoThumbnail(video.Thumbnail, 640)) ?? Deck.Art(game, 768, ResourceKind.Background, ResourceKind.FrontCover);
        }

        private string? State => !_playing ? null : Video.Error is not null ? T("No se pudo reproducir el vídeo.", "The video could not be played.") : _ended ? T("Fin del vídeo", "End of the video") : Video.Loading ? T("Cargando…", "Loading…") : null;

        protected abstract void DrawWindow(WiiCanvas canvas);

        public override void Draw(WiiCanvas canvas)
        {
            if (_videos.Count == 0)
            {
                Skin.Head(canvas, T("Tráileres", "Trailers"));
                canvas.Words(720, 360, 900, T("Todavía no hay vídeos. Se añaden desde las opciones de cada juego.", "There are no videos yet. They are added from the options of each game."), 36, Skin.Over, 3, bold: true);
                BackPlate(canvas, new Rect2(80, 712, 190, 58));
                return;
            }
            if (!_full)
            {
                DrawWindow(canvas);
                return;
            }
            canvas.Fill(canvas.Full, 0, Colors.Black);
            if (Going && Video.Texture is { } whole)
                canvas.Fit(whole, canvas.Full);
            if (State is { } said)
                canvas.Text(720, 380, said, 38, Colors.White, WiiAlign.Middle, bold: true);
            canvas.Target("video", canvas.Full, T("Salir de pantalla completa", "Leave full screen"), Expand, mouse: true);
            if (_chrome < 0.01f)
                return;
            using var _ = canvas.Group(0, (1 - _chrome) * 170, alpha: _chrome);
            var foot = canvas.Full with { Position = new(canvas.Full.Position.X, 600), Size = new(canvas.Full.Size.X, canvas.Full.End.Y - 600) };
            canvas.Shape([foot.Position, new(foot.End.X, foot.Position.Y), foot.End, new(foot.Position.X, foot.End.Y)], ["00000000", "000000c0@.4", "000000e6"]);
            canvas.Text(80, 640, Title, 28, Colors.White, bold: true, max: 1000);
            Times(canvas, 80, 1360, 686, 24, Colors.White);
            BackPlate(canvas, new Rect2(80, 720, 190, 58));
            for (int index = 0; index < Buttons.Length; index++)
                Key(canvas, Buttons[index], new Rect2(330 + index * 124, 720, 108, 58));
        }

        /// <summary>The bar of the video between its two times.</summary>
        protected void Times(WiiCanvas canvas, float left, float right, float y, float size, Color ink)
        {
            float room = canvas.Wide("00:00", size, true) + 18;
            canvas.Text(left, y, Now, size, ink, bold: true);
            canvas.Text(right, y, Length, size, ink, WiiAlign.Right, bold: true);
            SeekBar(canvas, new Rect2(left + room, y - 8, right - left - room * 2, 16));
        }

        protected void SeekBar(WiiCanvas canvas, Rect2 area) => Bar(canvas, "seek", area, _ended ? 1 : _playing && Video.LengthMs > 0 ? Math.Clamp(Video.PositionMs / (float)Video.LengthMs, 0, 1) : 0, $"{T("Posición", "Position")}: {Now} / {Length}", to =>
        {
            if (_playing && Video.LengthMs > 0)
                Video.SeekBy((long)(to * Video.LengthMs) - Video.PositionMs);
        }, Toggle);

        /// <summary>One of the buttons of the video.</summary>
        protected void Key(WiiCanvas canvas, string key, Rect2 area, Plate role = Plate.Usual, string? text = null)
        {
            bool on = Going && Video.Playing;
            (string face, string label, Action press) = key switch
            {
                "previous" => ("=previous", T("Vídeo anterior", "Previous video"), () => Next(-1)),
                "less" => ("=less", T("Atrás 10 segundos", "Back 10 seconds"), () => Video.SeekBy(-10_000)),
                "more" => ("=more", T("Adelante 10 segundos", "Forward 10 seconds"), () => Video.SeekBy(10_000)),
                "next" => ("=next", T("Vídeo siguiente", "Next video"), () => Next(1)),
                "stop" => ("=stop", T("Parar", "Stop"), () =>
                {
                    Stop();
                    _full = false;
                }),
                "subtitles" => ("CC", T("Subtítulos", "Subtitles"), NextSubtitle),
                "full" => ("=fullscreen", _full ? T("Salir de pantalla completa", "Leave full screen") : T("Pantalla completa", "Full screen"), Expand),
                _ => (on ? "=pause" : "=play", on ? T("Pausa", "Pause") : T("Reproducir", "Play"), (Action)Toggle)
            };
            Press(canvas, key, area, text ?? face, label, press, role);
        }

        /// <summary>The video in its place, or its picture.</summary>
        protected void Picture(WiiCanvas canvas, Rect2 place, float radius = 0, float edge = 5)
        {
            float warm = canvas.Warm("video", canvas.Target("video", place, _playing ? T("Pantalla completa", "Full screen") : T("Reproducir", "Play"), () =>
            {
                if (Going)
                    Expand();
                else
                    Play(_at);
            }));
            canvas.Fill(place, radius, Colors.Black);
            if (Going && Video.Texture is { } picture)
                canvas.Fit(picture, place);
            else
            {
                if (Still(_at) is { } still)
                    canvas.Picture(still, place, radius, alpha: _playing ? 0.45f : 1);
                if (State is { } said)
                    canvas.Text(place.GetCenter().X, place.GetCenter().Y, said, 36, Colors.White, WiiAlign.Middle, bold: true, halo: 5, rim: new Color(0, 0, 0, 0.7f));
                else
                {
                    canvas.Dot(place.GetCenter().X, place.GetCenter().Y, 52, new Color(0, 0, 0, 0.55f));
                    using var _ = canvas.Group(place.GetCenter().X, place.GetCenter().Y);
                    Glyph(canvas, "play", 50, Colors.White);
                }
            }
            if (warm > 0.02f)
                canvas.Edge(place.Grow(edge), radius + 4, 6, Skin.Focus with { A = warm });
        }

        /// <summary>The other videos, in a row or in lines.</summary>
        protected void Films(WiiCanvas canvas, float x, float y, Vector2 size, Vector2 step, float radius, bool names = true)
        {
            List.Sync(canvas);
            for (int index = List.From; index < List.Until; index++)
            {
                var ((video, game), at) = (_videos[index], index);
                int place = index - List.From;
                var area = new Rect2(new Vector2(x, y) + step * new Vector2(place % List.Columns, place / List.Columns), size);
                string key = List.Prefix + index;
                float warm = canvas.Warm(key, canvas.Target(key, area, $"{video.Title}, {game.Title}", () => Play(at), WiiCue.Big));
                using var _ = canvas.Group(area.GetCenter().X, area.GetCenter().Y, 1 + 0.05f * warm);
                var own = new Rect2(-area.Size / 2, area.Size);
                canvas.Fill(own, radius, ConsoleDeck.Blank(game.Title));
                if (Still(index) is { } still)
                    canvas.Picture(still, own, radius);
                if (names)
                {
                    canvas.Fill(new Rect2(own.Position.X, own.End.Y - 30, own.Size.X, 30), Math.Min(radius, 10), new Color(0.02f, 0.03f, 0.1f, 0.78f));
                    canvas.Text(0, own.End.Y - 15, game.Title, 20, Colors.White, WiiAlign.Middle, bold: true, max: own.Size.X - 12);
                }
                canvas.Edge(own, radius, index == _at ? 5 : 3, index == _at ? Skin.Focus : Skin.Over with { A = 0.55f });
                if (warm > 0.02f)
                    canvas.Edge(own.Grow(5), radius + 4, 5, Skin.Focus with { A = warm });
            }
        }
    }
}
