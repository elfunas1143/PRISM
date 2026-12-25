using Godot;
using ProjectLauncher.Core;

/// <summary>
/// What is seen in the channels, made by PRISM with the art of each game; the ten ways the logo comes in; and the small
/// drawings of the menu.
/// </summary>
public partial class ProfilesScreen
{
    private static class WiiArt
    {
        private static readonly Vector2 Small = new(288, 158);
        private static readonly ResourceKind[] Scenes = [ResourceKind.Background, ResourceKind.Screenshot];

        // ---- The square ----

        /// <summary>A channel of the menu, inside its round border.</summary>
        public static void Tile(WiiDeck deck, WiiCanvas canvas, WiiTile tile, Rect2 area, bool moves, float edge, Color border)
        {
            float pixels = canvas.Pixels * area.Size.X / Small.X;
            // Each channel goes at its own time, so they do not beat together.
            double clock = deck.Clock + Seed(tile.Name) % 700 / 100.0;
            bool still = deck.Still || !moves;
            canvas.Fill(area, 22, canvas.Ink.Contrast ? Colors.Black : new Color("d6d6d8"));
            if (deck.Face($"tile:{tile.Name}:{(int)(pixels * 50)}", Small, pixels, !still, face => Icon(deck, face, tile, still ? 1.4 : clock)) is { } picture)
                canvas.Picture(picture, area.Grow(-1), 21, new Rect2(0, 0, 1, 1));
            canvas.Edge(area.Grow(-edge / 2), 22 - edge / 2, edge, canvas.Ink.Contrast && edge < 6 ? Colors.White : border);
        }

        private static void Icon(WiiDeck deck, WiiCanvas canvas, WiiTile tile, double time)
        {
            var all = new Rect2(Vector2.Zero, Small);
            if (tile.Own)
            {
                Fixed(deck, canvas, tile, (float)time, ground: true);
                return;
            }
            IconOf(deck, canvas, tile.Game!, time, deck.Channel(tile.Game!.Id, WiiPart.Icon));
        }

        public static bool HasScene(WiiShow show) => show is WiiShow.All or WiiShow.CoverOver or WiiShow.LogoOver or WiiShow.Background;
        public static bool HasLogo(WiiShow show) => show is WiiShow.All or WiiShow.LogoOver or WiiShow.Logo;

        /// <summary>The picture that stands over the background, or null when the title takes its place.</summary>
        private static Texture2D? Standing(WiiDeck deck, GameEntry game, WiiShow show, int limit) => show == WiiShow.Icon
            ? deck.Art(game, limit, ResourceKind.Icon, ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Disc)
            : deck.Art(game, limit, ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Icon, ResourceKind.Disc);

        /// <summary>
        /// The square of a game: its background drifting, with the cover and the title taking turns over it, or only what the
        /// user wants to see.
        /// </summary>
        public static void IconOf(WiiDeck deck, WiiCanvas canvas, GameEntry game, double time, WiiLook? look)
        {
            var all = new Rect2(Vector2.Zero, Small);
            var show = deck.Shows(WiiPart.Icon, look);
            look ??= WiiLook.Default;
            float t = (float)time;
            var scene = HasScene(show) ? deck.Art(game, 512, Scenes) : null;
            var card = scene is null && show is WiiShow.All or WiiShow.Background ? deck.Art(game, 512, ResourceKind.Card) : null;
            Ground(canvas, all, game.Title);
            if ((scene ?? card) is { } back)
            {
                canvas.Picture(back, all, 0, Drift(back, Small, look, t, 0.1f));
                if (show != WiiShow.Background)
                    canvas.Fill(all, 0, ["00000000", "00000000@.5", "00000066"]);
            }
            // A card already carries its title.
            if (card is not null || show == WiiShow.Background && scene is not null)
                return;
            if (show != WiiShow.All)
            {
                var alone = show is WiiShow.Cover or WiiShow.CoverOver or WiiShow.Icon ? Standing(deck, game, show, 512) : null;
                if (alone is not null && show == WiiShow.Cover)
                    Behind(canvas, alone, all);
                using var _ = canvas.Group(144, 79 + MathF.Sin(t * 1.3f) * 2.5f, look.LogoSize);
                if (alone is null)
                    Name(deck, canvas, game, new Rect2(-125, -52, 250, 104), 36, 256);
                else
                    Stood(canvas, alone, new Rect2(-100, -66, 200, 132), 2, show == WiiShow.Icon);
                return;
            }
            Specks(canvas, all, game.Title, t, 8);
            float turn = t / 7 % 1;
            var cover = deck.Art(game, 256, ResourceKind.FrontCover, ResourceKind.Icon, ResourceKind.Disc);
            if (cover is not null)
            {
                var (size, seen) = BeatA(turn);
                using var _ = canvas.Group(144, 79, size * look.LogoSize, 0, seen);
                Stood(canvas, cover, new Rect2(-70, -62, 140, 124), 2);
            }
            var (shift, shown) = cover is null ? (0, 1) : BeatB(turn);
            if (shown > 0.01f)
            {
                using var _ = canvas.Group(144 + shift * 288, 79, look.LogoSize, 0, shown);
                Name(deck, canvas, game, new Rect2(-125, -52, 250, 104), 36, 256);
            }
        }

