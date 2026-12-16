using Godot;

internal sealed partial class GridClockThemeArt
{
    public float SaveWidth() => _side * 0.68f / area.Size.X;
    private Vector2 Spot => new(0.5f + Mathf.Sin(Motion * 0.63f) * 0.06f, 0.49f + Mathf.Sin(Motion * 0.83f) * 0.055f);
    private float Beam => 0.36f + options.Choice("beamSize", 1, 2) * 0.078f;

    public float BeamLightAt(Vector2 local)
    {
        float distance = (Point(local) - Point(Spot)).Length() / _side;
        return Mathf.Lerp(0.18f, 0.89f, 1 - Mathf.SmoothStep(Beam * 0.55f, Beam, distance));
    }

    private void DarkBackground(bool analog)
    {
        switch (variant)
        {
            case 1:
                Gradient(new Color("09261f"), new Color("1d4333"));
                Skyline(new Color("071b1a"), 0.79f);
                if (!analog)
                    Crescent(new Vector2(0.68f, 0.23f), 0.142f, new Color("c1e488"), new Color("0e2e23"));
                for (int index = 0; index < 10; index++)
                {
                    float alpha = 0.18f + 0.19f * Mathf.Abs(Mathf.Sin(index + Motion * 0.52f));
                    Circle(new Vector2(Noise(index, 191), 0.08f + Noise(index, 37) * 0.58f), 0.006f, new Color(0.62f, 0.83f, 0.46f, alpha));
                }
                break;
            case 2 when analog:
                Gradient(new Color("10201d"), new Color("354337"));
                for (int index = 0; index < 8; index++)
                {
                    float x = 0.05f + index * 0.133f;
                    float top = 0.08f + Noise(index, 67) * 0.39f;
                    Color beam = new Color("8d9574").Darkened(Noise(index, 18) * 0.65f);
                    Poly(new Color("111917"), new(x - 0.028f, top + 0.08f), new(x, top), new(x + 0.038f, top + 0.1f),
                        new(x + 0.051f, 1), new(x - 0.056f, 1));
                    Line(new Vector2(x, top + 0.13f), new Vector2(x, 0.91f), new Color(beam, 0.39f), 0.008f);
                }
                break;
            case 2:
                Gradient(new Color("071b42"), new Color("134d88"));
                if (!options.Enabled("date"))
                    break;
                Poly(new Color("b8edff"), new(0, 0), new(0.54f, 0), new(0.42f, 1), new(0, 1));
                Poly(new Color("59d7fa"), new(0, 0.09f), new(0.53f, 0.02f), new(0.49f, 0.12f), new(0, 0.23f));
                Line(new Vector2(0.52f, 0.12f), new Vector2(0.445f, 0.73f), new Color("52c2ee"), 0.011f);
                break;
            case 3:
                Gradient(new Color("176ba3"), new Color("041e49"));
                if (options.Enabled("water"))
                    Water(ocean: true);
                break;
            default:
                Gradient(new Color("114b9c"), new Color("0b2259"));
                float drift = Mathf.Sin(Motion * 0.55f) * 0.065f;
                Poly(new Color("167dc2"), new(-0.05f, 0.07f), new(0.79f, 0.00f), new(0.61f, 0.29f), new(-0.05f, 0.47f));
                Poly(new Color("0b377b"), new(0.31f, 0.97f), new(0.64f, 0.38f), new(1.12f, 0.21f), new(1.05f, 0.88f));
                Poly(new Color("36c9fa"), new(0.62f + drift, 0.08f), new(0.96f + drift, 0.03f), new(0.75f + drift, 0.19f), new(0.56f + drift, 0.22f));
                Poly(new Color("2a9dd5"), new(-0.08f, 0.91f), new(0.38f + drift, 0.70f), new(0.32f + drift, 0.80f), new(0.04f, 1.04f));
                for (int index = 0; index < 6; index++)
                {
                    var at = new Vector2(0.80f + Noise(index, 62) * 0.14f, 0.54f + Noise(index, 52) * 0.26f);
                    Line(at, at + new Vector2(0.075f, -0.043f), new Color(0.49f, 0.86f, 1, 0.20f), 0.005f);
                }
                if (options.Enabled("water"))
                    Water(ocean: false);
                break;
        }
    }

