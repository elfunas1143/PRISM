using Godot;
using ProjectLauncher.Core;

internal sealed partial class GridAnalogFace
{
    private static readonly int[] PebblePositions = [0, 3, 6, 9, 1, 4, 7, 10, 2, 5, 8, 11];
    private static readonly string[] QuarterNumerals = ["12", "", "", "3", "", "", "6", "", "", "9", "", ""];

    private void DrawTheme(Control face, Rect2 area, Font font, GridClockThemeOptions theme)
    {
        int variant = preview ? theme.Selected : theme.Variant(_time);
        var art = new GridClockThemeArt(face, area, theme, _time, variant, reduceMotion, analogFace: true);
        art.Background(true);
        Rect2 dialArea = theme.Theme == GridClockTheme.Fog && variant == 3
            ? new Rect2(area.GetCenter() - Vector2.One * Mathf.Min(area.Size.X, area.Size.Y) * 0.355f, Vector2.One * Mathf.Min(area.Size.X, area.Size.Y) * 0.71f)
            : area;
        var dial = new Dial(face, dialArea, font);
        Color hands = new(theme.Colour("hands", GridClockThemeArt.HandColour(theme.Theme, variant)));
        Color second = new(theme.Colour("seconds", GridClockThemeArt.SecondColour(theme.Theme, variant)));
        bool showNumbers = theme.Enabled("numbers");
        switch (theme.Theme)
        {
            case GridClockTheme.DarkHour:
                DarkDial(dial, art, font, theme, variant, showNumbers);
                break;
            case GridClockTheme.Fog:
                FogDial(dial, art, theme, variant, showNumbers);
                break;
            case GridClockTheme.Jewel:
                JewelDial(dial, art, theme, variant, showNumbers);
                break;
        }
        bool blade = theme.Theme == GridClockTheme.DarkHour && theme.Choice("handStyle", 0, 1) == 1;
        bool gem = theme.Theme == GridClockTheme.Jewel && variant == 0;
        if (blade || gem)
        {
            FacetedHands(dial, hands, second, blade, theme.Enabled("reflections"));
            return;
        }
        bool pointed = (theme.Theme == GridClockTheme.DarkHour && variant < 3) || (theme.Theme == GridClockTheme.Fog && variant == 1);
        float width = variant == 3 || theme.Theme == GridClockTheme.Fog && variant == 2 ? 0.030f : 0.046f;
        DrawHands(dial, hands, second, width, 0, pointed, theme.Theme == GridClockTheme.Fog && theme.Choice("wear", 1, 2) < 2);
        if (theme.Theme == GridClockTheme.Fog && variant < 2)
        {
            int wear = theme.Choice("wear", 1, 2);
            float hour = (_time.Hour + _time.Minute / 60f) / 12;
            var radial = Direction(hour);
            for (int index = 0; index < wear + 1; index++)
            {
                var at = radial * (0.18f + index * 0.09f);
                var mark = variant == 1 ? new Color(0.08f, 0.05f, 0.04f, 0.65f) : new Color(0.73f, 0.76f, 0.68f, 0.55f);
                dial.Line(at - radial.Orthogonal() * 0.018f, at + radial.Orthogonal() * 0.023f, mark, 0.008f);
            }
        }
    }

    private void DarkDial(Dial dial, GridClockThemeArt art, Font font, GridClockThemeOptions theme, int variant, bool showNumbers)
    {
        Color ring = new(variant switch { 1 => "7da776", 2 => "a8a077", 3 => "a6ecfb", _ => "39b1ff" });
        var ink = new Color(variant switch { 1 => "cceba6", 2 => "e5d5a2", _ => "f2f9ff" });
        dial.Circle(Vector2.Zero, 0.965f, new Color(0.01f, 0.04f, 0.08f, variant == 3 ? 0.32f : 0.45f));
        if (theme.Enabled("rim"))
        {
            dial.Arc(0.966f, 0, 1, new Color(ring, 0.81f), variant == 2 ? 0.075f : 0.043f);
            dial.Arc(0.913f, -0.14f, 0.63f, ring.Lightened(0.30f), 0.011f);
            if (variant == 2)
                for (int index = 0; index < 8; index++)
                    dial.Rivet(Direction(index / 8f + 0.063f) * 0.948f, ring.Darkened(0.22f));
        }
        if (variant == 1 && theme.Enabled("moon"))
        {
            if (theme.Enabled("moonPhase", false))
                dial.Moon(new Vector2(0, -0.32f), 0.168f, MoonPhase(_time), new Color("162e23"));
            else
                art.Crescent(new Vector2(0.5f, 0.35f), 0.08f, new Color("d3efa0"), new Color("17382b"));
        }
        dial.Scale(ink, !showNumbers ? null : variant switch { 2 => Roman, 3 => QuarterNumerals, _ => Arabic },
            font: variant is 1 or 2 ? GridClockThemeArt.Serif : variant == 0 ? GridClockThemeArt.Slant : null,
            numeralsSize: variant == 0 ? 0.25f : 0.219f);
        if (options.ShowDate)
            art.AnalogDate(font, culture, ink);
    }

