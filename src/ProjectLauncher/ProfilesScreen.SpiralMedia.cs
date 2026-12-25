using Godot;
using ProjectLauncher.Core;

/// <summary>The players of «Espiral»: the music with the cover of its record, and the trailers.</summary>
public partial class ProfilesScreen
{
    // ---- The trailers -----------------------------------------------------------------------------------------------

    private sealed class SpiralFilms : SpiralPage
    {
        private const double Rest = 3;
        private const int Rows = 3;
        private static readonly string[] Buttons = ["previous", "less", "play", "stop", "more", "next", "subtitles", "full"];
        private readonly List<(GameVideo Video, GameEntry Game)> _videos;
        private int _at, _first;
        private bool _full, _playing, _ended, _start, _opened;
        private double _idle;
        private float _chrome = 1;

        public SpiralFilms(SpiralDeck deck, long selected = 0, bool play = false) : base(deck)
        {
            var games = deck.Games.ToDictionary(game => game.Id);
            _videos = deck.Profile is null ? [] : [.. deck.Data.Videos.All().Where(video => games.ContainsKey(video.GameId)).Select(video => (video, games[video.GameId])).OrderBy(item => item.Item2.Title, StringComparer.CurrentCultureIgnoreCase)];
            (_at, _start) = (Math.Max(0, _videos.FindIndex(item => item.Video.Id == selected)), play);
        }

        private LauncherVideo Video => Screen._video;
        /// <summary>The controls over a video on the whole screen go away while nobody moves.</summary>
        private bool Shown => !_full || _idle < Rest || _ended || !Video.Playing;
        internal bool Whole => _full;
        public override GameEntry? Game => _full ? null : _videos.ElementAtOrDefault(_at).Game;
        public override string? ExtraName => Game is null ? null : T("Opciones", "Options");
        public override bool HidesHints => _full;
        public override bool Black => _full;
        public override bool ShowsCard => !_full;
        // The card does not open over the trailers (instrucción del usuario, 2026-12-25).
        public override bool CardOpens => false;
        public override string HintKey => $"{_full}{Shown}{_at}";
        public override string Spoken => _videos.Count > 0 ? $"{_videos[_at].Video.Title}. {Canvas.SelectedLabel}" : Canvas.SelectedLabel;

        /// <summary>Another screen returns to the list, not to a video that would start by itself.</summary>
        public override Func<SpiralDeck, SpiralPage> Again()
        {
            var (video, origin) = (_videos.ElementAtOrDefault(_at).Video?.Id ?? 0, Origin);
            return deck => new SpiralFilms(deck, video) { Origin = origin };
        }

        public override void Entered()
        {
            Video.Finished += Ended;
            if (!_opened || Canvas.Selected.Length == 0)
                Canvas.Choose(_videos.Count == 0 ? "back" : _start ? "play" : "film" + _at);
            _opened = true;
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
            (_ended, _playing, _idle) = (false, true, 0);
            var preferences = Deck.Data.GetVideoPreferences(Deck.ProfileId);
            Video.Volume = preferences.Volume;
            Video.Play(_videos[_at].Video, preferences.Height);
        }

        private void Toggle()
        {
            if (!_playing || _ended)
                Play(_at);
            else
                Video.Toggle();
        }

        private void Expand()
        {
            if (!_playing)
                Play(_at);
            (_full, _idle) = (!_full, 0);
            if (_full && !Buttons.Contains(Canvas.Selected))
                Canvas.Choose("play");
        }

        private void Next(int step)
        {
            bool goes = _playing;
            if (goes)
                Play(_at + step);
            else
                _at = Wrap(_at + step, _videos.Count);
        }

        public override void Tick(double delta)
        {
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
            if (Canvas.Selected.StartsWith("film"))
                Canvas.Choose("film" + _at);
            return true;
        }

        public override void Scroll(int step)
        {
            if (_full || _videos.Count == 0)
                return;
            _first = Math.Clamp(_first + step, 0, Math.Max(0, _videos.Count - Rows));
            if (Canvas.Selected.StartsWith("film") && int.TryParse(Canvas.Selected[4..], out int at))
                Canvas.Choose("film" + Math.Clamp(at, _first, Math.Min(_videos.Count, _first + Rows) - 1));
        }