    public void Crescent(Vector2 at, float size, Color lit, Color shade)
    {
        const int segments = 23;
        var points = new Vector2[segments * 2];
        float aspect = _side / area.Size.X;
        for (int index = 0; index < segments; index++)
        {
            float t = (float)index / (segments - 1);
            float y = Mathf.Lerp(-1, 1, t);
            float edge = Mathf.Sqrt(Mathf.Max(0, 1 - y * y));
            points[index] = at + new Vector2(edge * aspect, y * _side / area.Size.Y) * size;
            points[points.Length - 1 - index] = at + new Vector2((edge * 0.34f - 0.015f) * aspect, y * _side / area.Size.Y) * size;
        }
        Circle(at, size * 1.24f, new Color(lit, 0.09f));
        Circle(at, size, shade);
        Poly(lit, points);
    }

    private void Skyline(Color building, float horizon)
    {
        for (int index = 0; index < 14; index++)
        {
            float x = index / 14f;
            float y = horizon - Noise(index, 78) * 0.19f;
            Rect(new Rect2(x, y, 0.079f, 1 - y), building.Lightened(Noise(index, 41) * 0.043f));
            if (index % 3 == 0)
                Line(new Vector2(x + 0.034f, y - 0.05f), new Vector2(x + 0.034f, y), building, 0.006f);
            if (index % 2 == 0)
                Rect(new Rect2(x + 0.026f, y + 0.035f, 0.012f, 0.026f), new Color("526945"));
        }
    }

    private void Water(bool ocean)
    {
        for (int index = 0; index < (ocean ? 10 : 6); index++)
        {
            float y = index / 10f + 0.05f;
            var wave = new Vector2[23];
            for (int segment = 0; segment < wave.Length; segment++)
            {
                float x = (float)segment / (wave.Length - 1);
                wave[segment] = Point(new Vector2(x, y + 0.035f * Mathf.Sin(x * 8 + index * 0.67f + Motion * 0.83f)));
            }
            face.DrawPolyline(wave, new Color(0.63f, 0.91f, 1, ocean ? 0.17f : 0.085f), Mathf.Max(1, _side * 0.009f), true);
        }
        for (int index = 0; index < (ocean ? 14 : 7); index++)
        {
            float y = 1 - (Noise(index, 93) + Motion * (0.018f + index * 0.0017f)) % 1;
            var at = new Vector2(Noise(index, 13) + Mathf.Sin(Motion + index) * 0.018f, y);
            float radius = 0.009f + Noise(index, 24) * 0.019f;
            Circle(at, radius, new Color(0.49f, 0.81f, 1, 0.22f), 0.008f);
            Circle(at - new Vector2(0.004f, 0.005f), radius * 0.25f, new Color(0.79f, 0.98f, 1, 0.65f));
        }
    }

    private void FogBackground(bool analog)
    {
        switch (variant)
        {
            case 1:
                Gradient(new Color("211a19"), new Color("4d251f"));
                for (int index = 0; index < 9; index++)
                {
                    float x = (float)index / 8;
                    Line(new Vector2(x, 0), new Vector2(x, 1), new Color("190f11"), 0.022f);
                    Line(new Vector2(x + 0.01f, 0), new Vector2(x + 0.01f, 1), new Color("6f4131"), 0.006f);
                }
                for (int index = 1; index < 6; index++)
                    Line(new Vector2(0, index / 6f), new Vector2(1, index / 6f + 0.087f), new Color("251a18"), 0.021f);
                Wear(new Color("b55d38"), 38);
                break;
            case 2:
                Rect(new Rect2(0, 0, 1, 1), new Color("06080a"));
                var spot = Spot;
                float beam = Beam;
                float light = 0.24f + options.Choice("beam", 1, 2) * 0.18f;
                for (int index = 10; index >= 1; index--)
                {
                    float t = index / 10f;
                    Circle(spot, beam * t, new Color(0.64f, 0.69f, 0.58f, light * (0.19f - t * 0.16f)));
                }
                Wear(new Color("c0c1a8"), 14, beam * 0.68f, spot);
                break;
            case 3:
                Rect(new Rect2(0, 0, 1, 1), new Color("08060b"));
                float size = SaveWidth();
                float height = _side / area.Size.Y * 0.68f;
                float strength = 0.09f + options.Choice("glow", 1, 2) * 0.07f;
                strength *= 1 + Mathf.Sin(Motion * 1.4f) * 0.23f;
                for (int layer = 4; layer >= 1; layer--)
                {
                    float padX = layer * _side / area.Size.X * 0.021f;
                    float padY = layer * _side / area.Size.Y * 0.021f;
                    Rect(new Rect2(0.5f - size / 2 - padX, 0.5f - height / 2 - padY, size + 2 * padX, height + 2 * padY),
                        new Color(1, 0.12f, 0.20f, strength / (layer + 1)));
                }
                Rect(new Rect2(0.5f - size / 2, 0.5f - height / 2, size, height), new Color("b81d2c"));
                Wear(new Color("ffabb4"), 29, 0.32f, new Vector2(0.5f, 0.5f));
                break;
            default:
                Gradient(new Color(analog ? "a8b6aa" : "506760"), new Color(analog ? "819185" : "182a28"));
                Street(analog);
                Mist(analog);
                break;
        }
        if (options.Enabled("film"))
            Film();
        if (variant < 3 && options.Enabled("flicker", false) && Motion > 0)
            Rect(new Rect2(0, 0, 1, 1), new Color(0.03f, 0.025f, 0.03f, Mathf.Pow(Mathf.Max(0, Mathf.Sin(Motion * 1.37f)), 10) * 0.32f));
    }

