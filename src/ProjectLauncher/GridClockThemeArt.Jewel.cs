using Godot;

internal sealed partial class GridClockThemeArt
{
    private void JewelBackground()
    {
        Color gem = Jewel;
        if (variant is 1 or 2)
        {
            Gradient(gem.Lerp(new Color("fbf2ff"), 0.66f), gem.Lerp(new Color("e5d8fc"), 0.60f));
            for (int index = 0; index < 9; index++)
                Circle(new Vector2(Noise(index, 69), Noise(index, 95)), 0.025f + Noise(index, 45) * 0.056f,
                    new Color(Colors.White, 0.19f));
        }
        else
        {
            Gradient(gem.Lerp(new Color("312052"), 0.62f), gem.Lerp(new Color("150c30"), 0.88f));
            if (variant == 3)
                Facets();
            else
            {
                Crystal(new Vector2(0.09f, 0.83f), 0.25f, gem, -0.30f);
                Crystal(new Vector2(0.19f, 0.95f), 0.20f, gem.Lightened(0.25f), 0.45f);
                Crystal(new Vector2(0.93f, 0.16f), 0.23f, gem.Lightened(0.30f), 0.50f);
                Crystal(new Vector2(0.82f, 0.045f), 0.15f, gem, -0.36f);
                Crystal(new Vector2(0.96f, 0.97f), 0.19f, gem, -0.41f);
            }
        }
        if (options.Enabled("sparkles"))
        {
            int glow = options.Choice("glow", 1, 2);
            for (int index = 0; index < 11; index++)
            {
                float y = Noise(index, 18);
                float x = index % 2 == 0 ? 0.025f + Noise(index, 36) * 0.17f : 0.81f + Noise(index, 36) * 0.18f;
                float twinkle = 0.43f + Mathf.Sin(_motion * (1.06f + index * 0.035f) + index) * 0.31f;
                Glint(new Vector2(x, y), (0.02f + glow * 0.012f) * twinkle, new Color(Colors.White, twinkle + 0.16f));
            }
        }
    }

    public void Facets()
    {
        Color gem = Jewel;
        var vertices = new Vector2[] { new(0.5f, 0.13f), new(0.74f, 0.05f), new(0.932f, 0.22f), new(0.98f, 0.43f),
            new(0.81f, 0.69f), new(0.5f, 0.97f), new(0.185f, 0.70f), new(0.03f, 0.45f), new(0.07f, 0.22f), new(0.258f, 0.05f) };
        var center = new Vector2(0.50f, 0.44f);
        for (int index = 0; index < vertices.Length; index++)
        {
            var at = vertices[index];
            var next = vertices[(index + 1) % vertices.Length];
            float reflection = Reflection(index);
            float light = 0.08f + Noise(index, 91) * 0.22f + reflection * 0.18f;
            Poly(gem.Darkened(0.43f).Lightened(light), center, at, next);
            Line(at, next, new Color(new Color("f1dbff"), 0.55f), 0.008f);
            Line(at, center, new Color(gem.Lightened(0.67f), 0.24f + reflection * 0.23f), 0.004f);
        }
        if (options.Enabled("sparkles"))
        {
            Glint(vertices[2], 0.032f + Mathf.Abs(Mathf.Sin(_motion * 1.28f)) * 0.037f, new Color("fcf3ff"));
            Glint(vertices[6], 0.028f + Mathf.Abs(Mathf.Sin(_motion * 0.87f)) * 0.028f, new Color("fdefff"));
        }
    }

    private float Reflection(int index) => Reflects
        ? 0.49f + Mathf.Sin(_motion * 0.91f + index * 1.74f + (options.Enabled("timedReflections", false) ? DayPart * 1.82f : 0)) * 0.41f : 0;

