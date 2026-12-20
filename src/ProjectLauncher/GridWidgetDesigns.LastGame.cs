using Godot;
using ProjectLauncher.Core;

/// <summary>The twelve last game designs (2026-12-20).</summary>
internal sealed partial class GridWidgetDesigns
{
    private void LastGame()
    {
        if (data.Title.Length == 0)
        {
            Empty("▶", T("Todavía no hay partidas", "No sessions yet"));
            return;
        }
        switch (look.Style)
        {
            case 1: GameBox(); break;
            case 2: GameDisc(); break;
            case 3: GameSheet(); break;
            case 4: RecentGames(); break;
            case 5: Memory(); break;
            case 6: TitleScreen(); break;
            case 7: GameIcon(); break;
            case 8: Cartridge(); break;
            case 9: TradingCard(); break;
            case 10: Streak(); break;
            case 11: JewelGame(); break;
            default: Poster(); break;
        }
    }

    private string Facts => string.Join(" · ", new[] { data.Platform, Duration(data.LastSession) }.Where(part => part.Length > 0));

    private void Poster()
    {
        Backdrop(Wide_);
        Shade(0.35f, 0.8f);
        Pill(Black, Upper(Ago(data.LastPlayed)), 12, 20, 10, Ink, new Color(1, 1, 1, 0.92f), spacing: 0.06f);
        float x = 14, room = W - 28;
        TitleOrLogo(x, Wide ? 128 : 124, Wide ? room * 0.6f : room, Wide ? 22 : 17, White, Wide ? 54 : 40);
        c.Text(Bold, Facts, x, 148, 11, new Color(1, 1, 1, 0.85f), maxWidth: room);
        if (Wide)
            Pill(Black, T("▶ Continuar", "▶ Continue"), W - 14, 140, 12, Ink, White, 12, 6, HorizontalAlignment.Right);
    }

    private void DrawBox(float x, float y, float h)
    {
        var front = data.Cover ?? Wide_;
        if (front is null)
            return;
        var size = front.GetSize();
        float w = Mathf.Min(h * size.X / size.Y, h * 0.86f), spine = h * 0.11f;
        c.Shadow(x + spine, y + 4, w, h, 4, 8, new Color(0, 0, 0, 0.35f));
        // The spine: a narrow band on the left, darker, as the box is seen turned a little.
        if (data.Spine is { } side)
            c.Cover(side, x, y + 3, spine, h - 6, 0.5f, 0.5f, new Color(0.72f, 0.72f, 0.72f));
        else
            c.Cover(front, x, y + 3, spine, h - 6, 0, 0.5f, new Color(0.45f, 0.45f, 0.45f));
        c.Cover(front, x + spine, y, w, h, 0.5f, 0.5f);
        c.Vertical(new Color(1, 1, 1, 0.18f), new Color(1, 1, 1, 0), x + spine, y, w, h * 0.35f);
    }

    private void GameBox()
    {
        c.Diagonal(data.Tint.Lightened(0.35f), data.Tint.Darkened(0.2f));
        if (data.Cover is null && Wide_ is null)
        {
            Poster();
            return;
        }
        if (!Wide)
        {
            DrawBox(30, 14, 140);
            return;
        }
        DrawBox(22, 14, 140);
        float x = 160, room = W - x - 16;
        c.Text(Black, Upper(Ago(data.LastPlayed)), x, 42, 10, new Color(1, 1, 1, 0.8f), maxWidth: room, spacing: 0.08f);
        c.Text(Black, data.Title, x, 70, 20, White, maxWidth: room);
        c.Text(Bold, Facts, x, 94, 12, new Color(1, 1, 1, 0.8f), maxWidth: room);
        Pill(Black, T("▶ Continuar", "▶ Continue"), x, 128, 12, Ink, White, 12, 6);
    }