        public override bool Move(int x, int y)
        {
            string key = Canvas.Selected;
            if (!Canvas.Lit || _videos.Count == 0)
                return Canvas.Go(x, y);
            if (key == "seek" && x != 0)
            {
                Video.SeekBy(x * 10_000);
                return _playing;
            }
            int button = Array.IndexOf(Buttons, key);
            if (button >= 0 || key == "back" && _full)
            {
                if (y != 0)
                    return y < 0 && Go("seek");
                return button + x < 0 ? Go("back") : button + x < Buttons.Length && Go(Buttons[button + x]);
            }
            if (key == "seek")
                return y > 0 ? Go("play") : !_full && Go("video");
            if (key == "video")
                return x > 0 ? Go("film" + Math.Clamp(_at, _first, _first + Rows - 1)) || Go("film" + _first) : y > 0 && Go("seek");
            if (key == "back")
                return x > 0 ? Go(Buttons[0]) : y < 0 && Go("seek");
            if (!key.StartsWith("film") || !int.TryParse(key[4..], out int film))
                return Canvas.Go(x, y);
            if (x != 0)
                return x < 0 && Go("video");
            if (film + y < 0 || film + y >= _videos.Count)
                return y > 0 && Go("full");
            film += y;
            _first = Math.Clamp(_first, Math.Max(0, film - Rows + 1), film);
            Canvas.Choose("film" + film);
            return true;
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
            return Deck.Picture("video:" + video.Id, () => VideoThumbnail(video.Thumbnail, 640)) ?? Deck.Art(game, 768, ResourceKind.Background, ResourceKind.Card, ResourceKind.FrontCover);
        }

        private string? State => !_playing ? null : Video.Error is not null ? T("No se pudo reproducir el vídeo.", "The video could not be played.") : _ended ? T("Fin del vídeo", "End of the video") : Video.Loading ? T("Cargando…", "Loading…") : null;