        private static void Stood(WiiCanvas canvas, Texture2D picture, Rect2 area, float edge, bool bare = false)
        {
            var place = canvas.Fit(picture, area);
            // Icons may be transparent: a border would draw a box around them.
            if (!bare)
                canvas.Edge(place, edge * 1.5f, edge, new Color(1, 1, 1, 0.75f));
        }

        /// <summary>The cover itself, large and dark, behind the cover.</summary>
        private static void Behind(WiiCanvas canvas, Texture2D cover, Rect2 area)
        {
            canvas.Picture(cover, area, 0, WiiCanvas.Cover(cover.GetSize(), area.Size.X / area.Size.Y, 0.35f));
            canvas.Fill(area, 0, new Color(0, 0, 0, 0.6f));
        }

        private static (float Size, float Seen) BeatA(float t) => t switch
        {
            < 0.09f => (Mathf.Lerp(0.2f, 1.12f, t / 0.09f), t / 0.09f), < 0.13f => (Mathf.Lerp(1.12f, 1, (t - 0.09f) / 0.04f), 1), < 0.44f => (1, 1),
            < 0.5f => (Mathf.Lerp(1, 1.7f, (t - 0.44f) / 0.06f), 1 - (t - 0.44f) / 0.06f), _ => (1, 0)
        };
        private static (float Shift, float Seen) BeatB(float t) => t switch
        {
            < 0.48f => (0, 0), < 0.56f => (Mathf.Lerp(0.35f, 0, Ease((t - 0.48f) / 0.08f)), (t - 0.48f) / 0.08f), < 0.92f => (0, 1),
            _ => (Mathf.Lerp(0, -0.35f, (t - 0.92f) / 0.08f), 1 - (t - 0.92f) / 0.08f)
        };
        private static float Ease(float t) => 1 - (1 - t) * (1 - t);

        /// <summary>The logo of the game or, without it, its title.</summary>
        private static void Name(WiiDeck deck, WiiCanvas canvas, GameEntry game, Rect2 area, float size, int limit)
        {
            if (deck.Art(game, limit, ResourceKind.Logo) is { } logo)
            {
                canvas.Fit(logo, new Rect2(area.Position + new Vector2(0, area.Size.Y * 0.02f), area.Size), new Color(0, 0, 0, 0.45f));
                canvas.Fit(logo, area);
                return;
            }
            float width = WiiCanvas.Width(game.Title, size, true);
            int lines = width <= area.Size.X ? 1 : 2;
            if (width > area.Size.X * 1.9f)
                size *= Math.Max(0.55f, area.Size.X * 1.9f / width);
            string[] split = lines == 1 ? [game.Title] : Halves(game.Title);
            for (int line = 0; line < split.Length; line++)
                canvas.Text(area.GetCenter().X, area.GetCenter().Y + (line - (split.Length - 1) / 2f) * size * 1.15f, split[line], size, Colors.White, WiiAlign.Middle, bold: true, max: area.Size.X, halo: size * 0.14f, rim: new Color(0, 0, 0, 0.5f));
        }

        private static string[] Halves(string title)
        {
            var words = title.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 2)
                return [title];
            int cut = Enumerable.Range(1, words.Length - 1).MinBy(at => Math.Abs(string.Join(' ', words[..at]).Length - string.Join(' ', words[at..]).Length));
            return [string.Join(' ', words[..cut]), string.Join(' ', words[cut..])];
        }

