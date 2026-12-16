using Godot;
using ProjectLauncher.Core;

internal sealed partial class GridAnalogFace
{
    private static readonly Color[] SkyTop = [new("45355f"), new("308bd0"), new("342656"), new("080d2b")];
    private static readonly Color[] SkyHorizon = [new("f7ac81"), new("9fddf4"), new("f17b59"), new("253463")];

    private void DrawSky(Dial dial, float motion)
    {
        var (phase, previous, blend) = options.Sky(_time, options.Toggle("transition") && !reduceMotion);
        Color top = SkyTop[previous].Lerp(SkyTop[phase], blend);
        Color horizon = SkyHorizon[previous].Lerp(SkyHorizon[phase], blend);
        float night = Mathf.Lerp(previous == 3 ? 1 : 0, phase == 3 ? 1 : 0, blend);
        int art = options.Choice("art", 1, 2);
        dial.Sky(top, horizon, night, art, options.Toggle("sunmoon"), motion, phase);
        Color ink = new("fff8e7");
        if (art == 2)
        {
            DrawBitScale(dial, ink, ink, 0, false);
            return;
        }
        dial.Scale(ink);
        DrawHands(dial, ink, new Color("ffdf95"), 0.038f, 0, false, false);
    }

    private sealed partial class Dial
    {
        public void Gear(Vector2 at, float size, int teeth, float rotation, Color metal)
        {
            var points = new Vector2[teeth * 4];
            for (int index = 0; index < points.Length; index++)
            {
                float lead = (index / 4 + (index % 4) * 0.24f) / teeth;
                float radius = index % 4 is 1 or 2 ? size : size * 0.82f;
                points[index] = at + Direction(lead + rotation / Mathf.Tau) * radius;
            }
            Polygon(metal.Darkened(0.18f), points);
            Circle(at, size * 0.76f, metal);
            Circle(at, size * 0.60f, metal.Darkened(0.56f));
            for (int index = 0; index < 5; index++)
            {
                var reach = Direction(index / 5f + rotation / Mathf.Tau) * size * 0.63f;
                Line(at, at + reach, metal.Lightened(0.16f), size * 0.139f);
            }
            Circle(at, size * 0.22f, metal.Lightened(0.39f));
            Circle(at, size * 0.097f, metal.Darkened(0.57f));
        }

        public void Mechanism(Color metal, float time)
        {
            var bearing = new Color("322a23");
            Line(new Vector2(-0.53f, -0.55f), new Vector2(0.57f, 0.53f), bearing.Lightened(0.18f), 0.13f);
            Line(new Vector2(-0.60f, 0.37f), new Vector2(0.45f, -0.53f), bearing, 0.16f);
            Gear(new Vector2(-0.32f, 0.26f), 0.41f, 18, time * 0.43f, metal);
            Gear(new Vector2(0.35f, 0.32f), 0.29f, 12, -time * 0.645f + 0.11f, metal.Lightened(0.12f));
            Gear(new Vector2(0.30f, -0.30f), 0.36f, 17, time * 0.456f + 0.26f, metal.Darkened(0.23f));
            Gear(new Vector2(-0.27f, -0.46f), 0.25f, 11, -time * 0.705f, metal);
            Rivet(new Vector2(-0.56f, -0.61f), metal);
            Rivet(new Vector2(0.54f, 0.57f), metal);
        }

        public void Rivet(Vector2 at, Color metal)
        {
            Circle(at, 0.047f, metal.Darkened(0.32f));
            Circle(at - new Vector2(0.008f, 0.010f), 0.031f, metal.Lightened(0.43f));
            Line(at - new Vector2(0.016f, -0.009f), at + new Vector2(0.016f, -0.009f), metal.Darkened(0.64f), 0.009f);
        }

        public void Patina(Color stain, int level)
        {
            for (int index = 0; index < 36 + level * 18; index++)
            {
                var p = Grain(index, 0.81f);
                Circle(p, (0.008f + Noise(index, 31) * 0.026f) * (1 + level * 0.3f), new Color(stain, 0.07f + level * 0.04f));
            }
            Arc(0.81f, 0.20f, 0.56f, new Color(stain, 0.16f + level * 0.045f), 0.030f);
        }