    private void Street(bool pale)
    {
        Color brick = new(pale ? "536b61" : "172a29");
        Color road = new(pale ? "6b8177" : "2e3c39");
        Poly(road, new(0.437f, 0.55f), new(0.60f, 0.55f), new(1, 1), new(0, 1));
        for (int side = 0; side < 2; side++)
        {
            for (int index = 2; index >= 0; index--)
            {
                float x = 0.015f + index * 0.114f;
                float y = 0.17f + index * 0.114f + Noise(index + side, 77) * 0.07f;
                float width = 0.145f - index * 0.015f;
                float baseY = 0.88f - index * 0.11f;
                if (side == 1)
                    x = 1 - x - width;
                Rect(new Rect2(x, y, width, baseY - y), brick.Lightened(index * 0.07f));
                for (int window = 0; window < 4 - index; window++)
                {
                    float level = y + 0.061f + window * 0.112f;
                    Rect(new Rect2(x + width * 0.20f, level, width * 0.23f, 0.055f), brick.Darkened(0.22f));
                    Rect(new Rect2(x + width * 0.61f, level, width * 0.18f, 0.055f), brick.Darkened(0.19f));
                }
            }
        }
        Line(new Vector2(0.51f, 0.66f), new Vector2(0.52f, 0.91f), new Color(0.76f, 0.75f, 0.57f, 0.24f), 0.011f);
        Wear(new Color("c6ceba"), 18);
    }

    private void Mist(bool pale)
    {
        float opacity = 0.10f + options.Choice("mist", 1, 2) * 0.070f;
        Color haze = new(pale ? "e1e8d9" : "c2d0bf");
        for (int index = 0; index < 8; index++)
        {
            float y = 0.22f + index * 0.097f;
            float wave = Mathf.Sin(Motion * 0.41f + index);
            face.DrawPolygon([Point(new(-0.05f, y - 0.17f)), Point(new(1.05f, y - 0.053f * wave)),
                    Point(new(1.05f, y + 0.11f)), Point(new(-0.05f, y + 0.09f + wave * 0.038f))],
                [new Color(haze, 0), new Color(haze, opacity * 0.85f), new Color(haze, 0), new Color(haze, opacity)]);
        }
    }

    private void Wear(Color shade, int baseCount, float region = 0, Vector2 center = default)
    {
        int age = options.Choice("wear", 1, 2);
        for (int index = 0; index < baseCount + age * 12; index++)
        {
            var at = region > 0
                ? center + new Vector2((Noise(index, 93) - 0.5f) * 2 * region * _side / area.Size.X, (Noise(index, 14) - 0.5f) * 2 * region * _side / area.Size.Y)
                : new Vector2(Noise(index, 93), Noise(index, 14));
            Circle(at, 0.002f + age * Noise(index, 81) * 0.009f, new Color(shade, 0.07f + age * 0.043f));
        }
    }

    private void Film()
    {
        int frame = (int)(Motion * 12);
        for (int index = 0; index < 37; index++)
            Circle(new Vector2(Noise(index + frame * 13, 22), Noise(index + frame * 11, 87)), 0.0035f,
                new Color(0.82f, 0.82f, 0.70f, 0.065f + Noise(index + frame, 35) * 0.12f));
        float streak = Noise(frame / 8, 56);
        Line(new Vector2(streak, 0.08f), new Vector2(streak + 0.006f, 0.89f), new Color(0.82f, 0.80f, 0.68f, 0.18f), 0.003f);
    }
}