        public override void Draw(WiiCanvas canvas)
        {
            if (_videos.Count == 0)
            {
                Deck.Strip(canvas, T("Tráileres", "Trailers"));
                canvas.Words(720, 360, 900, T("Todavía no hay vídeos. Se añaden desde las opciones de cada juego.", "There are no videos yet. They are added from the options of each game."), 36, Ink.OnSky, 3, bold: true);
                Deck.BackPill(canvas);
                return;
            }
            if (_full)
            {
                canvas.Fill(canvas.Full, 0, Colors.Black);
                if (_playing && !_ended && Video.Texture is { } whole)
                    canvas.Fit(whole, canvas.Full);
                if (State is { } said)
                    canvas.Text(720, 380, said, 38, Colors.White, WiiAlign.Middle, bold: true);
                canvas.Target("video", canvas.Full, T("Salir de pantalla completa", "Leave full screen"), Expand, mouse: true);
                if (_chrome < 0.01f)
                    return;
                using var _ = canvas.Group(0, (1 - _chrome) * 170, alpha: _chrome);
                var foot = canvas.Full with { Position = new(canvas.Full.Position.X, 610), Size = new(canvas.Full.Size.X, canvas.Full.End.Y - 610) };
                canvas.Shape([foot.Position, new(foot.End.X, foot.Position.Y), foot.End, new(foot.Position.X, foot.End.Y)], ["00000000", "000000c0@.4", "000000e0"]);
                canvas.Text(80, 648, _videos[_at].Video.Title, 28, Colors.White, bold: true, max: 900);
                Controls(canvas, 690, 726, Colors.White, 80, 1360);
                return;
            }

            Deck.Strip(canvas, T("Tráileres", "Trailers"), 180);
            canvas.Text(620, 71, $"{_videos[_at].Game.Title} · {_videos[_at].Video.Title}", 26, Ink.Ink, WiiAlign.Middle, max: 580);
            var place = new Rect2(124, 126, 880, 495);
            float warm = canvas.Warm("video", canvas.Target("video", place, _playing ? T("Pantalla completa", "Full screen") : T("Reproducir", "Play"), () =>
            {
                if (_playing && !_ended)
                    Expand();
                else
                    Play(_at);
            }));
            canvas.Shadow(place.Grow(8), 18, 24, 0.32f, 12);
            canvas.Fill(place.Grow(8), 18, Colors.White);
            if (warm > 0.02f)
                canvas.Edge(place.Grow(14), 24, 6, Ink.Focus with { A = warm });
            canvas.Fill(place, 10, Colors.Black);
            if (_playing && !_ended && Video.Texture is { } picture)
                canvas.Fit(picture, place);
            else
            {
                if (Still(_at) is { } still)
                    canvas.Picture(still, place, 10, alpha: _playing ? 0.45f : 1);
                if (State is { } said)
                    canvas.Text(place.GetCenter().X, place.GetCenter().Y, said, 36, Colors.White, WiiAlign.Middle, bold: true, halo: 5, rim: new Color(0, 0, 0, 0.7f));
                else
                {
                    canvas.Dot(place.GetCenter().X, place.GetCenter().Y, 56, new Color(0, 0, 0, 0.55f));
                    canvas.Fit(UniversalIcons.Get("play", (int)(64 * canvas.Pixels)), new Rect2(place.GetCenter() - new Vector2(28, 32), new Vector2(64, 64)), Colors.White);
                }
            }

            if (!canvas.Selected.StartsWith("film"))
                _first = Math.Clamp(_first, Math.Max(0, _at - Rows + 1), Math.Min(_at, Math.Max(0, _videos.Count - Rows)));
            for (int row = 0; row < Rows && _first + row < _videos.Count; row++)
            {
                int index = _first + row;
                var (video, game) = _videos[index];
                string key = "film" + index;
                var area = new Rect2(1072, 164 + row * 160, 248, 140);
                float lit = canvas.Warm(key, canvas.Target(key, area, $"{video.Title}, {game.Title}", () => Play(index), WiiCue.Big));
                using var _ = canvas.Group(area.GetCenter().X, area.GetCenter().Y, 1 + 0.05f * lit);
                var own = new Rect2(-area.Size / 2, area.Size);
                canvas.Shadow(own, 14, 8, 0.24f, 5);
                canvas.Fill(own, 14, index == _at ? new Color("ff5f9e") : Colors.White);
                canvas.Fill(own.Grow(-5), 10, new Color("26304f"));
                if (Still(index) is { } still)
                    canvas.Picture(still, own.Grow(-5), 10);
                var label = new Rect2(-119, 31, 238, 34);
                canvas.Fill(label, 10, new Color(0.05f, 0.07f, 0.16f, 0.78f));
                canvas.Text(0, label.GetCenter().Y, game.Title, 21, Colors.White, WiiAlign.Middle, bold: true, max: 220);
                if (lit > 0.02f)
                    canvas.Edge(own.Grow(4), 18, 6, Ink.Focus with { A = lit });
            }
            if (_videos.Count > Rows)
            {
                float all = 460, size = Math.Max(36, all * Rows / _videos.Count);
                canvas.Fill(new Rect2(1344, 164, 8, all), 4, new Color(1, 1, 1, 0.5f));
                canvas.Fill(new Rect2(1344, 164 + (all - size) * _first / (_videos.Count - Rows), 8, size), 4, Ink.Focus);
            }
            Controls(canvas, 661, 702, Ink.OnSky, 124, 1004);
        }