        public void Steam(float time)
        {
            for (int index = 0; index < 12; index++)
            {
                float up = (time * 0.42f + index / 12f) % 1;
                float x = 0.41f + Mathf.Sin(up * 8 + index * 0.6f) * up * 0.13f;
                Circle(new Vector2(x, 0.22f - up * 0.71f), 0.034f + up * 0.091f, new Color(Colors.White, (1 - up) * 0.14f));
            }
        }

        public void Screen(bool scanlines, float flicker)
        {
            if (scanlines)
            {
                for (int index = -19; index <= 19; index++)
                {
                    float y = index / 21f;
                    float span = Mathf.Sqrt(0.89f - y * y);
                    Line(new Vector2(-span, y), new Vector2(span, y), new Color(0, 0, 0, 0.21f), 0.012f);
                }
            }
            if (flicker > 0)
            {
                float intensity = 0.045f + Mathf.Sin(flicker * 27) * 0.036f;
                Circle(Vector2.Zero, 0.94f, new Color(0, 0, 0, intensity));
            }
        }

        public void Stars(float radius, float time, float opacity)
        {
            for (int index = 0; index < 53; index++)
            {
                var at = Grain(index + 66, radius);
                float alpha = (0.33f + Mathf.Sin(index * 2.24f + time * 1.8f) * 0.22f + Noise(index, 11) * 0.21f) * opacity;
                Circle(at, 0.006f + Noise(index, 47) * 0.010f, new Color(new Color("c5daff"), alpha));
            }
        }

        public void Constellations(Color ink)
        {
            Vector2[] north = [new(-0.59f, -0.18f), new(-0.45f, -0.34f), new(-0.29f, -0.27f), new(-0.06f, -0.48f), new(0.19f, -0.36f)];
            Vector2[] south = [new(0.12f, 0.12f), new(0.31f, 0.20f), new(0.51f, 0.04f), new(0.47f, -0.18f)];
            Trace(north);
            Trace(south);
            void Trace(Vector2[] points)
            {
                for (int index = 0; index < points.Length; index++)
                {
                    if (index > 0)
                        Line(points[index - 1], points[index], new Color(ink, 0.42f), 0.010f);
                    Circle(points[index], 0.020f, ink);
                }
            }
        }

        public void Moon(Vector2 at, float size, float phase, Color shade)
        {
            Circle(at, size, shade);
            float edge = Mathf.Cos(phase * Mathf.Tau);
            float side = phase < 0.5f ? 1 : -1;
            const int slices = 24;
            if (edge < 0.9999f)
            {
                var light = new Vector2[(slices - 1) * 2 + 2];
                light[0] = at - new Vector2(0, size);
                light[slices] = at + new Vector2(0, size);
                for (int slice = 1; slice < slices; slice++)
                {
                    float y = -1 + 2f * slice / slices;
                    float x = side * Mathf.Sqrt(1 - y * y);
                    light[slice] = at + new Vector2(x, y) * size;
                    light[slices * 2 - slice] = at + new Vector2(x * edge, y) * size;
                }
                Polygon(new Color("f2ddb1"), light);
            }
        }

        public void Hologram(Color primary, Color accent, float time)
        {
            Arc(0.96f, 0, 1, new Color(primary, 0.29f), 0.022f);
            Arc(0.87f, 0, 1, new Color(accent, 0.38f), 0.017f);
            Arc(0.55f, 0, 1, new Color(primary, 0.19f), 0.010f);
            for (int index = 0; index < 4; index++)
            {
                float offset = index * 0.25f;
                Arc(0.95f, offset + time * 0.037f, 0.12f, primary, 0.023f);
                Arc(0.81f, offset - time * 0.029f, 0.058f, accent, 0.018f);
            }
            Scale(new Color(primary, 0.70f), minutes: true);
            for (int index = 0; index < 10; index++)
            {
                var at = Grain(370 + index, 0.71f);
                var fill = new Color(accent, 0.22f + 0.22f * Mathf.Abs(Mathf.Sin(time + index)));
                Face.DrawRect(new Rect2(Point(at), new Vector2(0.042f, 0.011f) * Radius), fill);
            }
        }