        private static uint Seed(string text)
        {
            uint hash = 2166136261;
            foreach (char letter in text)
                hash = (hash ^ letter) * 16777619;
            return hash;
        }

        /// <summary>Two colours of the game's own, from its title.</summary>
        private static void Ground(WiiCanvas canvas, Rect2 area, string title)
        {
            float hue = Seed(title) % 360 / 360f;
            canvas.Fill(area, 0, [Color.FromHsv(hue, 0.62f, 0.42f).ToHtml(false), Color.FromHsv((hue + 0.07f) % 1, 0.55f, 0.82f).ToHtml(false)]);
        }

        /// <summary>The part of the background the user framed, moving slowly inside it.</summary>
        private static Rect2 Drift(Texture2D picture, Vector2 frame, WiiLook look, float time, float room)
        {
            var (x, y, width, height) = look.Crop(picture.GetWidth() / (float)picture.GetHeight(), frame.X / frame.Y);
            float close = 1 - room * (0.6f + 0.4f * MathF.Sin(time * 0.45f));
            var size = new Vector2(width, height) * close;
            var spare = new Vector2(width, height) - size;
            return new Rect2(x + spare.X * (0.5f + 0.5f * MathF.Sin(time * 0.31f)), y + spare.Y * (0.5f + 0.5f * MathF.Cos(time * 0.23f)), size);
        }

        /// <summary>Points of light that rise, as many channels of the console had.</summary>
        private static void Specks(WiiCanvas canvas, Rect2 area, string title, float time, int count)
        {
            uint seed = Seed(title);
            for (int index = 0; index < count; index++)
            {
                float a = Part(index * 3), b = Part(index * 3 + 1), c = Part(index * 3 + 2), pace = 4 + 5 * a;
                float at = (time / pace + b) % 1;
                float seen = Math.Min(1, Math.Min(at / 0.15f, (1 - at) / 0.3f)) * 0.5f;
                canvas.Dot(area.Position.X + area.Size.X * ((c + index / (float)count) % 1) + MathF.Sin(time + index) * area.Size.Y * 0.02f, area.End.Y - at * area.Size.Y * 1.05f, area.Size.Y * (0.008f + 0.016f * b), new Color(1, 1, 1, seen));
            }
            float Part(int number) => ((seed + (uint)number * 2654435761u) * 1103515245u >> 8) % 1000 / 1000f;
        }

        // ---- The presentation ----

        /// <summary>The animation of a channel once inside.</summary>
        public static void Banner(WiiDeck deck, WiiCanvas canvas, WiiTile tile, Rect2 area, double since)
        {
            canvas.Fill(area, 0, new Color("101216"));
            var frame = area.Size;
            var whole = new Rect2(Vector2.Zero, frame);
            double time = deck.Still ? 30 : since;
            if (deck.Face($"banner:{tile.Name}:{(int)frame.X}x{(int)frame.Y}", frame, canvas.Pixels, !deck.Still, face =>
                {
                    if (tile.Own)
                    {
                        Fixed(deck, face, tile, (float)time, whole);
                        return;
                    }
                    Presentation(deck, face, tile.Game!, whole, time, deck.Channel(tile.Game!.Id, WiiPart.Banner));
                }) is { } picture)
                canvas.Picture(picture, area, 0, new Rect2(0, 0, 1, 1));
        }

        /// <summary>A channel the user has not touched: the logo over the background or, when one is missing, under the cover.</summary>
        public static WiiLook Usual(WiiDeck deck, GameEntry game, WiiPart part, WiiShow? show = null)
        {
            if (part == WiiPart.Icon)
                return WiiLook.Default with { Show = show };
            bool under = (show ?? deck.Look.BannerShows) == WiiShow.All && (deck.Art(game, 2048, Scenes) is null || deck.Art(game, 1024, ResourceKind.Logo) is null) && Standing(deck, game, WiiShow.All, 1024) is not null;
            return under ? WiiLook.Default with { Show = show, LogoY = 0.8f, LogoSize = 0.62f, LogoDelay = 0.6f } : WiiLook.Default with { Show = show, LogoDelay = 0.4f, Entrance = WiiEntrance.Drop };
        }

