using Godot;
using ProjectLauncher.Core;

internal sealed partial class GridAnalogFace
{
    private static readonly string[] GameBoyFrames = ["bdb7c1", "bdc1cb", "8caaa9", "673faf", "594e83"];
    public static string GameBoyFrame(int design) => GameBoyFrames[design];
    private static readonly (string Background, string Ink, string Accent)[] PixelPalettes =
    [
        ("24254a", "fff0bc", "e95576"), ("2b2350", "e3dbf3", "8cdca8"), ("17283c", "b3ecf8", "f3c360"),
        ("2d2039", "ffefa6", "f487b2")
    ];
    private static readonly (string Background, string Ink, string Accent)[] GameBoyDisplays =
    [
        ("a6b34f", "263d24", "485f27"), ("c0c4b7", "31352e", "606757"), ("66bdaf", "113d47", "256a69"),
        ("b4cc7d", "294b38", "784795"), ("abc3d9", "283459", "673e77")
    ];
    private static readonly int[] BitGlyphs = [0x7b6f, 0x2c97, 0x73e7, 0x73cf, 0x5bc9, 0x79cf, 0x79ef, 0x7249, 0x7bef, 0x7bcf];

    private void DrawPixel(Dial dial, float animation)
    {
        bool gameBoy = options.Style == GridAnalogStyle.GameBoy;
        bool square = !gameBoy && options.Choice("shape", 0, 1) == 1;
        bool persistence = options.Toggle("ghost", false) && !reduceMotion;
        int design = options.Choice("design", 0, 4);
        int palette = options.Choice("palette", 0, 4);
        var colours = gameBoy ? GameBoyDisplays[design] : PixelPalettes[Math.Min(palette, PixelPalettes.Length - 1)];
        Color background = new(colours.Background);
        Color ink = new(colours.Ink);
        Color accent = new(colours.Accent);
        if (!gameBoy && palette == 4)
        {
            background = Colour("face", "20204a");
            ink = Colour("hand", "f8dec1");
            accent = Colour("accent", "ee6580");
        }
        if (gameBoy)
        {
            if (design == 4 && options.Toggle("rim"))
                dial.PixelScale = 0.73f;
            int contrast = options.Choice("contrast", 2, 4);
            ink = contrast < 2 ? ink.Lerp(background, (2 - contrast) * 0.23f) : ink.Darkened((contrast - 2) * 0.21f);
            accent = accent.Lerp(ink, contrast * 0.1f);
            if (options.Toggle("rim"))
                dial.GameBoyCase(design, Colour("frame", GameBoyFrame(design)), background);
            else
                dial.Face.DrawRect(dial.Area, background);
        }
        else
        {
            dial.Face.DrawRect(dial.Area, background.Darkened(0.52f));
            if (square)
            {
                dial.BitRect(new Vector2I(-26, -26), new Vector2I(53, 53), accent.Darkened(0.43f));
                dial.BitRect(new Vector2I(-24, -24), new Vector2I(49, 49), background);
            }
            else
            {
                dial.BitDisc(Vector2I.Zero, 27, accent.Darkened(0.43f));
                dial.BitDisc(Vector2I.Zero, 25, background);
            }
        }
        DrawBitScale(dial, ink, accent, animation, persistence);
        if (gameBoy && options.Toggle("grid"))
            dial.PixelGrid(ink);
        if (!gameBoy && options.Toggle("crt", false))
        {
            dial.Screen(true, 0);
            dial.Arc(0.92f, -0.20f, 0.39f, new Color(Colors.White, 0.14f), 0.019f);
        }
    }

    private void DrawBitScale(Dial dial, Color ink, Color accent, float motion, bool persistence)
    {
        for (int index = 0; index < 12; index++)
        {
            var direction = Direction(index / 12f);
            var hour = Dial.BitPosition(direction * 0.68f);
            dial.BitLabel(Arabic[index], hour, ink);
            dial.BitRect(Dial.BitPosition(direction * 0.91f), Vector2I.One, accent);
        }
        dial.BitHand((_time.Hour + _time.Minute / 60f) / 12, 0.42f, 2, ink);
        dial.BitHand((_time.Minute + Seconds / 60f) / 60, 0.62f, 1, ink);
        if (options.ShowSecondHand)
        {
            if (persistence)
            {
                float amount = 1 - motion % 1;
                dial.BitHand((Seconds - 1) / 60, 0.76f, 0, new Color(accent, amount * 0.41f));
                dial.BitHand((Seconds - 2) / 60, 0.76f, 0, new Color(accent, amount * 0.14f));
            }
            dial.BitHand(Seconds / 60, 0.76f, 0, accent);
        }
        dial.BitRect(new Vector2I(-1, -1), new Vector2I(3, 3), ink);
    }

    private sealed partial class Dial
    {
        public float PixelScale { get; set; } = 1;
        private float Pixel => Radius * PixelScale / 28;
        public static Vector2I BitPosition(Vector2 at) => new(Mathf.RoundToInt(at.X * 28), Mathf.RoundToInt(at.Y * 28));

