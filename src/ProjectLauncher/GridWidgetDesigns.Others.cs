using Godot;
using ProjectLauncher.Core;

/// <summary>The random game, image, application and music designs (2026-12-20).</summary>
internal sealed partial class GridWidgetDesigns
{
    // ── Random game ────────────────────────────────────────────────────────────

    private bool Rolling => data.Rolling();
    private Texture2D? Shown => data.Picture() ?? Wide_;
    private string Prompt => data.Pool == 0 ? T("Todavía no hay juegos", "No games yet") : T("Confirma para elegir", "Confirm to pick");
    private string PoolText => T($"entre {data.Pool} juegos", $"from {data.Pool} games");
    private bool Picked => data.Title.Length > 0;

    private void RandomGame()
    {
        switch (look.Style)
        {
            case 1: Wheel(); break;
            case 2: FaceDownCard(); break;
            case 3: Capsules(); break;
            case 4: Dice(); break;
            case 5: Shuffle(); break;
            default: Slots(); break;
        }
    }

    private void RandomCaption(float x, float y, float room, Color ink)
    {
        c.Text(Black, Picked && !Rolling ? T("¡Te toca!", "Your pick!") : Upper(PoolText), x, y, 10, new Color(ink, 0.75f), maxWidth: room, spacing: 0.08f);
        c.Text(Black, Picked && !Rolling ? data.Title : Prompt, x, y + 22, 16, ink, maxWidth: room);
    }