        public void Sky(Color top, Color horizon, float night, int art, bool luminaries, float motion, int phase)
        {
            int layers = art == 0 ? 32 : art == 1 ? 6 : 12;
            float height = Area.Size.Y / layers;
            for (int index = 0; index < layers; index++)
                Face.DrawRect(new Rect2(Area.Position + new Vector2(0, index * height), new Vector2(Area.Size.X, height + 0.3f)),
                    top.Lerp(horizon, (float)index / layers));
            if (night > 0)
            {
                if (art == 2)
                {
                    for (int index = 0; index < 23; index++)
                        BitRect(BitPosition(Grain(index + 77, 0.96f)), new Vector2I(1, 1), new Color(Colors.White, night * 0.75f));
                }
                else
                    Stars(0.96f, motion * 0.27f, night);
            }
            if (luminaries)
            {
                var at = new Vector2(-0.38f, phase is 0 or 2 ? 0.39f : -0.38f);
                Color sun = new Color("ffe3a3").Lerp(new Color("dddafa"), night);
                if (art == 2)
                    BitDisc(BitPosition(at), 6, sun);
                else
                {
                    for (int index = 4; index > 0; index--)
                        Circle(at, 0.225f + index * 0.039f, new Color(sun, 0.045f));
                    Circle(at, 0.225f, sun);
                    if (night > 0)
                        Circle(at + new Vector2(0.09f, -0.07f), 0.19f, new Color(top, night));
                }
            }
            Color ridge = top.Darkened(0.40f);
            float halfWidth = Area.Size.X / (2 * Radius) + 0.04f;
            if (art == 2)
            {
                float baseY = Area.End.Y;
                for (int index = 0; index < 40; index++)
                {
                    var at = Area.Position.X + Area.Size.X * index / 40;
                    float y = baseY - Area.Size.Y * (Mathf.Round((1 + Mathf.Sin(index * 0.25f) * 0.52f) * 3) / 26);
                    Face.DrawRect(new Rect2(at, y, Area.Size.X / 40 + 0.3f, baseY - y), ridge);
                }
            }
            else if (art == 0)
            {
                for (int layer = 0; layer < 3; layer++)
                {
                    var points = new Vector2[43];
                    points[0] = new Vector2(-halfWidth, 1.15f);
                    points[^1] = new Vector2(halfWidth, 1.15f);
                    for (int index = 0; index <= 40; index++)
                    {
                        float x = Mathf.Lerp(-halfWidth, halfWidth, index / 40f);
                        float y = 0.58f + layer * 0.134f + Mathf.Sin(x * 4 + layer) * 0.056f + Mathf.Cos(x * 9 - layer) * 0.027f;
                        points[index + 1] = new Vector2(x, y);
                    }
                    Polygon(ridge.Darkened(layer * 0.12f).Lerp(horizon, (2 - layer) * 0.14f), points);
                }
            }
            else
            {
                Polygon(ridge, new(-halfWidth, 1.14f), new(-halfWidth, 0.69f), new(-0.72f, 0.51f), new(-0.48f, 0.70f),
                    new(-0.04f, 0.51f), new(0.24f, 0.67f), new(0.64f, 0.43f), new(halfWidth, 0.66f), new(halfWidth, 1.14f));
                Polygon(ridge.Darkened(0.26f), new(-halfWidth, 1.14f), new(-halfWidth, 0.86f), new(-0.45f, 0.95f), new(0.21f, 0.76f),
                    new(0.58f, 0.89f), new(halfWidth, 0.76f), new(halfWidth, 1.14f));
            }
        }

        public void Phantom(Color red, bool collage, float motion)
        {
            Face.DrawRect(Area, new Color("1a080e"));
            Polygon(red, new(-0.99f, -0.76f), new(0.17f, -1.03f), new(0.93f, -0.83f), new(1.00f, 0.39f),
                new(0.74f, 1.02f), new(-0.92f, 0.86f), new(-1.04f, 0.16f));
            Polygon(new Color("141217"), new(-0.91f, -0.56f), new(0.60f, -0.93f), new(0.94f, -0.39f), new(0.75f, 0.79f), new(-0.66f, 0.97f));
            if (collage)
            {
                for (int index = 0; index < 7; index++)
                {
                    var at = Direction(index / 7f + 0.04f) * (0.85f + Mathf.Sin(motion * 1.18f + index) * 0.035f);
                    PaperStar(at, 0.075f + Noise(index, 21) * 0.055f, index % 2 == 0 ? Colors.White : red, index * 0.09f);
                }
            }
            for (int index = 0; index < 12; index++)
            {
                var d = Direction(index / 12f);
                var at = d * (index % 3 == 0 ? 0.73f : 0.68f);
                Label(Arabic[index], at, 0.43f, index % 3 == 0 ? 0.30f : 0.21f, Colors.White, PhantomFont(index));
            }
        }

