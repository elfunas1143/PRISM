using Godot;
using ProjectLauncher.Core;

internal sealed partial class GridPlayTimeFace
{
    private static readonly Color Black = new("171318");
    private static readonly Rect2 Full = new(0, 0, 1, 1);

    private void Background()
    {
        switch (options.Style)
        {
            case PlayTimeStyle.Mechanical:
                var frame = Material();
                Gradient(frame.Darkened(0.40f), frame, frame.Darkened(0.40f));
                Panel(new Rect2(0.038f, 0.035f, 0.924f, 0.93f), frame.Lightened(0.24f), 0.065f, 0.012f);
                Panel(new Rect2(0.063f, 0.066f, 0.874f, 0.868f), frame.Darkened(0.58f), 0.043f);
                if (options.Enabled("screws"))
                    Rivets(frame.Lightened(0.4f), slot: true);
                if (options.Enabled("worn", false) || options.Choice("material", 0, 3) == 3)
                    Grain(new Color(Black, 0.28f), 48);
                if (options.Choice("material", 0, 3) == 2)
                    for (int i = 0; i < 5; i++)
                        Line(new(0.04f, 0.05f + i * 0.014f), new(0.96f, 0.05f + i * 0.014f), new Color("9d6340", 0.30f));
                break;
            case PlayTimeStyle.Led:
                Gradient(Secondary.Lightened(0.15f), Secondary, Secondary.Darkened(0.48f));
                Panel(new Rect2(0.046f, 0.048f, 0.908f, 0.904f), Main, 0.08f);
                Panel(new Rect2(0.056f, 0.057f, 0.888f, 0.886f), Secondary.Lightened(0.35f), 0.074f, 0.01f);
                break;
            case PlayTimeStyle.Flip:
                Gradient(Secondary.Lightened(0.14f), Secondary, Secondary.Darkened(0.40f));
                Panel(new Rect2(0.04f, 0.041f, 0.92f, 0.918f), new Color(Colors.White, 0.14f), 0.075f, 0.009f);
                break;
            case PlayTimeStyle.ArcadeTicket:
                Ticket();
                break;
            case PlayTimeStyle.Newspaper:
                Newspaper();
                break;
            case PlayTimeStyle.GameBoy:
            case PlayTimeStyle.Crt:
                Device();
                break;
            case PlayTimeStyle.Synthwave:
                Synthwave();
                break;
            case PlayTimeStyle.Steampunk:
                Steampunk();
                break;
            case PlayTimeStyle.PhantomThief:
                Phantom();
                break;
            case PlayTimeStyle.DarkHour:
                DarkHour();
                break;
            case PlayTimeStyle.Fog:
                Fog();
                break;
            case PlayTimeStyle.Jewel:
                Jewel();
                break;
        }
    }

    private void Gradient(Color top, Color middle, Color bottom)
    {
        Vector2[] points = [P(Vector2.Zero), P(Vector2.Right), P(new Vector2(1, 0.53f)), P(new Vector2(0, 0.53f))];
        _canvas.DrawPolygon(points, [top, top, middle, middle]);
        Vector2[] tail = [points[3], points[2], P(Vector2.One), P(Vector2.Down)];
        _canvas.DrawPolygon(tail, [middle, middle, bottom, bottom]);
    }

