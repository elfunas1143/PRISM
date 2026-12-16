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

    public void Bijou(Vector2 at, float size)
    {
        int expression = options.Choice("expression", 0, 3);
        bool day = options.Enabled("dayCharacters");
        bool moving = options.Enabled("characters") && _motion > 0;
        bool idol = options.Choice("outfit", 0, 1) == 1;
        if (day && DayPart == 1 && moving && Mathf.Sin(_motion * 0.43f) > 0.84f)
            expression = 2;
        if (moving)
            at.Y += Mathf.Sin(_motion * (day && DayPart < 2 ? 1.35f : 2.85f)) * 0.015f;
        string art = GridClockCharacterArt.Biboo(expression, idol, day, DayPart == 0);
        Character(art, at, new Vector2(1.24f, 1.40f) * size);
        if (day && DayPart == 0)
            Glint(at + new Vector2(size * _side / area.Size.X * 0.58f, -size * _side / area.Size.Y * 0.44f),
                size * 0.12f, new Color("fff7fd"));
    }

    public void Pebble(Vector2 at, float size, int index, bool reaction = false)
    {
        bool moving = options.Enabled("characters") && _motion > 0;
        bool sleep = options.Enabled("dayCharacters") && DayPart == 0;
        bool idol = options.Choice("outfit", 0, 1) == 1;
        if (moving)
            at.Y -= (reaction ? 0.06f : 0.010f) * Mathf.Abs(Mathf.Sin(_motion * (reaction ? 6.5f : 2.8f) + index));
        Character(GridClockCharacterArt.Pebble(index, idol, sleep, reaction), at, new Vector2(1.18f, 1.0f) * size);
    }

    private void Character(string name, Vector2 at, Vector2 size)
    {
        if (GridClockCharacterArt.Texture(name) is not { } texture)
            return;
        var bounds = size * _side;
        var rect = new Rect2(Point(at) - bounds / 2, bounds);
        face.DrawTextureRect(texture, GridTile.Fit(texture, rect), false);
    }
}
