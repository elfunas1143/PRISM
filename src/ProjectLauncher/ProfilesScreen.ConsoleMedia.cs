using Godot;
using ProjectLauncher.Core;

/// <summary>The players of the interfaces after a console: what they do; each console draws its own.</summary>
public partial class ProfilesScreen
{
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
            // Behind everything it is only for the mouse: the buttons over it do the same.
            bool under = place == canvas.Full;
            float warm = canvas.Warm("video", canvas.Target("video", place, _playing ? T("Pantalla completa", "Full screen") : T("Reproducir", "Play"), () =>
            {
                if (Going)
                    Expand();
                else
                    Play(_at);
            }, mouse: under));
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