        private void Controls(WiiCanvas canvas, float line, float y, Color ink, float left, float right)
        {
            string at = MusicTime(_playing ? Video.PositionMs : 0), length = _playing && Video.LengthMs > 0 ? MusicTime(Video.LengthMs) : "--:--";
            canvas.Text(left, line, at, 24, ink, bold: true);
            canvas.Text(right, line, length, 24, ink, WiiAlign.Right, bold: true);
            var bar = new Rect2(left + 86, line - 6, right - left - 172, 12);
            float part = _ended ? 1 : _playing && Video.LengthMs > 0 ? Math.Clamp(Video.PositionMs / (float)Video.LengthMs, 0, 1) : 0;
            float warm = canvas.Warm("seek", canvas.Target("seek", bar.Grow(10), $"{T("Posición", "Position")}: {at} / {length}", () =>
            {
                if (Screen._lastInput != InputKind.Mouse)
                    Toggle();
                else if (_playing && Video.LengthMs > 0)
                    Video.SeekBy((long)(Math.Clamp((canvas.MouseAt.X - bar.Position.X) / bar.Size.X, 0, 1) * Video.LengthMs) - Video.PositionMs);
            }));
            canvas.Fill(bar, 6, Ink.Contrast ? Colors.DimGray : new Color(1, 1, 1, 0.85f));
            if (part > 0)
                canvas.Fill(bar with { Size = new(Math.Max(12, bar.Size.X * part), 12) }, 6, new Color("e0508c"));
            if (warm > 0.02f)
                canvas.Edge(bar.Grow(5), 11, 4, Ink.Focus with { A = warm });
            Deck.BackPill(canvas, y);
            float x = 344;
            Button("previous", "previous", T("Vídeo anterior", "Previous video"), () => Next(-1));
            Button("less", "=−10 s", T("Atrás 10 segundos", "Back 10 seconds"), () => Video.SeekBy(-10_000));
            Button("play", _playing && !_ended && Video.Playing ? "pause" : "play", _playing && !_ended && Video.Playing ? T("Pausa", "Pause") : T("Reproducir", "Play"), Toggle);
            Button("stop", "stop", T("Parar", "Stop"), () =>
            {
                Stop();
                _full = false;
            });
            Button("more", "=+10 s", T("Adelante 10 segundos", "Forward 10 seconds"), () => Video.SeekBy(10_000));
            Button("next", "next", T("Vídeo siguiente", "Next video"), () => Next(1));
            Button("subtitles", "=CC", T("Subtítulos", "Subtitles"), NextSubtitle);
            Button("full", "fullscreen", _full ? T("Salir de pantalla completa", "Leave full screen") : T("Pantalla completa", "Full screen"), Expand, _full);

            void Button(string key, string icon, string label, Action press, bool on = false)
            {
                Deck.Button(canvas, key, new Rect2(x, y, 108, 60), icon, label, press, SpiralInk.Pink, on);
                x += 124;
            }
        }
    }

    // ---- The card -------------------------------------------------------------------------------------------------------

    private static (string Name, string About) SpiralCardText(SpiralDeck deck, SpiralCardMode mode) => mode switch
    {
        SpiralCardMode.Clock => (deck.T("Reloj", "Clock"), deck.T("La hora y la fecha. A enseña los segundos.", "The time and the date. A shows the seconds.")),
        SpiralCardMode.Game => (deck.T("Partida", "Game"), deck.T("Las horas de un juego, comparadas con las del que más has jugado.", "The hours of a game, next to those of the one you have played the most.")),
        SpiralCardMode.Pet => (deck.T("Mascota", "Pet"), deck.T("Un bichito que se pasea. A le hace saludar.", "A little creature that strolls about. A makes it say hello.")),
        SpiralCardMode.Minigame => (deck.T("Minijuego", "Minigame"), deck.T("Salta los obstáculos con A. En la esquina juega solo.", "Jump the obstacles with A. In the corner it plays by itself.")),
        _ => (deck.T("Música", "Music"), deck.T("La canción que suena y sus barras. A la pone o la pausa.", "The song playing and its bars. A plays or pauses it."))
    };

    /// <summary>Archivo and the card seen large: the card, with its buttons working.</summary>
    private abstract class SpiralCardPage(SpiralDeck deck) : SpiralPage(deck)
    {
        public override string HintKey => Deck.Card.Mode.ToString();
        public override bool Quiet(WiiCue cue) => cue != WiiCue.Hover && Canvas.Selected is "a" or "same";
        protected abstract void PressB();
        protected abstract void PressMode();

        /// <param name="mouse">Its buttons are only for the mouse: with the controller, others do the same.</param>
        protected void DrawBig(WiiCanvas canvas, float x, float y, float size, bool mouse)
        {
            using var _ = canvas.Group(x, y, size);
            Deck.Card.Draw(canvas, Deck.Facts(), Deck.Look.Card, canvas.Pixels * size, T("MODO", "MODE"));
            Place("a", SpiralCard.ButtonA, 43, T("Botón A", "A button"), Deck.Card.Press, WiiCue.Select);
            Place("b", SpiralCard.ButtonB, 36, T("Botón B", "B button"), PressB, WiiCue.Back);
            Place("mode", SpiralCard.ButtonMode, 20, T("Botón MODO", "MODE button"), PressMode, WiiCue.Page);
            Place("before", SpiralCard.Before, 12, T("Juego anterior", "Previous game"), () => TurnGame(-1), WiiCue.Hover);
            Place("after", SpiralCard.After, 12, T("Juego siguiente", "Next game"), () => TurnGame(1), WiiCue.Hover);

            void Place(string key, Rect2 area, float round, string label, Action press, WiiCue cue)
            {
                bool side = key is "before" or "after";
                float warm = canvas.Warm(key, canvas.Target(key, area, label, press, cue, mouse: mouse || side));
                if (warm > 0.02f)
                    canvas.Edge(area.Grow(4), round + 4, 6, Ink.Focus with { A = warm });
            }
        }