    private void Grain(Color colour, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var at = new Vector2(0.05f + Noise(i, 42) * 0.90f, 0.05f + Noise(i, 55) * 0.90f);
            float radius = (0.0017f + Noise(i, 57) * 0.0035f);
            Dot(at, radius, new Color(colour, colour.A * Noise(i, 4)));
        }
    }

    private void Rivets(Color colour, bool slot = false)
    {
        Vector2[] points = Large ? [new(.055f, .075f), new(.945f, .075f), new(.055f, .925f), new(.945f, .925f), new(.055f, .48f), new(.945f, .48f)]
            : [new(.052f, .080f), new(.948f, .080f), new(.052f, .920f), new(.948f, .920f)];
        foreach (var point in points)
        {
            Dot(point, 0.019f, Black);
            Dot(point, 0.013f, colour);
            if (slot)
            {
                var slit = new Vector2(0.010f, 0.005f) * _side / _area.Size;
                Line(point - slit, point + slit, colour.Darkened(0.6f), 0.007f);
            }
        }
    }

    private Color Material()
    {
        if (options.Style == PlayTimeStyle.Mechanical)
            return new Color(options.Choice("material", 0, 3) switch { 1 => "535c71", 2 => "8f5b3b", 3 => "736858", _ => "858e96" });
        var baseColour = new Color(options.Choice("material", 1, 4) switch
        {
            0 => "b36d50", 2 => "9c6946", 3 => "73717a", 4 => "805038", _ => "a48951"
        });
        return options.Choice("finish", 0, 2) switch
        {
            1 => baseColour.Darkened(0.25f), 2 => baseColour.Lerp(new Color("427e69"), 0.55f), _ => baseColour
        };
    }

    private void Ticket()
    {
        Panel(Full, Secondary, 0);
        float turn = (options.Choice("tilt", 1, 4) - 2) * 0.045f;
        var center = _area.GetCenter();
        _canvas.DrawSetTransform(center - center.Rotated(turn), turn);
        var paper = Main.Lerp(new Color("945b3f"), Variant * 0.12f);
        var card = Large ? new Rect2(0.125f, 0.035f, 0.75f, 0.93f) : new Rect2(0.055f, 0.075f, 0.89f, 0.85f);
        Panel(card, paper, 0.018f);
        Panel(card.Grow(-0.045f), new Color(Ink, 0.58f), 0.012f, 0.008f);
        int edge = options.Choice("edge", 2, 2);
        for (int i = 0; i < (Large ? 14 : 9); i++)
        {
            float y = card.Position.Y + card.Size.Y * (0.075f + i * (Large ? 0.066f : 0.106f));
            foreach (float x in new[] { card.Position.X, card.End.X })
            {
                if (edge == 2)
                    Dot(new Vector2(x, y), 0.020f, Secondary);
                else if (edge == 1)
                    Shape(Secondary, new(x - 0.015f, y - 0.018f), new(x + 0.015f, y), new(x - 0.015f, y + 0.018f));
            }
        }
        if (options.Enabled("stars"))
        {
            Star(new(0.18f, 0.39f), 0.040f, Ink, 5);
            Star(new(0.82f, 0.39f), 0.040f, Ink, 5);
        }
        if (options.Enabled("barcode"))
        {
            int bars = Compact ? 14 : 28;
            for (int i = 0; i < bars; i++)
            {
                float x = (Compact ? .38f : Wide ? .12f : .32f) + i * (Wide ? .006f : .013f);
                Line(new(x, Compact ? .901f : .875f), new(x, Compact ? .925f : .909f), new Color(Ink,.70f), .002f + Noise(i,77)*.005f);
            }
        }
        Grain(new Color(Ink, 0.34f), Variant * 44);
    }

    private void Newspaper()
    {
        Gradient(Main.Lightened(0.07f), Main, Main.Lerp(Secondary, Variant == 2 ? 0.66f : 0.28f));
        if (options.Enabled("rules"))
        {
            float y = Compact ? 0.203f : Wide ? 0.19f : 0.165f;
            Line(new(.07f, y), new(.93f, y), Ink, 0.011f);
            Line(new(.07f, y + .019f), new(.93f, y + .019f), Ink, 0.004f);
            Line(new(.08f, .925f), new(.92f, .925f), new Color(Ink, 0.57f), 0.005f);
            if (Large)
                for (int i = 0; i < 3; i++)
                    Line(new(.12f, .88f + .014f * i), new(.20f, .88f + .014f * i), new Color(Ink, 0.30f), .004f);
        }
        Grain(new Color(Ink, 0.33f), Level("grain") * 47);
    }

    private void Device()
    {
        bool crt = options.Style == PlayTimeStyle.Crt;
        bool frame = crt || options.Enabled("frame");
        var body = crt ? Main : Main.Lightened(0.10f);
        Gradient(frame ? body.Lightened(0.12f) : Secondary, frame ? body : Secondary, frame ? body.Darkened(0.29f) : Secondary);
        bool advance = !crt && Variant == 4 && Large;
        if (advance && frame)
        {
            Gradient(Main.Darkened(.51f), Main.Darkened(.63f), Main.Darkened(.76f));
            Panel(new Rect2(.022f, .175f, .956f, .65f), Main.Lightened(.19f), .18f);
            Panel(new Rect2(.034f, .193f, .932f, .605f), Main, .16f);
        }
        float radius = crt ? 0.024f + Level("curve") * 0.037f : Variant == 4 ? 0.12f : 0.035f;
        var bezel = advance ? new Rect2(.049f, .211f, .902f, .575f)
            : new Rect2(0.035f, 0.038f, 0.93f, Large || Wide && crt ? 0.89f : 0.92f);
        if (frame)
            Panel(bezel, crt ? Main.Darkened(0.43f) : new Color("333541"), radius);
        var screen = frame ? bezel.Grow(-0.029f) : Full;
        Panel(screen, Secondary, radius * 0.80f);
        if (!crt && Variant == 2)
            Panel(screen.Grow(-.004f), new Color(Secondary.Lightened(.64f),.43f), radius*.8f, .013f);
        if (crt)
        {
            var glass = new Color("effff9", 0.08f + Level("curve") * 0.04f);
            Panel(screen.Grow(-0.013f), glass, radius, 0.014f);
            if (Variant == 2)
                Line(new(.04f, .94f), new(.96f, .94f), Ink.Darkened(0.4f), .022f);
        }
        if (frame && options.Enabled("buttons"))
        {
            Color button = crt ? Main.Lightened(0.46f) : new Color(Variant == 3 ? "4a3357" : "632e55");
            float y = advance ? .803f : Large ? 0.948f : 0.961f;
            for (int i = 0; i < (Compact ? 2 : 4); i++)
                Dot(new Vector2(0.78f + i * 0.035f, y), Large ? 0.017f : 0.012f, button);
            for (int i = 0; i < 4; i++)
                Line(new(.10f + i * .025f, y - .014f), new(.103f + i * .025f, y + .011f), Main.Darkened(.52f), .009f);
            if (!crt && Large)
            {
                Line(new(.20f, .944f), new(.27f, .944f), Black, .020f);
                Line(new(.235f, .928f), new(.235f, .960f), Black, .020f);
            }
        }
    }

    private void Scanlines()
    {
        int level = Level("scanlines");
        if (level == 0)
            return;
        int lines = Mathf.Clamp((int)(_side / 3.4f), 18, 95);
        for (int i = 0; i < lines; i++)
        {
            float y = 0.085f + i * 0.81f / lines;
            float edge = 0.067f + Mathf.Pow(Mathf.Abs(y - 0.5f) * 2, 3) * Level("curve") * 0.013f;
            Line(new(edge, y), new(1 - edge, y), new Color(Colors.Black, 0.085f * level), 0.0045f);
        }
    }

    private void Synthwave()
    {
        int palette = options.Choice("palette", 0, 3);
        var (sky, neon) = palette switch
        {
            1 => (new Color("0a2856"), new Color("5cfbfa")),
            2 => (new Color("551a3d"), new Color("ff853e")),
            _ => (Main, Secondary)
        };
        Gradient(sky.Darkened(.66f), sky, new Color("100e37"));
        var sun = new Vector2(Wide ? .76f : .61f, Large ? .34f : .41f);
        if (options.Enabled("stars"))
            for (int i = 0; i < (Compact ? 12 : 26); i++)
                Dot(new(.05f + Noise(i, 33) * .90f, .06f + Noise(i, 19) * .43f), .003f + .005f * Noise(i, 72), new Color(neon.Lightened(.66f), .74f));
        if (options.Enabled("sun"))
        {
            Dot(sun, .225f, new Color(neon, .16f));
            Dot(sun, .203f, neon.Lerp(new Color("ffca84"), .46f));
            for (int i = 0; i < 7; i++)
            {
                float radius = .203f * _side;
                float fraction = -.19f + i * .166f;
                float extent = radius * Mathf.Sqrt(1 - fraction * fraction) / _area.Size.X;
                float y = sun.Y + radius * fraction / _area.Size.Y;
                Line(new(sun.X - extent, y), new(sun.X + extent, y), sky, .004f + i * .004f);
            }
        }
        if (options.Enabled("mountains"))
            Shape(sky.Darkened(.48f), new(0, .59f), new(.15f, .47f), new(.25f, .54f), new(.33f, .46f), new(.49f, .59f),
                new(.63f, .52f), new(.76f, .57f), new(.88f, .47f), new(1, .56f), new(1, .69f), new(0, .69f));
        if (options.Enabled("grid"))
        {
            for (int i = -2; i <= 10; i++)
                Line(new(.52f + (i - 4) * .027f, .64f), new(i * .13f, 1), new Color(neon, .45f), .006f);
            for (int i = 0; i < 7; i++)
            {
                float y = .64f + .36f * Mathf.Pow(i / 7f, 2);
                Line(new(0, y), new(1, y), new Color(neon, .56f), .007f);
            }
        }
    }

    private void Steampunk()
    {
        Color material = Material();
        Gradient(material.Darkened(.50f), material.Darkened(.72f), new Color("261917"));
        if (options.Enabled("pipes"))
            for (int i = 0; i < (Wide ? 3 : 2); i++)
            {
                float x = .08f + i * .040f;
                Vector2[] route = [P(new(x,.98f)), P(new(x,.25f)), P(new(x+.13f,.14f)), P(new(.94f,.14f))];
                _canvas.DrawPolyline(route, Black, _side * .047f, true);
                _canvas.DrawPolyline(route, material, _side * .025f, true);
            }
        for (int i = 0; i < options.Choice("gears", 3, 6); i++)
        {
            var at = new Vector2(i % 2 == 0 ? .10f + i * .014f : .89f - i * .016f, .24f + i * .115f);
            Gear(at, (.12f - i * .009f) * (Compact ? .70f : 1), material.Lightened(i * .034f));
        }
        if (options.Enabled("rivets"))
            Rivets(material.Lightened(.25f));
        Grain(new Color("ead7b2", .22f), Level("wear") * 39);
    }

    private void Gear(Vector2 at, float radius, Color colour)
    {
        var points = new Vector2[48];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = Mathf.Tau * i / points.Length;
            points[i] = at + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius * _side / _area.Size * (i % 4 < 2 ? 1 : .76f);
        }
        Shape(colour, points);
        Dot(at, radius * .57f, colour.Darkened(.60f));
        Dot(at, radius * .23f, colour.Lightened(.22f));
    }

    private void Phantom()
    {
        Panel(Full, Secondary, 0);
        switch (Variant)
        {
            case 1:
                Shape(Main, new(.04f,.16f), new(.94f,.05f), new(.9f,.84f), new(.10f,.98f));
                Panel(new Rect2(.09f,.12f,.82f,.76f), new Color(Ink,.74f), .015f, .013f);
                break;
            case 2:
                for (int i = 0; i < 9; i++)
                {
                    float angle = i * Mathf.Tau / 9;
                    var center = new Vector2(.78f,.21f);
                    Shape(Main, center, center + new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*2,
                        center + new Vector2(Mathf.Cos(angle+.24f),Mathf.Sin(angle+.24f))*2);
                }
                break;
            case 3:
                for (int i = 0; i < 9; i++)
                    Shape(Main.Darkened(i*.052f), new(i*.15f-.28f,0), new(i*.15f-.21f,0), new(i*.15f+.28f,1), new(i*.15f+.21f,1));
                break;
            default:
                Shape(Main, new(0,.18f), new(1,0), new(.92f,.88f), new(0,1));
                break;
        }
        if (options.Enabled("paper"))
        {
            Shape(new Color(Ink,.88f), new(0,.84f), new(.26f,.88f), new(.20f,.95f), new(0,1));
            Shape(Main.Lightened(.20f), new(.73f,0), new(1,.1f), new(.87f,.20f));
        }
        if (options.Enabled("stars"))
        {
            Star(new(.16f,.77f), .089f, Ink, 5);
            Star(new(.86f,.23f), .064f, Ink, 5);
        }
    }

    private void DarkHour()
    {
        Gradient(Main.Darkened(.35f), Main, Main.Lerp(Secondary, Level("gradient") * .25f));
        float lean = .08f + Level("tilt") * .065f;
        switch (Variant)
        {
            case 1:
                if (options.Enabled("moon"))
                {
                    Dot(new(.73f,.28f), .16f, Secondary.Lightened(.38f));
                    Dot(new(.81f,.23f), .145f, Main);
                }
                Buildings(Main.Darkened(.70f));
                break;
            case 2:
                for (int i = 0; i < 6; i++)
                {
                    float x = i * .18f;
                    Shape(new Color(Secondary,.48f), new(x-.055f,.99f), new(x-.035f,.35f), new(x+.035f,.12f), new(x+.10f,.34f), new(x+.12f,.99f));
                    Line(new(x+.035f,.18f), new(x+.035f,.95f), new Color(Ink,.26f));
                }
                break;
            case 3:
                if (options.Enabled("bubbles"))
                    for (int i = 0; i < (Compact ? 8 : 22); i++)
                    {
                        var at = new Vector2(Noise(i, 76), Noise(i, 6));
                        float r = .009f + Noise(i, 7) * .030f;
                        _canvas.DrawArc(P(at), r*_side, 0, Mathf.Tau, 18, new Color(Ink,.35f), 1, true);
                    }
                for (int i = 0; i < 4; i++)
                    Line(new(0,.85f + i*.045f), new(1,.74f + i*.045f), new Color(Secondary, .38f), .022f);
                break;
            default:
                Shape(new Color(Secondary,.52f), new(lean,0), new(.57f,0), new(.34f,1), new(0,1));
                Shape(new Color(Secondary,.38f), new(1-lean,0), new(1,0), new(1,1), new(.61f,1));
                break;
        }
        if (options.Enabled("rules"))
        {
            Line(new(0,.96f), new(.41f,.96f-lean*.13f), new Color(Ink,.82f), .009f);
            Line(new(.40f,.96f-lean*.13f), new(1,.94f-lean*.13f), new Color(Ink,.82f), .009f);
            Line(new(0,.989f), new(1,.969f-lean*.13f), new Color(Ink,.34f), .009f);
        }
    }

    private void Fog()
    {
        Gradient(Main.Darkened(.27f), Main, Main.Lerp(Secondary,.39f));
        switch (Variant)
        {
            case 1:
                for (int i = 0; i < 19; i++)
                {
                    float x = i / 18f;
                    Line(new(x,0), new(x+.14f,1), new Color(Secondary,.45f), .013f);
                    Line(new(0,x), new(1,x+.14f), new Color(Black,.55f), .008f);
                }
                Grain(new Color("e9824a", .56f), Level("rust") * 65);
                Rivets(Secondary);
                break;
            case 2:
                var spot = new Vector2(.57f,.54f);
                for (int i = 12; i > 0; i--)
                    Dot(spot, i * (.026f + Level("beamSize") * .008f), new Color(Secondary, .034f * Level("beam")));
                break;
            case 3:
                Color square = Colour("square", "e3293d");
                for (int i = Level("glow"); i > 0; i--)
                    Dot(new(.52f,.61f), .18f + i * .068f, new Color(square,.08f));
                break;
            default:
                Buildings(Main.Darkened(.44f));
                Shape(new Color(Black,.44f), new(.43f,.56f), new(.54f,.56f), new(.87f,1), new(.14f,1));
                Line(new(.49f,.60f), new(.50f,1), new Color(Ink,.22f), .012f);
                break;
        }
        int mist = Level("mist");
        if (Variant == 0)
            for (int i = 0; i < mist * 12; i++)
                Dot(new(Noise(i,51),.22f + Noise(i,21)*.71f), .075f + Noise(i,49)*.18f, new Color(Secondary,.045f * mist));
        Grain(new Color(Ink,.32f), Level("grain") * 61);
    }

    private void Buildings(Color colour)
    {
        for (int i = 0; i < (Wide ? 12 : 8); i++)
        {
            float x = i * (Wide ? .086f : .129f);
            float y = .32f + Noise(i, 56) * .33f;
            Panel(new Rect2(x, y, .07f + Noise(i, 26) * .064f, 1 - y), colour, 0);
        }
    }

    private void Jewel()
    {
        var background = Colour("background", "301b56");
        Gradient(background, background.Lerp(Main,.38f), background.Darkened(.27f));
        if (Variant == 3)
        {
            Vector2[] heart = [new(.50f,.84f), new(.15f,.49f), new(.14f,.31f), new(.29f,.21f), new(.42f,.25f), new(.50f,.34f),
                new(.58f,.25f), new(.71f,.21f), new(.86f,.31f), new(.85f,.49f)];
            Shape(new Color(Main,.52f), heart);
            _canvas.DrawPolyline([.. heart.Append(heart[0]).Select(P)], Secondary, .015f*_side, true);
            Shape(new Color(Secondary,.29f), heart[0], heart[2], heart[5], heart[8]);
        }
        int crystals = options.Choice("crystals", 4, 9);
        int glow = Level("glow");
        for (int i = 0; i < crystals; i++)
        {
            var at = new Vector2(i % 2 == 0 ? .055f + Noise(i,30)*.17f : .945f-Noise(i,30)*.17f, .14f+Noise(i,83)*.72f);
            float r = (.055f+Noise(i,78)*.049f) * (Compact ? .70f : 1);
            var q = new Vector2(r*.58f, r*1.31f) * _side / _area.Size;
            if (glow > 0)
                Dot(at, r*(1+glow*.31f), new Color(Secondary,.085f*glow));
            Shape(Main, at-new Vector2(0,q.Y), at+new Vector2(q.X,0), at+new Vector2(0,q.Y), at-new Vector2(q.X,0));
            Shape(Secondary, at-new Vector2(0,q.Y), at, at-new Vector2(q.X,0));
            Shape(Secondary.Darkened(.36f), at+new Vector2(q.X,0), at+new Vector2(0,q.Y), at);
        }
        if (options.Enabled("stars"))
            for (int i = 0; i < (Compact ? 4 : 9); i++)
                Star(new(.08f+Noise(i,7)*.84f,.09f+Noise(i,16)*.83f), .014f+Noise(i,52)*.018f, new Color(Secondary.Lightened(.6f), .72f));
    }

    private void Characters()
    {
        if (Variant is not (1 or 2))
            return;
        int where = options.Choice("position", 0, 2);
        float y = where == 2 ? .01f : .77f;
        if (Variant == 1)
        {
            if (GridClockCharacterArt.Texture(GridClockCharacterArt.Chibi) is { } character)
                Texture(character, R(new Rect2(where == 1 ? .77f : .01f, y, .22f, .24f)), Colors.White);
        }
        else
        {
            int count = 1 + options.Choice("pebbles", 3, 7);
            float width = Mathf.Min(.13f, .67f / count);
            for (int index = 0; index < count; index++)
            {
                float x = where == 1 ? .96f - width * (index + 1) : .04f + width * index;
                if (GridClockCharacterArt.Texture(GridClockCharacterArt.Pebble(index, false)) is { } pebble)
                    Texture(pebble, R(new Rect2(x, y + (where == 2 ? 0 : .135f), width, .085f)), Colors.White);
            }
        }
    }
}