        public static void Presentation(WiiDeck deck, WiiCanvas canvas, GameEntry game, Rect2 area, double time, WiiLook? own)
        {
            float t = (float)time;
            var show = deck.Shows(WiiPart.Banner, own);
            var look = own ?? Usual(deck, game, WiiPart.Banner);
            Ground(canvas, area, game.Title);
            var scene = HasScene(show) ? deck.Art(game, 2048, Scenes) : null;
            if (scene is not null)
            {
                canvas.Picture(scene, area, 0, Drift(scene, area.Size, look, t, 0.12f));
                if (show != WiiShow.Background)
                    canvas.Fill(area, 0, ["00000033", "00000000@.4", "00000080"]);
            }
            bool logo = deck.Art(game, 1024, ResourceKind.Logo) is not null;
            var middle = area.GetCenter();
            if (show == WiiShow.Background)
            {
                if (scene is null)
                    Letters(canvas, middle.X, middle.Y, game.Title, 96, t - 0.7f, area.Size.X - 260);
                return;
            }
            var standing = show is WiiShow.CoverOver or WiiShow.Cover or WiiShow.Icon || show == WiiShow.All && !(logo && scene is not null) ? Standing(deck, game, show, 1024) : null;
            if (standing is not null && show == WiiShow.Cover)
                Behind(canvas, standing, area);
            Specks(canvas, area, game.Title, t, 34);
            // The cover falls into place and floats, and the title comes letter by letter.
            if (standing is not null)
            {
                bool alone = show != WiiShow.All;
                float size = alone ? look.LogoSize * area.Size.Y / 612 : 1;
                var land = Land(Math.Clamp(t / 0.9f, 0, 1));
                using (canvas.Group(middle.X, (alone ? middle.Y : area.Position.Y + 215) + land.Y * 330 + MathF.Sin(Math.Max(0, t - 1) * 1.4f) * 12, land.Wide * size, 0, 1, land.Tall * size))
                    Stood(canvas, standing, alone ? new Rect2(-420, -245, 840, 490) : new Rect2(-260, -175, 520, 350), 3, show == WiiShow.Icon);
                if (alone)
                    return;
            }
            if (logo || own is not null && HasLogo(show))
                Logo(deck, canvas, game, look, t, area);
            else
                Letters(canvas, middle.X, middle.Y + (standing is null ? 0 : 185), game.Title, 96, t - 0.7f, area.Size.X - 260);
        }

        private static (float Y, float Wide, float Tall) Land(float t) => t switch
        {
            < 0.55f => (Mathf.Lerp(-1.4f, 0.06f, t / 0.55f), Mathf.Lerp(0.7f, 1.08f, t / 0.55f), Mathf.Lerp(0.7f, 0.9f, t / 0.55f)),
            < 0.75f => (Mathf.Lerp(0.06f, -0.04f, (t - 0.55f) / 0.2f), Mathf.Lerp(1.08f, 0.97f, (t - 0.55f) / 0.2f), Mathf.Lerp(0.9f, 1.04f, (t - 0.55f) / 0.2f)),
            _ => (Mathf.Lerp(-0.04f, 0, (t - 0.75f) / 0.25f), Mathf.Lerp(0.97f, 1, (t - 0.75f) / 0.25f), Mathf.Lerp(1.04f, 1, (t - 0.75f) / 0.25f))
        };

        public static void Letters(WiiCanvas canvas, float middle, float y, string text, float size, float time, float max)
        {
            float width = WiiCanvas.Width(text, size, true);
            if (width > max)
                (size, width) = (size * max / width, max);
            float x = middle - width / 2;
            for (int index = 0; index < text.Length; index++)
            {
                string letter = text[index].ToString();
                float own = WiiCanvas.Width(text[..(index + 1)], size, true) - WiiCanvas.Width(text[..index], size, true);
                float t = Math.Clamp((time - index * 0.05f) / 0.6f, 0, 1);
                if (t > 0 && letter != " ")
                {
                    float up = t < 0.65f ? Mathf.Lerp(90, -14, Ease(t / 0.65f)) : Mathf.Lerp(-14, 0, (t - 0.65f) / 0.35f);
                    float hop = (time - 2.5f - index * 0.07f) % 5 is > 0 and < 0.6f and var at ? -MathF.Sin(at / 0.6f * MathF.PI) * 12 : 0;
                    using var _ = canvas.Group(x + own / 2, y + up + hop, t < 0.65f ? Mathf.Lerp(0.3f, 1.12f, t / 0.65f) : Mathf.Lerp(1.12f, 1, (t - 0.65f) / 0.35f), 0, Math.Min(1, t * 2));
                    canvas.Text(0, 0, letter, size, Colors.White, WiiAlign.Middle, bold: true, halo: size * 0.12f, rim: new Color(0, 0, 0, 0.5f));
                }
                x += own;
            }
        }