        protected void TurnGame(int step)
        {
            if (Deck.Card.Mode == SpiralCardMode.Game)
                Deck.TurnCardGame(step);
        }
    }

    /// <summary>«Archivo»: chooses what the card does, here and in the corner of every window.</summary>
    private sealed class SpiralFile : SpiralCardPage
    {
        private bool _opened;

        public SpiralFile(SpiralDeck deck, long game = 0) : base(deck)
        {
            if (game > 0)
                deck.Keep(look => look with { Mode = SpiralCardMode.Game, Game = game });
        }

        // It is already large here.
        public override bool CardOpens => false;
        public override GameEntry? Game => Deck.Card.Mode == SpiralCardMode.Game ? Deck.CardGame : null;
        public override Func<SpiralDeck, SpiralPage> Again()
        {
            string? origin = Origin;
            return deck => new SpiralFile(deck) { Origin = origin };
        }

        public override void Entered()
        {
            if (!_opened || Canvas.Selected.Length == 0)
                Canvas.Choose("mode" + (int)Deck.Card.Mode);
            _opened = true;
        }

        public override bool Quiet(WiiCue cue) => base.Quiet(cue) || cue != WiiCue.Hover && Canvas.Selected == "mode" + (int)Deck.Card.Mode;

        private void Choose(SpiralCardMode mode)
        {
            if (Deck.Card.Mode == mode)
                Deck.Card.Press();
            else
                Deck.Keep(look => look with { Mode = mode });
        }

        private void Next(int step)
        {
            Deck.Keep(look => look with { Mode = (SpiralCardMode)Wrap((int)look.Mode + step, 5) });
            if (Canvas.Selected.StartsWith("mode") && Canvas.Selected.Length == 5)
                Canvas.Choose("mode" + (int)Deck.Card.Mode);
        }

        protected override void PressB() => Next(1);
        protected override void PressMode() => Next(1);
        public override bool Turn(int step)
        {
            Next(step);
            return true;
        }

        public override bool Move(int x, int y)
        {
            if (Canvas.Lit && x != 0 && (Canvas.Selected == "game" || Canvas.Selected == "mode1") && Deck.Card.Mode == SpiralCardMode.Game)
            {
                TurnGame(x);
                return true;
            }
            return Canvas.Go(x, y);
        }

        public override void Draw(WiiCanvas canvas)
        {
            Deck.Strip(canvas, T("Archivo", "File"));
            DrawBig(canvas, 170, 118, 0.93f, mouse: true);
            canvas.Text(690, 140, T("Qué hace la tarjeta en todas las ventanas", "What the card does in every window"), 28, Ink.OnSky, bold: true, max: 620);
            Deck.Glass(canvas, new Rect2(680, 170, 680, 330));
            for (int index = 0; index < 5; index++)
            {
                var mode = (SpiralCardMode)index;
                var area = new Rect2(692, 182 + index * 62, 656, 58);
                bool on = Deck.Card.Mode == mode;
                string key = "mode" + index;
                var text = SpiralCardText(Deck, mode);
                float warm = canvas.Warm(key, canvas.Target(key, area, $"{text.Name}{(on ? T(", elegido", ", chosen") : "")}. {text.About}", () => Choose(mode)));
                if (on)
                    canvas.Fill(area, 29, Ink.Contrast ? ["404000", "404000"] : SpiralInk.Green);
                if (warm > 0.02f)
                    canvas.Edge(area.Grow(-1), 28, 5, Ink.Focus with { A = warm });
                canvas.Text(area.Position.X + 32, area.GetCenter().Y, text.Name, 30, on && !Ink.Contrast ? new Color("12300a") : Ink.Ink, bold: true);
                if (on)
                    canvas.Text(area.End.X - 30, area.GetCenter().Y, "✓", 30, Ink.Contrast ? Colors.White : new Color("12300a"), WiiAlign.Right, bold: true);
            }
            canvas.Words(1020, 536, 660, SpiralCardText(Deck, Deck.Card.Mode).About, 27, Ink.OnSky, 2, bold: true);
            if (Deck.Card.Mode == SpiralCardMode.Game && Deck.CardGame is { } game)
                Deck.Pill(canvas, "game", new Rect2(680, 600, 680, 62), $"‹  {game.Title}  ›", SpiralInk.White, 29, () => TurnGame(1), WiiCue.Hover, T("Juego: ", "Game: ") + game.Title);
            else if (Deck.Card.Mode == SpiralCardMode.Minigame)
                canvas.Text(1020, 630, T($"Tu récord: {Deck.Card.Record}", $"Your record: {Deck.Card.Record}"), 30, Ink.OnSky, WiiAlign.Middle, bold: true);
            Deck.BackPill(canvas);
        }
    }