    private void GameDisc()
    {
        c.Diagonal(Hex("1d2236"), Hex("0d1020"));
        float spin = selected && !reduceMotion ? Motion * 40 : 0;
        void Disc(float cx, float cy, float r)
        {
            c.Shadow(cx - r, cy - r + 3, r * 2, r * 2, r, 8, new Color(0, 0, 0, 0.4f));
            if (data.Disc is { } disc)
            {
                c.Turn(spin, cx, cy);
                Contain(disc, cx - r, cy - r, r * 2, r * 2);
                c.Straight();
                return;
            }
            c.Circle(cx, cy, r, Hex("d9dee8"));
            for (int ring = 0; ring < 4; ring++)
                c.Outline(cx, cy, r - 6 - ring * 5, 0.8f, new Color(1, 1, 1, 0.5f));
            c.Circle(cx, cy, r * 0.62f, data.Tint);
            c.Turn(spin, cx, cy);
            if (Wide_ is { } art)
                c.Cover(art, cx - r * 0.44f, cy - r * 0.44f, r * 0.88f, r * 0.88f, 0.5f, 0.4f);
            c.Straight();
            c.Arc(cx, cy, r - 10, 0.82f, 0.95f, 6, new Color(1, 1, 1, 0.35f));
            c.Circle(cx, cy, r * 0.16f, Hex("1d2236"));
            c.Outline(cx, cy, r * 0.16f, 2, Hex("c9ced8"));
        }
        if (!Wide)
        {
            if (data.Cover is { } cover)
                c.Cover(cover, 12, 18, 96, 132, 0.5f, 0.5f, new Color(0.7f, 0.7f, 0.7f));
            Disc(104, 84, 58);
            return;
        }
        if (data.Cover is { } box)
            c.Cover(box, 14, 18, 96, 132, 0.5f, 0.5f);
        Disc(124, 84, 60);
        float x = 200, room = W - x - 14;
        c.Text(Black, Upper(data.Platform.Length > 0 ? data.Platform : Ago(data.LastPlayed)), x, 52, 10, Hex("8fa0c8"), maxWidth: room, spacing: 0.1f);
        c.Text(Black, data.Title, x, 80, 19, White, maxWidth: room);
        c.Text(Bold, Ago(data.LastPlayed), x, 104, 12, new Color(1, 1, 1, 0.7f), maxWidth: room);
    }

    private void GameSheet()
    {
        c.Fill(Hex("f4f6fb"));
        float left = Wide ? 132 : 0;
        if (Wide)
        {
            if (Wide_ is { } art)
                c.Cover(art, -1, -1, 122, 170, 0.4f, 0.4f);
            else
                c.Rect(-1, -1, 122, 170, data.Tint);
        }
        float x = left + 14, room = W - x - 12;
        c.Text(Black, data.Title, x, 24, 15, Ink, maxWidth: room);
        Pill(Black, Upper(StatusName), x, 46, 9, White, data.Status switch
        {
            GameStatus.Completed => Hex("2fa36b"), GameStatus.Playing => Hex("2f7bff"), GameStatus.Abandoned => Hex("8a93a6"), _ => Hex("e0a030")
        }, 7, 3, spacing: 0.08f);
        (string Label, string Value)[] rows =
        [
            (T("Total", "Total"), Hours(data.Total)),
            (T("Partidas", "Sessions"), data.Sessions.ToString(culture)),
            (T("Última", "Last"), Duration(data.LastSession) is { Length: > 0 } last ? last : "—")
        ];
        // A single cell only has room for two figures.
        if (!Wide)
            rows = rows[..2];
        float column = room / rows.Length;
        for (int index = 0; index < rows.Length; index++)
        {
            c.Text(Black, rows[index].Value, x + index * column, 86, 17, Ink, maxWidth: column - 4);
            c.Text(Bold, Upper(rows[index].Label), x + index * column, 106, 8, Hex("5a6a8f"), maxWidth: column - 4, spacing: 0.08f);
        }
        Stars(x, 136, 13, data.Rating, Hex("ffb02e"), Hex("d5dbe6"));
        if (data.Favorite)
            c.Text(Black, "♥", W - 18, 136, 16, Hex("ff5c8a"), HorizontalAlignment.Right);
    }