        // ---- The logo ----

        public static readonly float[] Lengths = [1.2f, 0.9f, 0.8f, 1.2f, 0.9f, 1.3f, 1.4f, 1.1f, 1, 2];
        /// <summary>Where the logo goes at its size, over a presentation.</summary>
        public static Rect2 LogoArea(WiiLook look, Rect2 area)
        {
            var size = new Vector2(0.56f, 0.40f) * area.Size.Y * new Vector2(1440 / 612f, 1) * look.LogoSize;
            return new Rect2(area.Position + area.Size * new Vector2(look.LogoX, look.LogoY) - size / 2, size);
        }

        private static float Keys(float t, params (float At, float Value)[] keys)
        {
            for (int index = 1; index < keys.Length; index++)
                if (t <= keys[index].At)
                    return Mathf.Lerp(keys[index - 1].Value, keys[index].Value, Ease((t - keys[index - 1].At) / (keys[index].At - keys[index - 1].At)));
            return keys[^1].Value;
        }

        public static void Logo(WiiDeck deck, WiiCanvas canvas, GameEntry game, WiiLook look, float time, Rect2 area)
        {
            float since = time - look.LogoDelay;
            if (since <= 0)
                return;
            float t = Math.Clamp(since / Lengths[(int)look.Entrance], 0, 1), unit = area.Size.Y / 388;
            float x = 0, y = 0, wide = 1, tall = 1, seen = 1, part = 1, bright = 1, mist = 0;
            switch (look.Entrance)
            {
                case WiiEntrance.Fade: seen = t; break;
                case WiiEntrance.Zoom: wide = tall = Keys(t, (0, 0.2f), (0.7f, 1.08f), (1, 1)); seen = Keys(t, (0, 0), (0.7f, 1)); break;
                case WiiEntrance.Punch:
                    wide = tall = Keys(t, (0, 3.4f), (0.45f, 1));
                    seen = Keys(t, (0, 0), (0.45f, 1));
                    x = Keys(t, (0, 0), (0.45f, 0), (0.55f, 9), (0.65f, -8), (0.75f, 5), (1, 0));
                    y = Keys(t, (0, 0), (0.45f, 0), (0.55f, -7), (0.65f, 6), (0.75f, -3), (1, 0));
                    break;
                case WiiEntrance.Drop: y = Keys(t, (0, -420), (0.45f, 0), (0.6f, -64), (0.75f, 0), (0.87f, -18), (1, 0)); break;
                case WiiEntrance.Slide: x = Keys(t, (0, -900), (0.72f, 24), (1, 0)); break;
                case WiiEntrance.Wipe: part = Ease(t); break;
                case WiiEntrance.Flash: bright = Keys(t, (0, 9), (0.35f, 7), (1, 1)); seen = Keys(t, (0, 0), (0.35f, 1)); mist = Keys(t, (0, 16), (0.35f, 5), (1, 0)); break;
                case WiiEntrance.Turn: wide = MathF.Cos(Mathf.DegToRad(Keys(t, (0, -110), (0.65f, 16), (1, 0)))); seen = Keys(t, (0, 0), (0.65f, 1)); break;
                case WiiEntrance.Elastic: wide = Keys(t, (0, 0), (0.4f, 1.28f), (0.58f, 0.88f), (0.76f, 1.06f), (1, 1)); tall = Keys(t, (0, 0), (0.4f, 0.8f), (0.58f, 1.14f), (0.76f, 0.96f), (1, 1)); break;
                default: wide = tall = Keys(t, (0, 1.25f), (1, 1)); seen = Ease(t); mist = Keys(t, (0, 34), (1, 0)); break;
            }
            float rest = since - Lengths[(int)look.Entrance];
            if (rest > 0 && !deck.Still)
                switch (look.Rest)
                {
                    case WiiRest.Float: y -= (0.5f - 0.5f * MathF.Cos(rest * MathF.Tau / 3)) * 14; break;
                    case WiiRest.Beat: wide = tall = 1 + 0.06f * (0.5f - 0.5f * MathF.Cos(rest * MathF.Tau / 1.8f)); break;
                    case WiiRest.Shine: bright = 1 + 0.9f * Math.Max(0, 1 - Math.Abs(rest / 3.5f % 1 - 0.85f) / 0.15f); break;
                }
            if (Math.Abs(wide) < 0.01f || tall < 0.01f || seen <= 0.004f)
                return;
            var place = LogoArea(look, area);
            var own = new Rect2(-place.Size / 2, place.Size);
            var middle = place.GetCenter() + new Vector2(x, y) * unit;
            var logo = deck.Art(game, 1024, ResourceKind.Logo);
            // Out of focus: the same picture several times around its place, each fainter.
            int copies = mist > 0.6f ? 9 : 1;
            for (int copy = 0; copy < copies; copy++)
            {
                var off = copy == 0 ? Vector2.Zero : Vector2.Right.Rotated(copy * MathF.Tau / 8) * mist * unit * 0.8f;
                using var _ = canvas.Group(middle.X + off.X, middle.Y + off.Y, wide, 0, seen / (copies == 1 ? 1 : 3.2f), tall);
                if (logo is null)
                {
                    // Without a logo the title takes its place.
                    float size = Math.Min(own.Size.Y * 0.5f, own.Size.X / Math.Max(1, WiiCanvas.Width(game.Title, 1, true)));
                    canvas.Text(0, 0, part >= 1 ? game.Title : game.Title[..(int)(game.Title.Length * part)], size, Colors.White, WiiAlign.Middle, bold: true, halo: size * 0.12f, rim: new Color(0, 0, 0, 0.55f));
                    continue;
                }
                var fit = logo.GetSize() * Math.Min(own.Size.X / logo.GetWidth(), own.Size.Y / logo.GetHeight());
                var at = new Rect2(-fit / 2, new Vector2(fit.X * part, fit.Y));
                Piece(at with { Position = at.Position + new Vector2(0, 5 * unit) }, new Color(0, 0, 0, 0.5f));
                Piece(at, new Color(bright, bright, bright));

                void Piece(Rect2 to, Color tint) => canvas.Region(logo, to, new Rect2(0, 0, logo.GetWidth() * part, logo.GetHeight()), tint);
            }
        }