        public void BitRect(Vector2I at, Vector2I size, Color ink)
        {
            Vector2 origin = Center + new Vector2(at.X - 0.5f, at.Y - 0.5f) * Pixel;
            var end = origin + new Vector2(size.X, size.Y) * Pixel;
            // Round edges independently so adjacent cells share a pixel boundary.
            Face.DrawRect(new Rect2(origin.Round(), end.Round() - origin.Round()), ink);
        }

        public void BitDisc(Vector2I at, int radius, Color ink)
        {
            for (int y = -radius; y <= radius; y++)
            {
                int width = (int)Mathf.Sqrt(radius * radius - y * y);
                BitRect(at + new Vector2I(-width, y), new Vector2I(width * 2 + 1, 1), ink);
            }
        }

        public void BitHand(float turn, float length, int extra, Color ink)
        {
            var radial = Direction(turn);
            var start = BitPosition(-radial * 0.097f);
            var end = BitPosition(radial * length);
            int steps = Mathf.Max(Mathf.Abs(end.X - start.X), Mathf.Abs(end.Y - start.Y));
            for (int step = 0; step <= steps; step++)
            {
                var point = ((Vector2)start).Lerp(end, (float)step / Math.Max(1, steps));
                BitRect(new Vector2I(Mathf.RoundToInt(point.X) - extra / 2, Mathf.RoundToInt(point.Y) - extra / 2),
                    new Vector2I(1 + extra, 1 + extra), ink);
            }
        }

        public void BitLabel(string label, Vector2I at, Color ink)
        {
            at -= new Vector2I((label.Length * 4 - 1) / 2, 2);
            foreach (char digit in label)
            {
                int glyph = BitGlyphs[digit - '0'];
                for (int y = 0; y < 5; y++)
                    for (int x = 0; x < 3; x++)
                        if ((glyph & (1 << (14 - y * 3 - x))) != 0)
                            BitRect(at + new Vector2I(x, y), Vector2I.One, ink);
                at.X += 4;
            }
        }

        public void PixelGrid(Color ink)
        {
            if (Pixel < 2)
                return;
            for (int index = -25; index <= 25; index++)
            {
                float offset = (index + 0.5f) * Pixel;
                var start = new Vector2(offset, -26.5f * Pixel);
                var end = new Vector2(offset, 26.5f * Pixel);
                Face.DrawLine(Center + start, Center + end, new Color(ink, 0.105f), 1);
                Face.DrawLine(Center + new Vector2(start.Y, start.X), Center + new Vector2(end.Y, end.X), new Color(ink, 0.105f), 1);
            }
        }

        public void GameBoyCase(int design, Color shell, Color screen)
        {
            bool advance = design == 4;
            Face.DrawRect(Area, advance ? shell.Darkened(0.52f) : shell);
            if (advance)
            {
                var chassis = GridKit.Box(shell, Mathf.RoundToInt(Radius * 0.31f), 2, shell.Lightened(0.23f), 0, 0);
                Face.DrawStyleBox(chassis, new Rect2(Point(new Vector2(-1.055f, -0.77f)), new Vector2(2.11f, 1.54f) * Radius));
            }
            var bezel = advance ? new Vector2(0.78f, 0.735f) : new Vector2(0.99f, 0.98f);
            Face.DrawRect(new Rect2(Point(-bezel), bezel * 2 * Radius), shell.Darkened(0.62f));
            BitRect(new Vector2I(-26, -26), new Vector2I(53, 53), screen);
            if (design == 2)
            {
                for (int spread = 24; spread >= 12; spread -= 3)
                    BitDisc(Vector2I.Zero, spread, new Color(new Color("bcffff"), 0.082f));
            }
            Circle(new Vector2(advance ? -0.87f : -0.965f, advance ? -0.45f : -0.77f), 0.028f, new Color(design < 3 ? "af3454" : "93f1a7"));
            if (advance)
            {
                var pad = new Vector2(-0.89f, 0.04f);
                Line(pad - new Vector2(0, 0.115f), pad + new Vector2(0, 0.115f), shell.Darkened(0.49f), 0.056f);
                Line(pad - new Vector2(0.11f, 0), pad + new Vector2(0.11f, 0), shell.Darkened(0.49f), 0.056f);
                Circle(new Vector2(0.96f, -0.05f), 0.056f, shell.Lightened(0.40f));
                Circle(new Vector2(0.85f, 0.11f), 0.056f, shell.Lightened(0.40f));
            }
            else
            {
                Line(new Vector2(-0.71f, -0.99f), new Vector2(0.68f, -0.99f), shell.Darkened(0.31f), 0.018f);
                Line(new Vector2(-0.64f, 1.01f), new Vector2(-0.42f, 1.01f), shell.Darkened(0.19f), 0.033f);
                Line(new Vector2(0.55f, 1.00f), new Vector2(0.72f, 0.96f), shell.Darkened(0.31f), 0.040f);
            }
        }
    }
}