    private void RecentGames()
    {
        c.Diagonal(Hex("2a2f4a"), Hex("141828"));
        var games = data.Recent.Take(3).ToList();
        if (games.Count == 0)
            games.Add((data.Title, Wide_));
        if (!Wide)
        {
            float[] angles = [-12, 0, 12];
            for (int index = games.Count - 1; index >= 0; index--)
            {
                float x = 54 + (index - 1) * 26 + (games.Count < 3 ? 13 : 0);
                c.Turn(angles[index], x + 30, 110);
                c.Shadow(x, 28, 60, 84, 6, 6, new Color(0, 0, 0, 0.4f));
                if (games[index].Picture is { } picture)
                    c.Cover(picture, x, 28, 60, 84, 0.5f, 0.4f);
                else
                    c.Round(x, 28, 60, 84, 6, data.Tint);
                c.Straight();
            }
            c.Text(Black, games[0].Title, 84, 140, 13, White, HorizontalAlignment.Center, 150);
            return;
        }
        float card = (W - 24 - 16) / 3;
        for (int index = 0; index < games.Count; index++)
        {
            float x = 12 + index * (card + 8);
            if (games[index].Picture is { } picture)
                c.Cover(picture, x, 14, card, 112, 0.5f, 0.35f, index == 0 ? White : new Color(0.65f, 0.65f, 0.65f));
            else
                c.Round(x, 14, card, 112, 8, data.Tint);
            c.Text(index == 0 ? Black : Bold, games[index].Title, x, 142, index == 0 ? 12 : 11, index == 0 ? White : new Color(1, 1, 1, 0.65f), maxWidth: card);
        }
        c.Round(12, 128, card, 3, 1.5f, Hex("7c6cf0"));
    }

    private void Memory()
    {
        c.Fill(Hex("e9e2d4"));
        var shot = data.Screenshot ?? Wide_;
        void Photo(float x, float y, float w, float h, float turn, string caption)
        {
            c.Turn(turn, x + w / 2, y + h / 2);
            c.Shadow(x, y, w, h, 2, 8, new Color(0, 0, 0, 0.3f));
            c.Rect(x, y, w, h, White);
            float inner = w - 12;
            if (shot is not null)
                c.Cover(shot, x + 6, y + 6, inner, h - 40, 0.5f, 0.4f);
            else
                c.Rect(x + 6, y + 6, inner, h - 40, data.Tint);
            c.Text(Hand, caption, x + w / 2, y + h - 17, 13, Hex("2b2b45"), HorizontalAlignment.Center, inner);
            c.Straight();
        }
        if (!Wide)
        {
            Photo(18, 10, 132, 148, -4, data.Title);
            return;
        }
        Photo(16, 8, 150, 152, -5, data.Title);
        float x = 190, room = W - x - 14;
        c.Text(Hand, T("La última vez…", "Last time…"), x, 54, 18, Hex("2b2b45"), maxWidth: room);
        c.Text(Hand, Ago(data.LastPlayed), x, 84, 22, Hex("c62a3a"), maxWidth: room);
        c.Text(Hand, Duration(data.LastSession), x, 112, 16, Hex("2b2b45"), maxWidth: room);
    }