        // ---- The channels of the console ----

        private static readonly string[] Polaroids = ["5cc3ef", "c62b1c", "3b2a6b", "7ed05a"];

        /// <param name="banner">The place of the presentation; without it, the square.</param>
        private static void Fixed(WiiDeck deck, WiiCanvas canvas, WiiTile tile, float time, Rect2? banner = null, bool ground = false)
        {
            var area = banner ?? new Rect2(Vector2.Zero, Small);
            canvas.Fill(area, 0, tile.Name == "videos" ? ["f5a94f", "ec8430"] : ["ffffff", "ffffff@.55", "e8edf1"]);
            string line = tile.Name switch
            {
                "disc" => tile.Game?.Title ?? deck.T("Todavía sin partidas", "Nothing played yet"), "music" => deck.T("Tus álbumes y bandas sonoras", "Your albums and soundtracks"),
                "videos" => deck.T("Tráileres de tu biblioteca", "Trailers of your library"), _ => deck.T("Todos tus juegos", "All your games")
            };
            var ink = new Color(tile.Name == "videos" ? "4a2408" : "14566f");
            if (banner is not null)
            {
                using (canvas.Group(area.GetCenter().X - 400, 40 - (1 - Ease(Math.Clamp(time / 0.6f, 0, 1))) * 90, 2.78f, 0, Math.Clamp(time / 0.35f, 0, 1)))
                    Emblem(1);
                canvas.Text(area.GetCenter().X, 508, line, 42, ink, WiiAlign.Middle, bold: true, max: area.Size.X - 300);
                if (tile.Disc && tile.Game is not null)
                    canvas.Text(area.GetCenter().X, 562, deck.T("Sigue donde lo dejaste", "Go on where you left it"), 28, new Color("5c6067"), WiiAlign.Middle);
                return;
            }
            Emblem(1);
            if (!tile.Disc)
                canvas.Text(144, 140, tile.Title, 19, tile.Name == "videos" ? Colors.White : ink, WiiAlign.Middle, bold: true, max: 260);

            void Emblem(float _)
            {
                switch (tile.Name)
                {
                    case "disc":
                        var label = tile.Game is { } last ? deck.Art(last, 512, ResourceKind.Disc) ?? deck.Art(last, 512, ResourceKind.FrontCover, ResourceKind.Icon, ResourceKind.Card) : null;
                        Disc(canvas, label, 144, 79, 60, time * 0.7f);
                        break;
                    case "music":
                        for (int bar = 0; bar < 10; bar++)
                        {
                            float tall = 30 + 22 * (0.5f + 0.5f * MathF.Sin(time * (2.4f + 0.37f * (bar % 5)) + bar * 1.7f));
                            canvas.Fill(new Rect2(24 + bar * 25, 126 - tall, 15, tall), 4, new Color("34beed") with { A = 0.35f + 0.06f * (bar % 7) });
                        }
                        using (canvas.Group(0, MathF.Sin(time * 2.4f) * 3))
                        {
                            var note = new Color("1b7fa3");
                            canvas.Line([new(118, 88), new(118, 36), new(176, 24), new(176, 77)], 9, note);
                            canvas.Line([new(118, 48), new(176, 36)], 9, note);
                            canvas.Dot(107, 90, 13, note);
                            canvas.Dot(165, 79, 13, note);
                        }
                        break;
                    case "videos":
                        float shift = time / 14 % 1 * 384;
                        for (int index = 0; index < 9; index++)
                        {
                            float x = index * 96 - 60 - shift;
                            if (x is < -100 or > 300 && banner is null || x < -70 || x > 260 && banner is not null)
                                continue;
                            using var __ = canvas.Group(x + 42, 69 + index % 2 * 12, 1, Mathf.DegToRad(-5 + index % 4 * 3.4f));
                            canvas.Fill(new Rect2(-42, -35, 84, 70), 0, Colors.White);
                            canvas.Fill(new Rect2(-36, -29, 72, 48), 0, new Color(Polaroids[index % 4]));
                            canvas.Shape([new(-8, -17), new(12, -5), new(-8, 7)], Colors.White);
                        }
                        break;
                    default:
                        using (canvas.Group(144, 76 + MathF.Sin(time * 2.4f) * 4, 0.92f))
                        {
                            canvas.Shape([new(-32, -38), new(32, -38), new(41, 36), new(-41, 36)], new Color("34beed"));
                            canvas.Line([new(-16, -32), new(-16, -48), .. Enumerable.Range(0, 13).Select(step => new Vector2(0, -48) + Vector2.Left.Rotated(step * MathF.PI / 12) * 16), new(16, -32)], 6, new Color("1b7fa3"));
                            foreach (int row in new[] { -12, 3, 18 })
                                canvas.Fill(new Rect2(-14, row - 3.5f, 28, 7), 0, Colors.White);
                        }
                        break;
                }
            }
        }