    public void Crystal(Vector2 at, float size, Color baseColour, float angle = 0)
    {
        var peak = Corner(0, -0.65f);
        var left = Corner(-0.39f, -0.27f);
        var right = Corner(0.37f, -0.24f);
        var baseLeft = Corner(-0.29f, 0.48f);
        var baseRight = Corner(0.29f, 0.52f);
        var knot = Corner(-0.05f, 0.16f);
        float reflected = Reflection(Mathf.RoundToInt(at.X * 31 + at.Y * 17));
        Poly(baseColour.Lightened(0.24f + reflected * 0.27f), peak, left, knot);
        Poly(baseColour.Lightened(0.49f + reflected * 0.22f), peak, knot, right);
        Poly(baseColour.Darkened(0.11f), left, baseLeft, baseRight, knot);
        Poly(baseColour.Darkened(0.37f), right, knot, baseRight);
        Line(peak, right, new Color(baseColour.Lightened(0.77f), 0.79f), 0.006f);
        if (options.Enabled("sparkles") && reflected > 0.70f && size > 0.060f)
            Glint(peak, size * (0.18f + options.Choice("glow", 1, 2) * 0.06f), new Color(Colors.White, 0.83f));
        Vector2 Corner(float x, float y)
        {
            var point = new Vector2(x, y).Rotated(angle);
            return at + new Vector2(point.X * _side / area.Size.X, point.Y * _side / area.Size.Y) * size;
        }
    }

    private void Glint(Vector2 center, float size, Color ink)
    {
        float x = size * _side / area.Size.X;
        float y = size * _side / area.Size.Y;
        Poly(ink, center + new Vector2(0, -y), center + new Vector2(x * 0.21f, -y * 0.21f), center + new Vector2(x, 0),
            center + new Vector2(x * 0.21f, y * 0.21f), center + new Vector2(0, y), center + new Vector2(-x * 0.21f, y * 0.21f),
            center - new Vector2(x, 0), center + new Vector2(-x * 0.21f, -y * 0.21f));
    }

    // The figure and all expressions are drawn in independent layers with original geometry.
    public void Bijou(Vector2 at, float size)
    {
        int expression = options.Choice("expression", 0, 3);
        bool day = options.Enabled("dayCharacters");
        bool moving = options.Enabled("characters") && _motion > 0;
        bool idol = options.Choice("outfit", 0, 1) == 1;
        if (day && DayPart == 0)
            expression = 3;
        else if (day && DayPart == 1 && moving && Mathf.Sin(_motion * 0.43f) > 0.84f)
            expression = 2;
        if (moving)
            at.Y += Mathf.Sin(_motion * (day && DayPart < 2 ? 1.35f : 2.85f)) * 0.015f;
        Color hair = new("e3dcf5");
        Color shadow = new("907eb7");
        Color faceTone = new("fff1ec");
        Color outline = new("594071");
        Color blouse = idol ? new Color("efdae7") : new Color("43264f");
        Color trim = idol ? new Color("b46db1") : new Color("7b4f99");
        // Back hair, dress, face, fringe, jewellery, and expression can move independently.
        Circle(A(0, -0.17f), size * 0.57f, outline);
        Circle(A(0, -0.21f), size * 0.535f, shadow);
        Poly(outline, A(-0.45f, 0.09f), A(-0.60f, 0.53f), A(-0.32f, 0.49f), A(0.26f, 0.57f), A(0.57f, 0.53f), A(0.47f, -0.03f));
        Poly(blouse, A(-0.11f, 0.19f), A(-0.37f, 0.31f), A(-0.49f, 0.57f), A(0.48f, 0.57f), A(0.37f, 0.32f), A(0.08f, 0.19f));
        Poly(trim, A(-0.34f, 0.34f), A(-0.09f, 0.44f), A(-0.21f, 0.56f), A(-0.41f, 0.56f));
        Poly(trim, A(0.34f, 0.34f), A(0.09f, 0.44f), A(0.21f, 0.56f), A(0.41f, 0.56f));
        Circle(A(0, -0.115f), size * 0.445f, faceTone);
        Circle(A(-0.35f, 0.075f), size * 0.080f, new Color("fad9ea"));
        Circle(A(0.35f, 0.075f), size * 0.080f, new Color("fad9ea"));
        Poly(hair, A(-0.48f, -0.32f), A(-0.28f, -0.59f), A(0.05f, -0.72f), A(0.40f, -0.55f), A(0.48f, -0.23f),
            A(0.39f, 0.24f), A(0.32f, 0.06f), A(0.22f, -0.29f), A(0.10f, -0.089f), A(0.034f, -0.26f),
            A(-0.15f, -0.035f), A(-0.17f, -0.23f), A(-0.39f, 0.24f));
        Poly(new Color("f8f3fd"), A(-0.35f, -0.38f), A(-0.14f, -0.62f), A(0.10f, -0.66f), A(-0.11f, -0.44f));
        Crystal(A(0.31f, -0.54f), size * 0.31f, Jewel.Lightened(0.3f), 0.44f);
        Crystal(A(0, 0.41f), size * 0.24f, Jewel.Lightened(0.24f));
        Eyes(A, size, outline, expression, moving && Mathf.Sin(_motion * 3.2f) > 0.992f);
        if (day && DayPart == 0)
            Glint(A(0.58f, -0.44f), size * 0.12f, new Color("fff7fd"));
        Vector2 A(float x, float y) => Place(at, size, x, y);
    }