    private void TitleScreen()
    {
        Backdrop(Wide_);
        c.Fill(new Color(0, 0, 0, 0.45f));
        float blink = reduceMotion ? 1 : 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Motion * 1.6f));
        if (data.Logo is { } logo)
            Contain(logo, W * 0.12f, 30, W * 0.76f, 80);
        else
            c.Text(Black, data.Title, W / 2, 70, Wide ? 26 : 19, White, HorizontalAlignment.Center, W - 24,
                shadow: new Color(0, 0, 0, 0.6f), shadowOffset: new Vector2(0, 2));
        c.Text(Black, Upper(T("Pulsa para continuar", "Press to continue")), W / 2, 136, Wide ? 12 : 10, new Color(1, 1, 1, blink),
            HorizontalAlignment.Center, W - 20, 0.14f);
    }

    private void GameIcon()
    {
        c.Diagonal(data.Tint.Lightened(0.25f), data.Tint.Darkened(0.15f));
        var icon = data.Icon ?? data.Cover ?? Wide_;
        if (!Wide)
        {
            c.Shadow(42, 30, 84, 84, 20, 10, new Color(0, 0, 0, 0.25f));
            if (icon is not null)
                Contain(icon, 42, 28, 84, 84);
            c.Text(Black, data.Title, 84, 140, 12, White, HorizontalAlignment.Center, 150);
            return;
        }
        if (icon is not null)
            Contain(icon, 26, 28, 112, 112);
        float x = 160, room = W - x - 16;
        c.Text(Black, data.Title, x, 74, 20, White, maxWidth: room);
        c.Text(Bold, Ago(data.LastPlayed), x, 98, 12, new Color(1, 1, 1, 0.8f), maxWidth: room);
    }

    private void Cartridge()
    {
        if (!data.Cartridge && data.Cover is not null)
        {
            GameBox();
            return;
        }
        c.Diagonal(Hex("e9ecf2"), Hex("c9d0dc"));
        void Cart(float x, float y, float w, float h)
        {
            c.Shadow(x, y, w, h, 8, 8, new Color(0, 0, 0, 0.3f));
            c.Poly(Hex("6b6f7a"), x, y + 8, x + 8, y, x + w - 8, y, x + w, y + 8, x + w, y + h - 10, x + w - 8, y + h, x + 8, y + h, x, y + h - 10);
            for (int index = 0; index < 5; index++)
                c.Rect(x + 10 + index * 6, y + 6, 3, 10, Hex("4b4f5a"));
            float lx = x + 10, ly = y + 22, lw = w - 20, lh = h - 46;
            c.Round(lx - 2, ly - 2, lw + 4, lh + 4, 4, Hex("4b4f5a"));
            if (Wide_ is { } art)
                c.Cover(art, lx, ly, lw, lh, 0.5f, 0.35f);
            else
                c.Rect(lx, ly, lw, lh, data.Tint);
            c.Rect(lx, ly + lh - 18, lw, 18, new Color(0, 0, 0, 0.55f));
            c.Text(Black, data.Title, lx + 6, ly + lh - 9, 10, White, maxWidth: lw - 12);
            c.Poly(Hex("4b4f5a"), x + w / 2 - 8, y + h - 12, x + w / 2 + 8, y + h - 12, x + w / 2, y + h - 4);
        }
        if (!Wide)
        {
            Cart(24, 12, 120, 144);
            return;
        }
        Cart(20, 12, 120, 144);
        float x = 160, room = W - x - 16;
        c.Text(Black, Upper(data.Platform), x, 52, 10, Hex("5a6a8f"), maxWidth: room, spacing: 0.1f);
        c.Text(Black, data.Title, x, 80, 19, Ink, maxWidth: room);
        c.Text(Bold, Ago(data.LastPlayed), x, 104, 12, Hex("5a6a8f"), maxWidth: room);
    }

    private void TradingCard()
    {
        bool gold = data.Favorite || data.Status == GameStatus.Completed;
        Color rim = gold ? Hex("e8b84a") : Hex("9aa3b5");
        c.Diagonal(Hex("1d2236"), Hex("2e3658"));
        void Card(float x, float y, float w, float h)
        {
            c.Shadow(x, y, w, h, 8, 8, new Color(0, 0, 0, 0.4f));
            c.Round(x, y, w, h, 8, rim);
            c.Round(x + 4, y + 4, w - 8, h - 8, 6, Hex("f7f2e6"));
            c.Text(Black, data.Title, x + 10, y + 16, 10, Ink, maxWidth: w - 44);
            c.Text(Black, $"#{Math.Max(1, data.Rank):000}", x + w - 10, y + 16, 9, Hex("8a6a2a"), HorizontalAlignment.Right);
            float ax = x + 9, ay = y + 26, aw = w - 18, ah = h * 0.48f;
            if (Wide_ is { } art)
                c.Cover(art, ax, ay, aw, ah, 0.5f, 0.35f);
            else
                c.Rect(ax, ay, aw, ah, data.Tint);
            float sy = ay + ah + 12;
            Stars(x + 10, sy, 9, data.Rating, Hex("e8a020"), Hex("d5cfc0"));
            c.Text(Bold, $"{T("Horas", "Hours")} {Hours(data.Total)} · {T("Partidas", "Sessions")} {data.Sessions}", x + 10, sy + 16, 8.5f, Hex("3a3a4a"), maxWidth: w - 20);
            if (gold && !reduceMotion)
            {
                float sweep = Mathf.PosMod(Motion * 40, w * 3) - w;
                c.Poly(new Color(1, 1, 1, 0.16f), x + sweep, y, x + sweep + 18, y, x + sweep - 20, y + h, x + sweep - 38, y + h);
            }
        }
        if (!Wide)
        {
            Card(28, 8, 112, 152);
            return;
        }
        Card(24, 8, 112, 152);
        float tx = 158, room = W - tx - 16;
        c.Text(Black, Upper(gold ? T("Carta dorada", "Gold card") : T("Carta de tu colección", "Collection card")), tx, 52, 10, rim, maxWidth: room, spacing: 0.1f);
        c.Text(Black, data.Title, tx, 80, 19, White, maxWidth: room);
        c.Text(Bold, $"{StatusName} · {Ago(data.LastPlayed)}", tx, 104, 12, new Color(1, 1, 1, 0.75f), maxWidth: room);
    }

    private void Streak()
    {
        Backdrop(Wide_);
        c.Vertical(new Color(0, 0, 0, 0.1f), new Color(0, 0, 0, 0.85f), -1, 40, W + 2, 130);
        string[] days = Spanish ? ["L", "M", "X", "J", "V", "S", "D"] : ["M", "T", "W", "T", "F", "S", "S"];
        int today = ((int)now.DayOfWeek + 6) % 7;
        float max = Math.Max(0.5f, data.Week.Max());
        int played = data.Week.Count(hours => hours > 0);
        c.Text(Black, data.Title, 14, Wide ? 30 : 24, Wide ? 17 : 13, White, maxWidth: W - 28,
            shadow: new Color(0, 0, 0, 0.6f), shadowOffset: new Vector2(0, 1));
        float step = (W - 28) / 7;
        for (int index = 0; index < 7; index++)
        {
            float x = 14 + index * step + step / 2;
            bool on = data.Week[index] > 0;
            if (Wide)
            {
                float h = on ? 8 + 44 * data.Week[index] / max : 3;
                c.Round(x - 7, 124 - h, 14, h, 4, on ? Hex("ffb02e") : new Color(1, 1, 1, 0.25f));
            }
            else
            {
                c.Circle(x, 112, 8, on ? Hex("ffb02e") : new Color(1, 1, 1, 0.2f));
                if (on)
                    c.Text(Black, "✓", x, 112, 9, Ink, HorizontalAlignment.Center);
            }
            c.Text(Black, days[index], x, Wide ? 140 : 132, 9, index == today ? White : new Color(1, 1, 1, 0.6f), HorizontalAlignment.Center);
        }
        c.Text(Black, T($"{played} de 7 días esta semana", $"{played} of 7 days this week"), 14, 156, 10, new Color(1, 1, 1, 0.85f), maxWidth: W - 28);
    }

    private void JewelGame()
    {
        c.Diagonal(Hex("f3ebff"), Hex("d4c0fb"));
        float bob = reduceMotion ? 0 : Mathf.Sin(Motion * 2.85f) * 2;
        var plum = Hex("3b2470");
        if (!Wide)
        {
            if (Wide_ is { } art)
                c.Cover(art, 10, 10, 148, 90, 0.5f, 0.35f);
            if (GridClockCharacterArt.Texture(GridClockCharacterArt.Face) is { } face)
                c.Picture(face, 84, 78 + bob, 80);
            c.Text(Black, data.Title, 14, 116, 12, plum, maxWidth: 80);
            Pill(Black, T("¿Seguimos?", "Shall we?"), 14, 142, 10, White, plum, 8, 3);
            return;
        }
        if (Wide_ is { } wide)
        {
            c.Round(W - 124, 18, 112, 132, 14, White);
            c.Cover(wide, W - 120, 22, 104, 124, 0.5f, 0.35f);
        }
        if (GridClockCharacterArt.Texture(GridClockCharacterArt.Chibi) is { } chibi)
            c.Picture(chibi, -10, -2 + bob, h: 160);
        float x = 146, room = W - 124 - x - 8;
        Pill(Black, T("¿Seguimos?", "Shall we?"), x, 40, 11, White, plum, 9, 4, maxWidth: room + 30);
        c.Text(Black, data.Title, x, 84, 15, plum, maxWidth: room);
        c.Text(Bold, Ago(data.LastPlayed), x, 106, 11, new Color(plum, 0.75f), maxWidth: room);
    }
}