        /// <summary>A disc with its light; blank when there is no picture for it.</summary>
        public static void Disc(WiiCanvas canvas, Texture2D? label, float x, float y, float radius, float turn, Color? blank = null)
        {
            canvas.Disc(label, x, y, radius, turn, blank ?? new Color("c9ccd1"));
            for (int ray = 0; ray < 2; ray++)
            {
                float from = (label is null ? turn : 0) + ray * MathF.PI - 0.95f;
                canvas.Shape([new(x, y), .. Enumerable.Range(0, 9).Select(step => new Vector2(x, y) + Vector2.Right.Rotated(from + step * 0.085f) * radius)], new Color(1, 1, 1, label is null ? 0.55f : 0.2f));
            }
            canvas.Ring(x, y, radius, Math.Max(1.5f, radius * 0.012f), new Color(0, 0, 0, 0.18f));
            canvas.Dot(x, y, radius * 0.26f, new Color("b4b8be"));
            canvas.Dot(x, y, radius * 0.235f, Colors.White);
            canvas.Dot(x, y, radius * 0.09f, new Color("d3d6da"));
        }

        // ---- The small drawings ----

        private static readonly string[] Digits = ["abcdef", "bc", "abged", "abgcd", "fgbc", "afgcd", "afgedc", "abc", "abcdefg", "abcdfg"];