        public void AngledDate(string label, Color red)
        {
            Polygon(Colors.White, new(-0.34f, 0.31f), new(0.37f, 0.19f), new(0.29f, 0.46f), new(-0.39f, 0.54f));
            Polygon(red.Darkened(0.32f), new(-0.39f, 0.54f), new(0.29f, 0.46f), new(0.12f, 0.53f));
            Label(label, new Vector2(-0.015f, 0.37f), 0.58f, 0.152f, new Color("1e1118"), PhantomFont(1));
        }

        public void Mask(Color accent)
        {
            // Original paper-cut antifaz for this clock.
            Polygon(Colors.White, new(-0.24f, -0.08f), new(-0.11f, -0.06f), new(0, -0.025f), new(0.11f, -0.06f),
                new(0.24f, -0.08f), new(0.17f, 0.065f), new(0.07f, 0.10f), new(0, 0.064f), new(-0.07f, 0.10f), new(-0.17f, 0.065f));
            Polygon(new Color("18141a"), new(-0.16f, -0.024f), new(-0.04f, 0.012f), new(-0.10f, 0.054f));
            Polygon(new Color("18141a"), new(0.16f, -0.024f), new(0.04f, 0.012f), new(0.10f, 0.054f));
            Circle(new Vector2(0, 0.04f), 0.017f, accent);
        }

        private void PaperStar(Vector2 at, float size, Color ink, float angle)
        {
            var points = new Vector2[10];
            for (int index = 0; index < points.Length; index++)
                points[index] = at + Direction(index / 10f + angle) * size * (index % 2 == 0 ? 1 : 0.36f);
            Polygon(ink, points);
        }

        public Color PlayStation(int design, bool coloured, bool logo, float time)
        {
            string[] surfaces = ["dfe0e1", "080c19", "19132a", "0e4799", "f4f7fe"];
            string[] lettering = ["242628", "6699ff", "e8defb", "edf7ff", "1e2535"];
            var baseColour = new Color(surfaces[design]);
            var ink = new Color(lettering[design]);
            Plate(baseColour, design == 4 ? new Color("252b39") : baseColour.Lightened(0.18f), 0.050f);
            if (design == 2)
            {
                for (int index = 0; index < 7; index++)
                {
                    Vector2[] wave = Enumerable.Range(0, 31).Select(col =>
                    {
                        float x = -0.84f + col * 0.056f;
                        float y = Mathf.Sin(x * 3.1f + time * 0.49f + index * 0.27f) * 0.19f + index * 0.023f;
                        return Point(new Vector2(x, y));
                    }).ToArray();
                    Face.DrawPolyline(wave, new Color(0.66f, 0.47f, 0.96f, 0.16f), Radius * 0.014f, true);
                }
            }
            if (design == 3)
            {
                for (int index = 8; index > 0; index--)
                    Circle(new Vector2(0, -0.035f), 0.102f * index, new Color(0.17f, 0.55f, 1, 0.065f));
                Stars(0.84f, time * 0.59f, 0.70f);
            }
            Color[] symbols = [new("25a77c"), new("eb5367"), new("5b8bff"), new("c67ed2")];
            for (int index = 0; index < 12; index++)
            {
                var direction = Direction(index / 12f);
                if (index % 3 != 0)
                {
                    Line(direction * 0.74f, direction * 0.86f, ink, 0.024f);
                    continue;
                }
                var at = direction * 0.73f;
                var color = coloured ? symbols[index / 3] : ink;
                if (design == 2)
                    Circle(at, 0.15f, new Color(color, 0.19f));
                switch (index)
                {
                    case 0:
                        Outline(at, [new(0, -0.104f), new(0.104f, 0.074f), new(-0.104f, 0.074f)], color);
                        break;
                    case 3:
                        Face.DrawCircle(Point(at), Radius * 0.094f, color, filled: false, width: Mathf.Max(1, Radius * 0.027f), antialiased: true);
                        break;
                    case 6:
                        Line(at + new Vector2(-0.072f, -0.072f), at + new Vector2(0.072f, 0.072f), color, 0.027f);
                        Line(at + new Vector2(-0.072f, 0.072f), at + new Vector2(0.072f, -0.072f), color, 0.027f);
                        break;
                    case 9:
                        Outline(at, [new(-0.083f, -0.083f), new(0.083f, -0.083f), new(0.083f, 0.083f), new(-0.083f, 0.083f)], color);
                        break;
                }
            }
            if (logo && PlayStationMark() is { } mark)
            {
                float size = Radius * 0.33f;
                var at = Point(new Vector2(0, 0.31f));
                Face.DrawTextureRect(mark, new Rect2(at - Vector2.One * size / 2, Vector2.One * size), false, ink);
            }
            return ink;

            void Outline(Vector2 at, Vector2[] points, Color color)
            {
                for (int index = 0; index < points.Length; index++)
                    Line(at + points[index], at + points[(index + 1) % points.Length], color, 0.027f);
            }
        }