    public void Pebble(Vector2 at, float size, int index, bool reaction = false)
    {
        bool moving = options.Enabled("characters") && _motion > 0;
        bool sleep = options.Enabled("dayCharacters") && DayPart == 0;
        if (moving)
            at.Y -= (reaction ? 0.06f : 0.010f) * Mathf.Abs(Mathf.Sin(_motion * (reaction ? 6.5f : 2.8f) + index));
        Color body = Jewel.Lerp(options.Choice("outfit", 0, 1) == 1 ? new Color("fff0de") : new Color("edd9fa"), 0.37f + Noise(index, 25) * 0.41f);
        Poly(body.Darkened(0.54f), A(-0.58f, 0.17f), A(-0.46f, -0.20f), A(-0.14f, -0.42f), A(0.33f, -0.37f),
            A(0.54f, -0.075f), A(0.58f, 0.33f), A(0.15f, 0.47f), A(-0.45f, 0.41f));
        Poly(body, A(-0.52f, 0.15f), A(-0.41f, -0.19f), A(-0.12f, -0.36f), A(0.30f, -0.32f), A(0.50f, -0.06f),
            A(0.52f, 0.28f), A(0.11f, 0.41f), A(-0.42f, 0.36f));
        Poly(body.Lightened(0.43f), A(-0.38f, -0.14f), A(-0.12f, -0.34f), A(0.27f, -0.28f), A(0.02f, -0.12f));
        Eyes(A, size * 0.79f, new Color("402957"), sleep ? 3 : reaction ? 2 : index % 3 == 1 ? 1 : 0, false);
        Vector2 A(float x, float y) => Place(at, size, x, y);
    }

    private void Eyes(Func<float, float, Vector2> at, float size, Color ink, int expression, bool blink)
    {
        for (int index = 0; index < 2; index++)
        {
            float x = index == 0 ? -0.177f : 0.177f;
            if (expression == 3 || blink || (expression == 1 && index == 1))
            {
                Line(at(x - 0.073f, 0.025f), at(x, 0.056f), ink, size * 0.026f);
                Line(at(x, 0.056f), at(x + 0.069f, 0.022f), ink, size * 0.026f);
            }
            else
            {
                Circle(at(x, 0.025f), size * (expression == 2 ? 0.074f : 0.067f), ink);
                Circle(at(x - 0.018f, -0.003f), size * 0.023f, Colors.White);
            }
        }
        if (expression == 2)
            Circle(at(0, 0.173f), size * 0.042f, ink);
        else
        {
            Line(at(-0.052f, 0.143f), at(0, 0.171f), ink, size * 0.019f);
            Line(at(0, 0.171f), at(0.052f, 0.143f), ink, size * 0.019f);
        }
    }

    private Vector2 Place(Vector2 at, float size, float x, float y) =>
        at + new Vector2(x * _side / area.Size.X, y * _side / area.Size.Y) * size;
}