        public static void Clock(WiiCanvas canvas, bool long24, double clock, bool still)
        {
            var now = DateTime.Now;
            int hour = long24 ? now.Hour : now.Hour % 12 == 0 ? 12 : now.Hour % 12;
            var ink = canvas.Ink.OnBar;
            using var _ = canvas.Group(long24 ? 626 : 600, 596);
            Digit(hour / 10 is 0 ? -1 : hour / 10, 0);
            Digit(hour % 10, 54);
            Digit(now.Minute / 10, 132);
            Digit(now.Minute % 10, 186);
            if (still || clock % 1 < 0.5)
            {
                canvas.Fill(new Rect2(108, 18, 7, 7), 0, ink);
                canvas.Fill(new Rect2(108, 40, 7, 7), 0, ink);
            }
            if (!long24)
                canvas.Text(238, 54, now.Hour < 12 ? "AM" : "PM", 21, ink, bold: true);

            void Digit(int value, float x)
            {
                if (value < 0)
                    return;
                foreach (char part in Digits[value])
                {
                    var (a, b) = part switch
                    {
                        'a' => (new Vector2(8, 4), new Vector2(30, 4)), 'b' => (new(34, 8), new(34, 28)), 'c' => (new(34, 38), new(34, 58)), 'd' => (new(8, 62), new(30, 62)),
                        'e' => (new(4, 38), new(4, 58)), 'f' => (new(4, 8), new(4, 28)), _ => (new Vector2(8, 33), new Vector2(30, 33))
                    };
                    canvas.Line([a + new Vector2(x, 0), b + new Vector2(x, 0)], 6, ink);
                }
            }
        }

        public static void Card(WiiCanvas canvas, float x, float y, float size)
        {
            using var _ = canvas.Group(x, y, size);
            var line = canvas.Ink.Contrast ? Colors.White : new Color("8b9099");
            Vector2[] shape = [new(-24, -32), new(12, -32), new(24, -20), new(24, 32), new(-24, 32)];
            canvas.Shape(shape, canvas.Ink.Contrast ? Colors.Black : new Color("e9ebee"));
            canvas.Line([.. shape, shape[0], shape[1]], 4, line);
            canvas.Fill(new Rect2(-16, -24, 26, 16), 0, new Color("a9aeb6"));
            canvas.Fill(new Rect2(-16, 4, 32, 20), 0, canvas.Ink.Accent);
            canvas.Line([new(-10, 14), new(10, 14)], 4, canvas.Ink.Contrast ? Colors.Black : Colors.White);
        }

        public static void Envelope(WiiCanvas canvas)
        {
            canvas.Fill(new Rect2(-32, -22, 64, 44), 5, canvas.Ink.Contrast ? Colors.White : new Color("8b9099"));
            canvas.Line([new(-30, -19), new(0, 5), new(30, -19)], 5, canvas.Ink.Contrast ? Colors.Black : new Color("f1f2f4"));
        }

        public static void Calendar(WiiCanvas canvas)
        {
            var line = canvas.Ink.Contrast ? Colors.White : new Color("8b9099");
            canvas.Edge(new Rect2(-22, -18, 44, 38), 3, 4, line);
            foreach (float y in new[] { -8f, 6f })
                canvas.Line([new(-22, y), new(22, y)], 3.5f, line);
            foreach (float x in new[] { -11f, 0f, 11f })
                canvas.Line([new(x, -8), new(x, 20)], 3.5f, line);
        }

        public static void Pen(WiiCanvas canvas)
        {
            var line = canvas.Ink.Contrast ? Colors.White : new Color("8b9099");
            canvas.Line([new(12, 4), new(12, 22), new(-18, 22), new(-18, -20), new(4, -20)], 4, line);
            Vector2[] pen = [new(-9, 13), new(-7, 4), new(17, -20), new(23, -14), new(-1, 10), new(-9, 13)];
            canvas.Line([.. pen, pen[1]], 3.5f, line);
        }
    }
}