        private static Vector2 Grain(int index, float radius) =>
            Direction(Noise(index, 7)) * Mathf.Sqrt(Noise(index, 19)) * radius;

        private static float Noise(int index, int salt)
        {
            uint bits = unchecked((uint)(index * 8191 + salt * 39373));
            bits ^= bits >> 16;
            bits *= 0x45d9f3bu;
            bits ^= bits >> 16;
            return (bits & 65535u) / 65535f;
        }
    }

    private static Font? _phantomFont;
    private static Font? _phantomSlanted;
    private static Texture2D? _playStationMark;

    private static Texture2D? PlayStationMark()
    {
        if (_playStationMark is not null)
            return _playStationMark;
        // Simple Icons PlayStation glyph. PlayStation is a Sony Interactive Entertainment trademark.
        const string svg = """
            <svg viewBox="0 0 24 24" xmlns="http://www.w3.org/2000/svg" width="96" height="96">
            <path fill="#fff" d="M8.984 2.596v17.547l3.915 1.261V6.688c0-.69.304-1.151.794-.991.636.18.76.814.76 1.505v5.875c2.441 1.193 4.362-.002 4.362-3.152 0-3.237-1.126-4.675-4.438-5.827-1.307-.448-3.728-1.186-5.39-1.502zm4.656 16.241l6.296-2.275c.715-.258.826-.625.246-.818-.586-.192-1.637-.139-2.357.123l-4.205 1.5V14.98l.24-.085s1.201-.42 2.913-.615c1.696-.18 3.785.03 5.437.661 1.848.601 2.04 1.472 1.576 2.072-.465.6-1.622 1.036-1.622 1.036l-8.544 3.107V18.86zM1.807 18.6c-1.9-.545-2.214-1.668-1.352-2.32.801-.586 2.16-1.052 2.16-1.052l5.615-2.013v2.313L4.205 17c-.705.271-.825.632-.239.826.586.195 1.637.15 2.343-.12L8.247 17v2.074c-.12.03-.256.044-.39.073-1.939.331-3.996.196-6.038-.479z"/>
            </svg>
            """;
        using var image = new Image();
        return image.LoadSvgFromString(svg) == Error.Ok ? _playStationMark = ImageTexture.CreateFromImage(image) : null;
    }

    private static Font PhantomFont(int index) => index % 2 == 0
        ? _phantomFont ??= new SystemFont { FontNames = ["Impact", "Arial Black"], FontWeight = 900 }
        : _phantomSlanted ??= new FontVariation
        {
            BaseFont = new SystemFont { FontNames = ["Impact", "Arial Black"], FontWeight = 900 },
            VariationTransform = new Transform2D(new Vector2(1, 0.07f), new Vector2(-0.24f, 1), Vector2.Zero)
        };
}