    /// <summary>The card of the corner, large over the window it was called from.</summary>
    private sealed class SpiralBig(SpiralDeck deck) : SpiralCardPage(deck)
    {
        public override bool ShowsCard => false;
        public override bool Black => true;
        public override string Spoken => $"{SpiralCardText(Deck, Deck.Card.Mode).Name}. {Canvas.SelectedLabel}";
        public override Func<SpiralDeck, SpiralPage> Again() => deck => new SpiralMain(deck);
        public override void Entered() => Canvas.Choose("a");
        protected override void PressB() => Deck.Close();
        protected override void PressMode()
        {
            Deck.Close();
            Deck.Open(new SpiralFile(Deck) { Origin = "card" });
        }

        public override bool Move(int x, int y)
        {
            if (!Canvas.Lit || x == 0 || Deck.Card.Mode != SpiralCardMode.Game || Canvas.Selected != "a")
                return Canvas.Go(x, y);
            TurnGame(x);
            return true;
        }

        public override void Draw(WiiCanvas canvas)
        {
            canvas.Fill(canvas.Full, 0, new Color(0.06f, 0.08f, 0.18f, Ink.Contrast ? 0.94f : 0.72f));
            DrawBig(canvas, 300, 50, 1.14f, mouse: false);
            var (name, about) = SpiralCardText(Deck, Deck.Card.Mode);
            canvas.Text(1090, 230, name, 52, Colors.White, WiiAlign.Middle, bold: true, max: 520);
            canvas.Words(1090, 300, 500, about, 28, Colors.White, 3);
            Deck.Pill(canvas, "change", new Rect2(920, 440, 340, 66), T("Cambiar en Archivo", "Change in File"), SpiralInk.Green, 28, PressMode);
            Deck.Pill(canvas, "close", new Rect2(920, 530, 340, 66), T("Cerrar", "Close"), SpiralInk.Lilac, 28, () => Deck.Close(), WiiCue.Back);
        }
    }

    // ---- Settings ----------------------------------------------------------------------------------------------------

    /// <summary>Only how the interface looks and sounds; every change is seen at once and is kept with «Guardar».</summary>
    private sealed class SpiralSettings(SpiralDeck deck) : SpiralPage(deck)
    {
        private bool _opened;
        private SpiralPreferences Look => Deck.Look;

        public override string HintKey => Look.Corner.ToString();
        public override Func<SpiralDeck, SpiralPage> Again()
        {
            string? origin = Origin;
            return deck => new SpiralSettings(deck) { Origin = origin };
        }

        public override void Entered()
        {
            if (!_opened || Canvas.Selected.Length == 0)
                Canvas.Choose("row0");
            _opened = true;
        }

        public override bool Back()
        {
            Deck.ApplyLook(Deck.Kept);
            return false;
        }

        private static T Next<T>(T value, int step) where T : struct, Enum => Enum.GetValues<T>()[Wrap(Convert.ToInt32(value) + step, Enum.GetValues<T>().Length)];
        private string Yes(bool on) => on ? T("Sí", "Yes") : "No";