    private void Slots()
    {
        c.Diagonal(Hex("c62a3a"), Hex("7a1020"));
        int reels = Wide ? 3 : 1;
        float area = Wide ? 200 : 136, left = 16, top = 26, h = 96, w = (area - (reels - 1) * 6) / reels;
        c.Round(left - 6, top - 6, area + 12, h + 12, 10, Hex("ffd34d"));
        for (int index = 0; index < reels; index++)
        {
            float x = left + index * (w + 6);
            c.Rect(x, top, w, h, Hex("fff8e2"));
            // While rolling each reel shows another game, stopping one after another.
            bool spinning = Rolling && !reduceMotion;
            var picture = spinning && data.Reel.Count > 0 ? data.Reel[(int)(Motion * 14 + index * 3) % data.Reel.Count] : Shown;
            if (picture is not null)
                c.Cover(picture, x + 3, top + 3, w - 6, h - 6, 0.5f, 0.4f);
            c.Vertical(new Color(0, 0, 0, 0.35f), new Color(0, 0, 0, 0), x, top, w, 18);
            c.Vertical(new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.35f), x, top + h - 18, w, 18);
        }
        c.Rect(left - 6, top + h / 2 - 1, area + 12, 2, Hex("c62a3a", 0.7f));
        if (!Wide)
        {
            c.Text(Black, Picked && !Rolling ? data.Title : Prompt, 84, 146, 12, White, HorizontalAlignment.Center, 150);
            return;
        }
        c.Round(W - 28, 30, 8, 60, 4, Hex("4b4f5a"));
        c.Circle(W - 24, Rolling ? 96 : 30, 10, Hex("ffd34d"));
        RandomCaption(236, 74, W - 236 - 40, White);
    }

    private void Wheel()
    {
        c.Diagonal(Hex("1d2236"), Hex("0d1020"));
        float cx = Wide ? 84 : 84, r = Wide ? 70 : 72;
        float spin = Rolling && !reduceMotion ? Motion * 520 : 0;
        string[] colours = ["ff5d73", "ffb02e", "ffd34d", "5cc399", "2f7bff", "9a7ce8", "ff8ab3", "49c6e5"];
        for (int index = 0; index < 8; index++)
        {
            var from = spin + index * 45f;
            Slice(cx, 84, r, from, from + 45, Hex(colours[index]));
        }
        c.Outline(cx, 84, r, 4, White);
        c.Circle(cx, 84, r * 0.42f, White);
        if (Shown is { } picture && !Rolling)
            c.Cover(picture, cx - r * 0.32f, 84 - r * 0.32f, r * 0.64f, r * 0.64f, 0.5f, 0.4f);
        else
            c.Text(Black, "?", cx, 84, 26, Ink, HorizontalAlignment.Center);
        c.Poly(White, cx - 8, 84 - r - 8, cx + 8, 84 - r - 8, cx, 84 - r + 8);
        if (Wide)
            RandomCaption(178, 66, W - 194, White);
    }

    private void Slice(float cx, float cy, float r, float from, float to, Color colour)
    {
        var flat = new List<float> { cx, cy };
        for (int step = 0; step <= 8; step++)
        {
            float angle = Mathf.DegToRad(from + (to - from) * step / 8 - 90);
            flat.Add(cx + r * Mathf.Cos(angle));
            flat.Add(cy + r * Mathf.Sin(angle));
        }
        c.Poly(colour, [.. flat]);
    }

    private void FaceDownCard()
    {
        c.Fill(Hex("1f6b45"));
        c.Glow(84, 84, 120, 120, Hex("2b8a5a"));
        void Back(float x, float y, float w, float h, float turn)
        {
            c.Turn(turn, x + w / 2, y + h / 2);
            c.Shadow(x, y, w, h, 6, 6, new Color(0, 0, 0, 0.35f));
            c.Round(x, y, w, h, 6, White);
            c.Round(x + 4, y + 4, w - 8, h - 8, 4, Hex("c62a3a"));
            for (float k = -h; k < w; k += 8)
                c.Line(Mathf.Max(x + 4, x + 4 + k), y + 4 + Mathf.Max(0, -k), Mathf.Min(x + w - 4, x + 4 + k + h - 8), y + 4 + Mathf.Min(h - 8, w - 8 - k), 0.8f, Hex("ffffff", 0.25f));
            c.Straight();
        }
        float cw = 84, ch = 120, cx = Wide ? 30 : 42;
        Back(cx - 6, 24, cw, ch, -8);
        if (Picked && !Rolling && Shown is { } picture)
        {
            c.Shadow(cx + 6, 20, cw, ch, 6, 6, new Color(0, 0, 0, 0.35f));
            c.Round(cx + 6, 20, cw, ch, 6, White);
            c.Cover(picture, cx + 10, 24, cw - 8, ch - 8, 0.5f, 0.4f);
        }
        else
            Back(cx + 6, 20, cw, ch, Rolling && !reduceMotion ? Mathf.Sin(Motion * 20) * 10 : 4);
        if (!Wide)
            return;
        RandomCaption(150, 66, W - 166, White);
    }

    private void Capsules()
    {
        c.Diagonal(Hex("ffe9f0"), Hex("ffd3e0"));
        void Machine(float x)
        {
            c.Round(x + 10, 96, 80, 62, 8, Hex("e2483d"));
            c.Circle(x + 50, 60, 46, Hex("ffffff", 0.7f));
            c.Outline(x + 50, 60, 46, 3, Hex("e2483d"));
            string[] colours = ["ff5d73", "ffd34d", "5cc399", "2f7bff", "9a7ce8", "ffb02e"];
            for (int index = 0; index < 7; index++)
            {
                float jiggle = Rolling && !reduceMotion ? Mathf.Sin(Motion * 18 + index) * 3 : 0;
                c.Circle(x + 28 + index % 4 * 15, 60 + index / 4 * 16 + jiggle, 9, Hex(colours[index % colours.Length]));
            }
            c.Circle(x + 50, 124, 10, Hex("fff8e2"));
            c.Turn(Rolling && !reduceMotion ? Motion * 360 : 0, x + 50, 124);
            c.Rect(x + 44, 121, 12, 6, Hex("7a1020"));
            c.Straight();
            c.Round(x + 30, 140, 40, 12, 4, Hex("4b1010"));
        }
        void Capsule(float x, float y, float r)
        {
            c.Circle(x, y, r, White);
            if (Shown is { } picture)
                c.Cover(picture, x - r * 0.72f, y - r * 0.72f, r * 1.44f, r * 1.44f, 0.5f, 0.4f);
            c.Arc(x, y, r, 0.75f, 1.25f, 5, Hex("ff5d73"));
            c.Outline(x, y, r, 2, Hex("ff5d73"));
        }
        if (!Wide)
        {
            Machine(34);
            if (Picked && !Rolling)
                Capsule(128, 140, 22);
            return;
        }
        Machine(12);
        if (Picked && !Rolling)
            Capsule(160, 84, 44);
        RandomCaption(218, 66, W - 232, Hex("7a1020"));
    }

    private void Dice()
    {
        c.Diagonal(Hex("2f7bff"), Hex("1043c8"));
        int pips = Rolling && !reduceMotion ? (int)(Motion * 12) % 6 + 1 : Math.Max(1, data.Pool == 0 ? 1 : data.Title.Length % 6 + 1);
        void Die(float x, float y, float s, float turn)
        {
            c.Turn(turn, x + s / 2, y + s / 2);
            c.Shadow(x, y, s, s, s * 0.18f, 8, new Color(0, 0, 0, 0.3f));
            c.Round(x, y, s, s, s * 0.18f, White);
            var spots = pips switch
            {
                1 => new[] { (0.5f, 0.5f) },
                2 => [(0.28f, 0.28f), (0.72f, 0.72f)],
                3 => [(0.25f, 0.25f), (0.5f, 0.5f), (0.75f, 0.75f)],
                4 => [(0.28f, 0.28f), (0.72f, 0.28f), (0.28f, 0.72f), (0.72f, 0.72f)],
                5 => [(0.25f, 0.25f), (0.75f, 0.25f), (0.5f, 0.5f), (0.25f, 0.75f), (0.75f, 0.75f)],
                _ => [(0.28f, 0.22f), (0.72f, 0.22f), (0.28f, 0.5f), (0.72f, 0.5f), (0.28f, 0.78f), (0.72f, 0.78f)]
            };
            foreach (var (px, py) in spots)
                c.Circle(x + px * s, y + py * s, s * 0.08f, Ink);
            c.Straight();
        }
        float turn = Rolling && !reduceMotion ? Motion * 300 % 360 : -8;
        if (!Wide)
        {
            Die(44, 22, 80, turn);
            c.Text(Black, Picked && !Rolling ? data.Title : Prompt, 84, 140, 12, White, HorizontalAlignment.Center, 150);
            return;
        }
        Die(28, 34, 96, turn);
        if (Picked && !Rolling && Shown is { } picture)
            c.Cover(picture, 150, 22, 90, 124, 0.5f, 0.4f);
        float x = Picked && !Rolling ? 254 : 150;
        RandomCaption(x, 66, W - x - 14, White);
    }

    private void Shuffle()
    {
        Backdrop(Shown);
        Shade(0.4f, 0.8f);
        if (Rolling && !reduceMotion && data.Reel.Count > 1)
        {
            float slide = Motion * 6 % 1;
            var next = data.Reel[(int)(Motion * 6) % data.Reel.Count];
            c.Cover(next, W * (1 - slide), -1, W + 2, 170, 0.5f, 0.35f, new Color(1, 1, 1, 0.9f));
        }
        Pill(Black, "⤨", 12, 20, 12, Ink, new Color(1, 1, 1, 0.9f));
        c.Text(Black, Picked && !Rolling ? T("¡Te toca!", "Your pick!") : Upper(PoolText), 14, 124, 10, new Color(1, 1, 1, 0.85f), maxWidth: W - 28, spacing: 0.08f);
        c.Text(Black, Picked && !Rolling ? data.Title : Prompt, 14, 146, Wide ? 18 : 14, White, maxWidth: W - 28);
    }

    // ── Image or GIF ───────────────────────────────────────────────────────────

    private void Image()
    {
        var picture = data.Picture();
        switch (look.Style)
        {
            case 1: Framed(picture); break;
            case 2: Instant(picture); break;
            case 3: Television(picture); break;
            case 4: Slideshow(picture); break;
            case 5: Sticker(picture); break;
            default: Bleed(picture); break;
        }
    }

    private (float X, float Y) Focus => look.Choice("focus", 0, 4) switch
    {
        1 => (0.5f, 0), 2 => (0.5f, 1), 3 => (0, 0.5f), 4 => (1, 0.5f), _ => (0.5f, 0.5f)
    };

    private void Bleed(Texture2D? picture)
    {
        if (picture is null)
        {
            c.Fill(Hex("dfe4ee"));
            return;
        }
        if (look.Choice("fit", 0, 1) == 1)
        {
            c.Fill(Hex(look.Colour("colour", "111111")));
            Contain(picture, 0, 0, W, 168);
        }
        else
            c.Cover(picture, -1, -1, W + 2, 170, Focus.X, Focus.Y);
        if (data.Gif && selected)
            Pill(Black, "GIF", W - 10, 20, 10, White, new Color(0, 0, 0, 0.6f), 7, 3, HorizontalAlignment.Right);
    }

    private void Framed(Texture2D? picture)
    {
        int material = look.Choice("frame", 0, 2);
        Color frame = material switch { 1 => Hex("1b1b1f"), 2 => Hex("f6f4ef"), _ => Hex("8a5a32") };
        c.Fill(Hex("e9e4da"));
        float caption = look.Text("caption").Length > 0 ? 24 : 0;
        float border = 10, mat = 12;
        c.Shadow(6, 6, W - 12, 168 - 12 - caption, 2, 8, new Color(0, 0, 0, 0.35f));
        c.Rect(6, 6, W - 12, 156 - caption, frame);
        if (material == 0)
            for (float y = 8; y < 160 - caption; y += 5)
                c.Rect(6, y, W - 12, 1, frame.Darkened(0.12f));
        c.Rect(6 + border, 6 + border, W - 12 - border * 2, 156 - caption - border * 2, Hex("fbfaf6"));
        float ix = 6 + border + mat, iy = 6 + border + mat, iw = W - 12 - (border + mat) * 2, ih = 156 - caption - (border + mat) * 2;
        if (picture is not null)
            c.Cover(picture, ix, iy, iw, ih, Focus.X, Focus.Y);
        if (caption > 0)
        {
            c.Round(W / 2 - 60, 168 - caption, 120, 18, 2, Hex("d9c48a"));
            c.Text(Serif, look.Text("caption"), W / 2, 168 - caption + 9, 9, Hex("3a2a12"), HorizontalAlignment.Center, 112);
        }
    }

    private void Instant(Texture2D? picture)
    {
        c.Fill(Hex("efe9df"));
        float w = Wide ? Mathf.Min(150, W - 40) : 136, h = 152, x = (W - w) / 2;
        c.Turn(-3, x + w / 2, 84);
        c.Shadow(x, 8, w, h, 2, 8, new Color(0, 0, 0, 0.3f));
        c.Rect(x, 8, w, h, White);
        if (picture is not null)
            c.Cover(picture, x + 7, 15, w - 14, h - 46, Focus.X, Focus.Y);
        c.Text(Hand, look.Text("caption") is { Length: > 0 } text ? text : now.ToString("d MMM yyyy", culture), x + w / 2, 8 + h - 18, 13,
            Hex("2b2b45"), HorizontalAlignment.Center, w - 16);
        c.Straight();
        c.Rect(x + w / 2 - 22, 2, 44, 12, Hex("f6e9a8", 0.75f));
    }

    private void Television(Texture2D? picture)
    {
        c.Diagonal(Hex("6b4a2a"), Hex("3a2614"));
        float sw = W - 48, sh = 168 - 40;
        c.Round(10, 10, W - 20, 148, 14, Hex("2a1c10"));
        c.Round(16, 16, sw + 4, sh + 4, 18, Hex("111111"));
        if (picture is not null)
            c.Cover(picture, 20, 20, sw - 4, sh - 4, Focus.X, Focus.Y);
        for (float y = 20; y < 20 + sh - 4; y += 3)
            c.Rect(20, y, sw - 4, 1, new Color(0, 0, 0, 0.18f));
        float flicker = reduceMotion ? 0 : 0.04f + 0.04f * Mathf.Sin(Motion * 30);
        c.Rect(20, 20, sw - 4, sh - 4, new Color(1, 1, 1, flicker));
        c.Glow(20 + sw * 0.25f, 30, sw * 0.4f, 24, new Color(1, 1, 1, 0.1f));
        c.Circle(W - 20, 40, 5, Hex("c9b38a"));
        c.Circle(W - 20, 60, 5, Hex("c9b38a"));
        c.Circle(W - 20, 140, 2.5f, Hex("ff5d3d"));
    }

    private void Slideshow(Texture2D? picture)
    {
        if (picture is not null)
        {
            // A slow pan across the picture, as in a slideshow.
            float pan = reduceMotion ? 0.5f : 0.5f + 0.5f * Mathf.Sin(Motion / 12);
            c.Cover(picture, -1, -1, W + 2, 170, pan, Focus.Y);
        }
        else
            c.Fill(Hex("dfe4ee"));
        Shade(0.7f, 0.55f);
        for (int index = 0; index < 3; index++)
            c.Circle(W / 2 - 12 + index * 12, 154, 3.5f, index == 0 ? White : new Color(1, 1, 1, 0.45f));
    }

    private void Sticker(Texture2D? picture)
    {
        if (picture is null)
            return;
        float lift = selected ? -4 : 0, turn = selected ? -3 : -1;
        var size = picture.GetSize();
        float scale = Mathf.Min((W - 28) / size.X, 140 / size.Y), w = size.X * scale, h = size.Y * scale;
        float x = (W - w) / 2, y = (168 - h) / 2 + lift;
        c.Turn(turn, W / 2, 84);
        c.Shadow(x + 2, y + 6, w, h, 12, 10, new Color(0, 0, 0, 0.25f));
        // A white die-cut edge around the picture, as on a sticker.
        c.Round(x - 6, y - 6, w + 12, h + 12, 16, White);
        c.Picture(picture, x, y, w, h);
        c.Straight();
    }

    // ── Application ────────────────────────────────────────────────────────────

    private void App()
    {
        switch (look.Style)
        {
            case 1: AppCard(); break;
            case 2: AppGroup(); break;
            case 3: BigButton(); break;
            case 4: AppStatus(); break;
            case 5: AppGlass(); break;
            default: AppIcon(); break;
        }
    }

    private void IconAt(float x, float y, float s)
    {
        if (data.Icon is { } icon)
            Contain(icon, x, y, s, s);
        else
        {
            c.Round(x, y, s, s, s * 0.22f, data.Tint);
            c.Text(Black, data.Title.Length > 0 ? data.Title[..1].ToUpperInvariant() : "?", x + s / 2, y + s / 2, s * 0.45f, White, HorizontalAlignment.Center);
        }
    }

    private void AppIcon()
    {
        c.Diagonal(data.Tint.Lerp(White, 0.75f), data.Tint.Lerp(White, 0.45f));
        if (!Wide)
        {
            IconAt(44, 22, 80);
            c.Text(Black, data.Title, 84, 134, 13, Ink, HorizontalAlignment.Center, 150);
            return;
        }
        IconAt(26, 34, 100);
        c.Text(Black, data.Title, 148, 76, 20, Ink, maxWidth: W - 164);
        c.Text(Bold, T("Aplicación", "Application"), 148, 102, 12, new Color(Ink, 0.6f), maxWidth: W - 164);
    }

    private void AppCard()
    {
        c.Fill(White);
        float s = Wide ? 64 : 56;
        IconAt(16, 16, s);
        c.Text(Black, data.Title, Wide ? 96 : 16, Wide ? 40 : 96, Wide ? 18 : 14, Ink, maxWidth: Wide ? W - 112 : 140);
        c.Text(Bold, data.Subtitle.Length > 0 ? data.Subtitle : T("Aplicación", "Application"), Wide ? 96 : 16, Wide ? 64 : 116, 11,
            Hex("5a6a8f"), maxWidth: Wide ? W - 112 : 140);
        float bw = Wide ? 110 : 136, bx = Wide ? W - 16 - bw : 16;
        c.Round(bx, 130, bw, 26, 13, data.Tint);
        c.Text(Black, T("Abrir", "Open"), bx + bw / 2, 143, 12, White, HorizontalAlignment.Center);
    }

    private void AppGroup()
    {
        c.Fill(Hex("eef2f8"));
        var group = data.Group.Count > 0 ? data.Group : [(data.Title, data.Icon)];
        int count = Math.Min(4, group.Count);
        if (!Wide)
        {
            for (int index = 0; index < 4; index++)
            {
                float x = 18 + index % 2 * 70, y = 14 + index / 2 * 70;
                c.Round(x, y, 62, 62, 14, White);
                if (index < count)
                {
                    if (group[index].Icon is { } icon)
                        Contain(icon, x + 9, y + 9, 44, 44);
                    else
                        c.Text(Black, group[index].Name[..Math.Min(1, group[index].Name.Length)], x + 31, y + 31, 22, data.Tint, HorizontalAlignment.Center);
                }
            }
            return;
        }
        float step = (W - 24) / 4;
        for (int index = 0; index < 4; index++)
        {
            float x = 12 + index * step;
            c.Round(x + 4, 22, step - 8, step - 8, 16, White);
            if (index < count)
            {
                if (group[index].Icon is { } icon)
                    Contain(icon, x + 14, 32, step - 28, step - 28);
                c.Text(Bold, group[index].Name, x + step / 2, 22 + step + 6, 10, Ink, HorizontalAlignment.Center, step - 6);
            }
        }
    }

    private void BigButton()
    {
        c.Diagonal(Hex("2a2f4a"), Hex("141828"));
        float press = selected ? 4 : 0, s = Wide ? 120 : 120, x = Wide ? 24 : 24, y = 18;
        c.Round(x, y + 8, s, s, 26, data.Tint.Darkened(0.45f));
        c.Round(x, y + press, s, s, 26, data.Tint);
        c.Vertical(new Color(1, 1, 1, 0.25f), new Color(1, 1, 1, 0), x, y + press, s, s * 0.5f);
        IconAt(x + 28, y + 28 + press, s - 56);
        if (Wide)
        {
            c.Text(Black, data.Title, 168, 70, 20, White, maxWidth: W - 184);
            c.Text(Bold, T("Pulsa para abrir", "Press to open"), 168, 96, 12, new Color(1, 1, 1, 0.7f), maxWidth: W - 184);
        }
    }

    private void AppStatus()
    {
        bool running = data.Running();
        c.Diagonal(Hex("f7f9fc"), Hex("e3e8f2"));
        IconAt(Wide ? 22 : 40, Wide ? 30 : 16, Wide ? 96 : 88);
        float pulse = running && !reduceMotion ? 0.6f + 0.4f * Mathf.Sin(Motion * 4) : 1;
        float dx = Wide ? 112 : 124, dy = Wide ? 34 : 20;
        c.Circle(dx, dy, 9, White);
        c.Circle(dx, dy, 7, running ? Hex("2fbf71", pulse) : Hex("b8c0d0"));
        string state = running ? T("Abierta · confirmar la trae al frente", "Open · confirm brings it forward") : T("Cerrada", "Closed");
        if (!Wide)
        {
            c.Text(Black, data.Title, 84, 124, 13, Ink, HorizontalAlignment.Center, 150);
            c.Text(Bold, running ? T("Abierta", "Open") : T("Cerrada", "Closed"), 84, 146, 11, running ? Hex("2fa36b") : Hex("8a93a6"), HorizontalAlignment.Center);
            return;
        }
        c.Text(Black, data.Title, 140, 70, 19, Ink, maxWidth: W - 156);
        c.Text(Bold, state, 140, 96, 12, running ? Hex("2fa36b") : Hex("8a93a6"), maxWidth: W - 156);
    }

    private void AppGlass()
    {
        c.Fill(new Color(1, 1, 1, 0.12f));
        c.Glow(W * 0.25f, 40, 70, 70, Hex("ff8ab3", 0.55f));
        c.Glow(W * 0.75f, 130, 80, 80, Hex("7aa8ff", 0.55f));
        c.Glow(W * 0.55f, 20, 50, 50, Hex("ffd36b", 0.5f));
        float s = Wide ? 140 : 120, x = Wide ? 14 : 24;
        c.Round(x, 24, s, s - 4, 22, new Color(1, 1, 1, 0.35f), new Color(1, 1, 1, 0.75f), 1);
        IconAt(x + s / 2 - 34, 40, 68);
        // Dark ink: the glass shows the light Grid behind it.
        var ink = Hex("2a2350");
        if (!Wide)
        {
            c.Text(Black, data.Title, 84, 136, 12, ink, HorizontalAlignment.Center, s - 12);
            return;
        }
        c.Text(Black, data.Title, 172, 80, 20, ink, maxWidth: W - 188);
        c.Text(Bold, T("Pulsa para abrir", "Press to open"), 172, 104, 11, new Color(ink, 0.65f), maxWidth: W - 188);
    }

    // ── Music ──────────────────────────────────────────────────────────────────

    private bool Sounding => data.Playing();

    private void Music()
    {
        data.Cover ??= data.Picture();
        switch (look.Style)
        {
            case 1: RecordSleeve(); break;
            case 2: Cassette(); break;
            case 3: Player(); break;
            case 4: Waves(); break;
            case 5: TrackList(); break;
            default: Cover(); break;
        }
    }

    private void CoverAt(float x, float y, float s)
    {
        if (data.Cover is { } cover)
            c.Cover(cover, x, y, s, s, 0.5f, 0.5f);
        else
        {
            c.Rect(x, y, s, s, data.Tint);
            c.Text(Black, "♪", x + s / 2, y + s / 2, s * 0.4f, White, HorizontalAlignment.Center);
        }
    }

    private void Cover()
    {
        if (data.Cover is not null && !Wide)
            c.Cover(data.Cover, -1, -1, W + 2, 170);
        else
        {
            c.Diagonal(data.Tint.Lightened(0.2f), data.Tint.Darkened(0.35f));
            if (Wide)
                CoverAt(12, 12, 144);
        }
        float x = Wide ? 172 : 12, room = W - x - 12;
        if (!Wide)
            Shade(0.45f, 0.8f);
        c.Text(Bold, data.Subtitle, x, Wide ? 62 : 124, 11, new Color(1, 1, 1, 0.8f), maxWidth: room);
        c.Text(Black, data.Title, x, Wide ? 86 : 146, Wide ? 19 : 14, White, maxWidth: room);
        if (Sounding)
            Bars(Wide ? x : W - 32, Wide ? 128 : 30, 20, White);
        c.Circle(W - 24, Wide ? 140 : 24, 13, new Color(1, 1, 1, 0.92f));
        if (Sounding)
        {
            c.Rect(W - 29, (Wide ? 140 : 24) - 6, 3.5f, 12, Ink);
            c.Rect(W - 22.5f, (Wide ? 140 : 24) - 6, 3.5f, 12, Ink);
        }
        else
        {
            float py = Wide ? 140 : 24;
            c.Poly(Ink, W - 28, py - 6, W - 28, py + 6, W - 18, py);
        }
    }

    private void RecordSleeve()
    {
        c.Diagonal(Hex("f2ede4"), Hex("ddd3c2"));
        float out_ = Sounding ? (Wide ? 70 : 34) : (Wide ? 34 : 18);
        float spin = Sounding && !reduceMotion ? Motion * 200 : 0;
        float s = Wide ? 140 : 118, y = (168 - s) / 2, x = Wide ? 14 : 8;
        float cx = x + s / 2 + out_, r = s * 0.48f;
        c.Circle(cx, 84, r, Hex("111111"));
        for (int index = 0; index < 6; index++)
            c.Outline(cx, 84, r - 4 - index * 7, 0.7f, Hex("2a2a2a"));
        c.Turn(spin, cx, 84);
        if (data.Cover is { } cover)
            c.Cover(cover, cx - r * 0.34f, 84 - r * 0.34f, r * 0.68f, r * 0.68f);
        else
            c.Circle(cx, 84, r * 0.34f, data.Tint);
        c.Straight();
        c.Arc(cx, 84, r - 8, 0.82f, 0.94f, 6, new Color(1, 1, 1, 0.18f));
        c.Shadow(x, y, s, s, 2, 6, new Color(0, 0, 0, 0.3f));
        CoverAt(x, y, s);
        if (!Wide)
            return;
        float tx = x + s + 80, room = W - tx - 12;
        if (room > 40)
        {
            c.Text(Bold, data.Subtitle, tx, 66, 11, Hex("6b5a44"), maxWidth: room);
            c.Text(Black, data.Title, tx, 90, 16, Hex("3a2f24"), maxWidth: room);
        }
    }

    private void Cassette()
    {
        c.Diagonal(Hex("2a2f4a"), Hex("141828"));
        float w = Wide ? 220 : 148, h = Wide ? 140 : 100, x = Wide ? 14 : 10, y = (168 - h) / 2;
        c.Round(x, y, w, h, 8, Hex("e9e4da"));
        c.Round(x + 8, y + 8, w - 16, h * 0.5f, 4, data.Tint);
        c.Text(Hand, data.Title, x + 16, y + 22, Wide ? 13 : 10, White, maxWidth: w - 32);
        c.Round(x + w * 0.22f, y + h * 0.36f, w * 0.56f, h * 0.24f, h * 0.12f, Hex("2a2a2a"));
        float spin = Sounding && !reduceMotion ? Motion * 160 : 0;
        foreach (float bx in new[] { x + w * 0.32f, x + w * 0.68f })
        {
            c.Circle(bx, y + h * 0.48f, h * 0.1f, White);
            c.Turn(spin, bx, y + h * 0.48f);
            for (int k = 0; k < 3; k++)
                c.Rect(bx - 1, y + h * 0.48f - h * 0.09f, 2, h * 0.06f, Hex("2a2a2a"));
            c.Straight();
        }
        c.Poly(Hex("c9c2b2"), x + w * 0.2f, y + h, x + w * 0.26f, y + h * 0.78f, x + w * 0.74f, y + h * 0.78f, x + w * 0.8f, y + h);
        if (!Wide)
            return;
        float tx = x + w + 14, room = W - tx - 12;
        if (Sounding)
            Bars(tx, 56, 18, Hex("ff8ab3"));
        c.Text(Bold, data.Subtitle, tx, 84, 11, new Color(1, 1, 1, 0.75f), maxWidth: room);
        c.Text(Black, data.Title, tx, 106, 14, White, maxWidth: room);
    }

    private void Player()
    {
        c.Fill(Hex("161a2c"));
        if (data.Cover is { } back)
            c.Cover(back, -1, -1, W + 2, 170, 0.5f, 0.5f, new Color(0.35f, 0.35f, 0.4f));
        float s = Wide ? 84 : 64;
        CoverAt(14, 14, s);
        float tx = Wide ? 112 : 14, ty = Wide ? 36 : 96, room = W - tx - 14;
        c.Text(Black, data.Title, Wide ? tx : 88, Wide ? ty : 34, Wide ? 16 : 13, White, maxWidth: Wide ? room : 70);
        c.Text(Bold, data.Subtitle, Wide ? tx : 88, Wide ? ty + 22 : 56, 11, new Color(1, 1, 1, 0.7f), maxWidth: Wide ? room : 70);
        float by = Wide ? 116 : 104, bw = W - 28;
        c.Round(14, by, bw, 4, 2, new Color(1, 1, 1, 0.2f));
        c.Round(14, by, bw * Mathf.Clamp(data.Progress(), 0, 1), 4, 2, White);
        float my = Wide ? 144 : 136, mid = W / 2;
        c.Text(Black, "⏮", mid - 40, my, 16, White, HorizontalAlignment.Center);
        c.Circle(mid, my, 15, White);
        if (Sounding)
        {
            c.Rect(mid - 5, my - 6, 3.5f, 12, Ink);
            c.Rect(mid + 1.5f, my - 6, 3.5f, 12, Ink);
        }
        else
            c.Poly(Ink, mid - 4, my - 7, mid - 4, my + 7, mid + 7, my);
        c.Text(Black, "⏭", mid + 40, my, 16, White, HorizontalAlignment.Center);
    }

    private void Waves()
    {
        var top = data.Tint.Lightened(0.3f);
        c.Diagonal(Hex("120c24"), data.Tint.Darkened(0.6f));
        int count = Wide ? 32 : 16;
        float step = (W - 24) / count;
        for (int index = 0; index < count; index++)
        {
            float level = !Sounding || reduceMotion ? 0.12f + 0.08f * Mathf.Abs(Mathf.Sin(index * 0.7f))
                : 0.2f + 0.8f * Mathf.Abs(Mathf.Sin(Motion * (2.2f + index % 5 * 0.6f) + index * 0.9f)) * (0.6f + 0.4f * Mathf.Sin(index * 0.4f));
            float h = 90 * level;
            c.Round(12 + index * step + 1, 104 - h, step - 2, h, (step - 2) / 2, top.Lerp(Hex("ff8ab3"), index / (float)count));
        }
        c.Text(Black, data.Title, 14, 130, Wide ? 16 : 13, White, maxWidth: W - 28);
        c.Text(Bold, data.Subtitle, 14, 150, 11, new Color(1, 1, 1, 0.7f), maxWidth: W - 28);
    }

    private void TrackList()
    {
        c.Fill(White);
        float left = 12;
        if (Wide)
        {
            CoverAt(12, 12, 144);
            left = 170;
        }
        float room = W - left - 12;
        c.Text(Black, data.Title, left, 22, 13, Ink, maxWidth: room);
        var tracks = data.Tracks.Take(Wide ? 5 : 5).ToList();
        for (int index = 0; index < tracks.Count; index++)
        {
            float y = 48 + index * 24;
            bool current = index == 0 && Sounding;
            c.Text(Black, (index + 1).ToString(culture), left, y, 10, current ? data.Tint : Hex("8a93a6"));
            c.Text(current ? Black : Bold, tracks[index], left + 18, y, 11, current ? data.Tint : Ink, maxWidth: room - 18);
            if (index < tracks.Count - 1)
                c.Rect(left + 18, y + 12, room - 18, 1, Hex("eef2f8"));
        }
        if (tracks.Count == 0)
            c.Text(Bold, data.Subtitle, left, 50, 11, Hex("5a6a8f"), maxWidth: room);
    }
}