    private static void FogDial(Dial dial, GridClockThemeArt art, GridClockThemeOptions theme, int variant, bool showNumbers)
    {
        var ink = new Color(variant switch { 0 => "2b3935", 1 => "f1d7af", _ => "f5f2dd" });
        Color rim = variant == 1 ? new Color("956a4d") : new Color("52665c");
        if (variant < 2 && theme.Enabled("rim"))
        {
            dial.Arc(0.965f, 0, 1, rim.Darkened(0.26f), 0.091f);
            dial.Arc(0.946f, 0.02f, 0.72f, rim.Lightened(0.20f), 0.016f);
            if (variant == 1)
                for (int index = 0; index < 8; index++)
                    dial.Rivet(Direction(index / 8f + 0.068f) * 0.944f, rim);
        }
        if (variant == 2)
        {
            for (int index = 0; index < 12; index++)
            {
                var radial = Direction(index / 12f);
                var at = radial * 0.87f;
                float light = art.BeamLightAt((dial.Point(at) - dial.Area.Position) / dial.Area.Size);
                dial.Line(radial * 0.81f, radial * 0.90f, new Color(ink, light), 0.022f);
                if (showNumbers)
                    dial.Label(Arabic[index], radial * 0.68f, 0.32f, 0.22f, new Color(ink, Mathf.Min(1, light + 0.14f)), GridClockThemeArt.Serif);
            }
            return;
        }
        dial.Scale(ink, variant == 3 || !showNumbers ? null : variant == 1 ? Roman : Arabic,
            font: GridClockThemeArt.Serif, numeralsSize: 0.215f);
    }

    private void JewelDial(Dial dial, GridClockThemeArt art, GridClockThemeOptions theme, int variant, bool showNumbers)
    {
        Color main = art.Jewel;
        bool light = variant is 1 or 2;
        Color ink = light ? new Color("573776") : main.Lerp(new Color("f4e5ff"), 0.76f);
        Color surface = light ? main.Lerp(new Color("fbecff"), 0.79f) : new Color(variant == 3 ? "211438" : "301b4d");
        dial.Circle(Vector2.Zero, variant == 3 ? 0.877f : 0.977f, main.Darkened(0.31f));
        dial.Circle(Vector2.Zero, variant == 3 ? 0.797f : 0.918f, surface);
        if (theme.Enabled("reflections"))
            dial.Arc(variant == 3 ? 0.86f : 0.952f, -0.19f, 0.25f, new Color(Colors.White, 0.65f), 0.022f);
        if (variant == 1)
            art.Bijou(new Vector2(0.50f, 0.54f), 0.255f);
        int pebbles = 4 + theme.Choice("pebbles", 0, 8);
        bool reacts = theme.Enabled("reactions") && !reduceMotion;
        for (int index = 0; index < 12; index++)
        {
            float turn = index / 12f;
            var at = Direction(turn);
            if (variant is 0 or 3)
            {
                var crystalAt = dial.Point(at * (variant == 0 ? 0.83f : 0.70f));
                var local = (crystalAt - dial.Area.Position) / dial.Area.Size;
                art.Crystal(local, index % 3 == 0 ? 0.104f : 0.072f, main, turn * Mathf.Tau);
            }
            else if (variant == 2 && Array.IndexOf(PebblePositions, index) < pebbles)
            {
                var rockAt = dial.Point(at * 0.79f);
                var local = (rockAt - dial.Area.Position) / dial.Area.Size;
                bool near = reacts && (Nearby(turn, (_time.Hour + _time.Minute / 60f) / 12) ||
                    Nearby(turn, (_time.Minute + Seconds / 60f) / 60) || options.ShowSecondHand && Nearby(turn, Seconds / 60));
                art.Pebble(local, 0.105f, index, near);
            }
            else
                dial.Line(at * 0.80f, at * 0.90f, ink, 0.023f);
            if (variant is 0 or 1 && showNumbers)
                dial.Label(Arabic[index], at * 0.65f, 0.32f, 0.20f, ink);
        }
        static bool Nearby(float target, float hand)
        {
            float distance = Mathf.Abs(target - hand % 1);
            return Mathf.Min(distance, 1 - distance) < 0.029f;
        }
    }

    private void FacetedHands(Dial dial, Color hands, Color second, bool blade, bool reflections)
    {
        Draw((_time.Hour + _time.Minute / 60f) / 12, 0.49f, 0.088f);
        Draw((_time.Minute + Seconds / 60f) / 60, 0.68f, 0.067f);
        if (options.ShowSecondHand)
            dial.Hand(Seconds / 60, 0.77f, 0.022f, second, 0, false, false);
        dial.Polygon(second, new(0, -0.065f), new(0.065f, 0), new(0, 0.065f), new(-0.065f, 0));

        void Draw(float turn, float length, float width)
        {
            var direction = Direction(turn);
            var cross = direction.Orthogonal() * width;
            var shoulder = direction * (blade ? 0.13f : 0.22f);
            dial.Polygon(hands, -direction * 0.10f, shoulder - cross, direction * length, shoulder + cross);
            if (reflections || blade)
                dial.Polygon(hands.Lightened(0.40f), -direction * 0.075f, shoulder + cross, direction * length);
            if (blade)
                dial.Line(direction * 0.075f - cross * 1.35f, direction * 0.075f + cross * 1.35f, second, 0.031f);
        }
    }
}