        private (string Name, string Value, Func<int, SpiralPreferences> Turn)[] Rows() =>
        [
            (T("Color", "Colour"), new[] { T("Azul", "Blue"), T("Rosa", "Pink"), T("Verde", "Green"), T("Violeta", "Violet"), T("Naranja", "Orange"), T("Noche", "Night") }[(int)Look.Colour], step => Look with { Colour = Next(Look.Colour, step) }),
            (T("Dibujo del fondo", "Background drawing"), new[] { T("Ondas", "Waves"), T("Espiral", "Spiral"), T("Liso", "Plain") }[(int)Look.Backdrop], step => Look with { Backdrop = Next(Look.Backdrop, step) }),
            (T("Fondo en movimiento", "Moving background"), Yes(Look.Motion), _ => Look with { Motion = !Look.Motion }),
            (T("Mover el icono elegido", "Move the chosen icon"), Yes(Look.Swing), _ => Look with { Swing = !Look.Swing }),
            (T("Tarjeta de la esquina", "Corner card"), new[] { T("Derecha", "Right"), T("Izquierda", "Left"), T("Oculta", "Hidden") }[(int)Look.Corner], step => Look with { Corner = Next(Look.Corner, step) }),
            (T("Color de la tarjeta", "Card colour"), new[] { T("Blanca", "White"), T("Azul", "Blue"), T("Verde", "Green"), T("Roja", "Red"), T("Amarilla", "Yellow") }[(int)Look.Card], step => Look with { Card = Next(Look.Card, step) }),
            (T("Reloj", "Clock"), Look.Clock24 ? T("24 horas", "24 hours") : T("12 horas", "12 hours"), _ => Look with { Clock24 = !Look.Clock24 }),
            (T("Sonidos", "Sounds"), Yes(Look.Sounds), _ => Look with { Sounds = !Look.Sounds }),
            (T("Sonido de arranque", "Start sound"), Yes(Look.Boot), _ => Look with { Boot = !Look.Boot })
        ];

        public override bool Move(int x, int y)
        {
            if (Canvas.Lit && x != 0 && Canvas.Selected.StartsWith("row"))
            {
                Deck.ApplyLook(Rows()[Canvas.Selected[3] - '0'].Turn(x));
                return true;
            }
            return Canvas.Go(x, y);
        }

        public override void Draw(WiiCanvas canvas)
        {
            Deck.Strip(canvas, T("Ajustes", "Settings"));
            var rows = Rows();
            Deck.Glass(canvas, new Rect2(130, 118, 780, 564));
            for (int index = 0; index < rows.Length; index++)
            {
                var row = rows[index];
                var area = new Rect2(142, 130 + index * 60, 756, 57);
                string key = "row" + index;
                float warm = canvas.Warm(key, canvas.Target(key, area, $"{row.Name}: {row.Value}", () => Deck.ApplyLook(row.Turn(1))));
                if (warm > 0.02f)
                {
                    canvas.Fill(area, 28, Ink.Contrast ? new Color("404000") : new Color(1, 1, 1, 0.8f * warm));
                    canvas.Edge(area.Grow(-2), 27, 5, Ink.Focus with { A = warm });
                }
                float y = area.GetCenter().Y;
                canvas.Text(area.Position.X + 28, y, row.Name, 28, Ink.Ink, max: 420);
                canvas.Text(area.End.X - 150, y, row.Value, 28, Ink.Ink, WiiAlign.Middle, bold: true, max: 190);
                foreach (int side in new[] { -1, 1 })
                {
                    float x = area.End.X - 150 + side * 118;
                    canvas.Shape([new(x - 5 * side, y - 11), new(x + 8 * side, y), new(x - 5 * side, y + 11)], warm > 0.3f ? Ink.Focus : Ink.Soft);
                }
            }
            // An icon of the menu and the card, as they will be.
            bool moves = Look.Swing && !Deck.Still;
            float beat = (float)Deck.Clock * MathF.Tau / 2.2f, wide = moves ? MathF.Cos(0.56f * MathF.Sin(beat)) : 1;
            if (SpiralIcon("play") is { } icon)
                using (canvas.Group(1120, 262 - (moves ? 6 * (1 - MathF.Cos(beat)) : 0), wide, tall: 1))
                    canvas.Fit(icon, new Rect2(-110, -92, 220, 184));
            using (canvas.Group(1022, 390, 0.44f))
                Deck.Card.Draw(canvas, Deck.Facts(), Look.Card, canvas.Pixels * 0.44f, "");
            Deck.BackPill(canvas);
            Deck.Pill(canvas, "reset", new Rect2(400, 702, 240, 60), T("Restablecer", "Reset"), SpiralInk.White, 27, () => Deck.ApplyLook(Look.Reset()));
            Deck.Pill(canvas, "save", new Rect2(700, 702, 210, 60), T("Guardar", "Save"), SpiralInk.Orange, 27, () =>
            {
                Deck.SaveLook(Look);
                Deck.Say(T("Ajustes guardados.", "Settings saved."));
                Deck.Close();
            });
        }
    }
}
