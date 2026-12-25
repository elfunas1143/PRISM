using Godot;

/// <summary>XMB, after the PlayStation 3: the wave in the dark, the maker's name at its right and the light that grows with the orchestra.</summary>
public sealed class XmbIntro : ConsoleIntro
{
    public override float Length => 6.2f;
    public override float Leaving => 1.1f;
    public override float Volume => -8;
    private static float Bright(float t) => 0.2f * Ease(t, 1.3f, 2.1f) + 0.8f * Ease(t, 2.0f, 5.3f) - 0.72f * Ease(t, 5.6f, 6.3f);

    public override void Paint(IntroPen pen, float t)
    {
        pen.Fill(Colors.Black);
        float light = Bright(t);
        if (light <= 0)
            return;
        Vector2 half = pen.Half, low = new(half.X, half.Y);
        Color Lit(float r, float g, float b) => new(r * light, g * light, b * light);
        Color left = Lit(0.30f, 0.11f, 0.36f), middle = Lit(0.27f, 0.09f, 0.31f), dark = Lit(0.24f, 0.08f, 0.29f);
        pen.Quad(new(-half.X, -half.Y), new(0, -half.Y), Vector2.Zero, new(-half.X, 0), left, Lit(0.33f, 0.14f, 0.40f), middle, left);
        pen.Quad(new(0, -half.Y), new(half.X, -half.Y), new(half.X, 0), Vector2.Zero, Lit(0.33f, 0.14f, 0.40f), Lit(0.42f, 0.26f, 0.52f), Lit(0.34f, 0.13f, 0.38f), middle);
        pen.Quad(new(-half.X, 0), Vector2.Zero, new(0, low.Y), new(-half.X, low.Y), left, middle, Lit(0.36f, 0.16f, 0.41f), Lit(0.50f, 0.27f, 0.55f));
        pen.Quad(Vector2.Zero, new(half.X, 0), low, new(0, low.Y), middle, Lit(0.34f, 0.13f, 0.38f), dark, Lit(0.36f, 0.16f, 0.41f));
    }

    public override void Light(IntroPen pen, float t)
    {
        float light = Bright(t);
        if (light <= 0)
            return;
        pen.Glow(new(-pen.Half.X * 0.55f, pen.Half.Y), new Vector2(720, 330), new Color(0.75f, 0.45f, 0.8f, 0.34f * light));
        pen.Glow(new(pen.Half.X * 0.7f, -pen.Half.Y * 0.75f), new Vector2(620, 330), new Color(0.6f, 0.45f, 0.85f, 0.24f * light));
        const int threads = 46, joints = 56;
        var line = new Vector2[joints + 1];
        for (int thread = 0; thread < threads; thread++)
        {
            float part = thread / (threads - 1f), side = part * 2 - 1;
            for (int joint = 0; joint <= joints; joint++)
            {
                float x = -pen.Half.X + pen.Half.X * 2 * joint / joints;
                float spine = 34 + 66 * MathF.Sin(x * 0.0037f - t * 0.36f + 1.05f) + 12 * MathF.Sin(x * 0.0083f + t * 0.5f);
                float body = 34 * MathF.Sin(x * 0.0026f + t * 0.32f + 0.9f) + 9 * MathF.Sin(x * 0.006f - t * 0.7f);
                line[joint] = new(x, spine + side * body + 7 * MathF.Sin(x * 0.0105f + part * 6 + t * 0.9f));
            }
            float edge = 0.035f + 0.17f * MathF.Pow(Math.Abs(side), 6) + (thread % 9 == 0 ? 0.07f : 0);
            pen.Line(line, new Color(0.95f, 0.78f, 1, edge * (0.25f + 0.75f * light) * Ease(t, 1.3f, 1.9f)), thread % 9 == 0 ? 2.4f : 4.5f);
        }
    }

    public override void Front(IntroPen pen, float t) =>
        pen.Text("PRISM Computer Entertainment", new(292, 0), 27, Grey(1, 0.94f * Seen(t, 1.3f, 1.9f, 3.95f, 4.45f)), "Archivo", 500, 440);
}

/// <summary>Panel X, after the first Xbox: the green blob in the machine, the flash, and the X that falls back into place.</summary>
public sealed class PanelIntro : ConsoleIntro
{
    public override float Length => 8.7f;
    public override float Volume => -4;
    private const float Burst = 6.06f;
    private static ImageTexture X => IntroPen.Drawing("prism-x", () => """
        <defs><linearGradient id="u" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#3f7a3a"/><stop offset=".3" stop-color="#6f9a1c"/><stop offset=".62" stop-color="#4f7a14"/><stop offset="1" stop-color="#2c5f45"/></linearGradient>
        <linearGradient id="d" x1="0" y1="0" x2="0" y2="1"><stop offset=".3" stop-color="#b9c50a"/><stop offset=".55" stop-color="#8fae10"/><stop offset=".8" stop-color="#5a8a1e"/><stop offset="1" stop-color="#3b6b55"/></linearGradient></defs>
        <path d="M34 2C92 58 160 88 208 100C256 88 322 58 380 2C340 66 296 112 262 138C300 196 360 270 414 330C340 280 268 222 208 176C148 222 74 280 2 330C56 270 116 196 154 138C120 112 74 66 34 2Z" fill="url(#u)"/>
        <path d="M46 14C96 66 164 98 208 112C230 106 262 94 290 78C262 104 250 116 248 142C292 206 352 274 400 320C330 268 262 214 208 166C154 214 86 268 14 320C64 274 124 206 168 142C164 116 100 74 46 14Z" fill="url(#d)" opacity=".85"/>
        <path d="M34 2C92 58 160 88 208 100V112C164 98 96 66 46 14ZM154 138C116 196 56 270 2 330L14 320C64 274 124 206 168 142Z" fill="#3f6d1c" opacity=".7"/><path d="M208 100C256 88 322 58 380 2L290 78C262 94 230 106 208 112ZM262 138C300 196 360 270 414 330L400 320C352 274 292 206 248 142Z" fill="#2f5c22" opacity=".75"/>
        """, 416, 332);

    public override void Paint(IntroPen pen, float t)
    {
        pen.Fill(Colors.Black);
        if (t < Burst)
            Machine(pen, t);
        else
            Logo(pen, t);
    }

    private static void Machine(IntroPen pen, float t)
    {
        float light = Ease(t, 1.8f, 4.2f);
        if (light <= 0)
            return;
        // The camera rises: the turret below sinks and the one above comes in.
        float rise = Part(t, 1.9f, 5.4f), low = Mathf.Lerp(215, 372, rise), high = Mathf.Lerp(-470, -308, rise);
        for (int index = 0; index < 7; index++)
        {
            float drift = t * (18 + index * 5);
            pen.Glow(new(-620 + index * 205 + 40 * MathF.Sin(t * 0.7f + index), 120 * MathF.Sin(index * 2.3f) + drift * 0.3f), new Vector2(330, 210), new Color(0, 0.42f, 0.03f, 0.2f * light));
        }
        foreach (int side in new[] { -1, 1 })
        {
            Pipe(pen, new(side * 236, -430), new(side * 214, 430), 7, light * 0.55f);
            Pipe(pen, new(side * 590, -430), new(side * 668, 430), 13, light * 0.65f);
            for (int ring = 0; ring < 4; ring++)
            {
                Cable(pen, new(side * (330 + ring * 13), high + 10), 74 + ring * 15, 96 + ring * 16, side, light * (0.6f - ring * 0.1f));
                Cable(pen, new(side * (330 + ring * 13), low + 26), 74 + ring * 15, -84 - ring * 14, side, light * (0.5f - ring * 0.09f));
            }
            for (int ring = 0; ring < 5; ring++)
                Pipe(pen, new(side * 652, -40 + ring * 60 + rise * 90), new(side * 694, -48 + ring * 60 + rise * 90), 9, light * 0.4f);
        }
        Turret(pen, new(0, high), light, 1);
        Turret(pen, new(0, low), light, -1);
        // Great hoses pass in front, at the foot of the picture.
        foreach (int side in new[] { -1, 1 })
            for (int hose = 0; hose < 4; hose++)
                Tube(pen, Oval(new(side * (330 + hose * 118), 452 + hose % 2 * 26 + rise * 14), 118 - hose * 6, 116 + hose * 12, MathF.PI, MathF.Tau, 24), 46, light * (0.62f - hose * 0.08f), side * 0.9f);
    }

    private static void Pipe(IntroPen pen, Vector2 from, Vector2 to, float width, float light)
    {
        pen.Line([from, to], new Color(0.02f * light, 0.13f * light, 0.02f * light), width * 2.2f);
        pen.Line([from + new Vector2(width * 0.4f, 0), to + new Vector2(width * 0.4f, 0)], new Color(0.1f * light, 0.62f * light, 0.12f * light), width * 0.35f);
    }

    /// <summary>A round thing of metal: dark, with the light of one side running along it.</summary>
    private static void Tube(IntroPen pen, Vector2[] points, float thick, float light, float from = -1.9f)
    {
        var body = new Color[points.Length];
        var shine = new Color[points.Length];
        for (int index = 0; index < points.Length; index++)
        {
            var way = (points[Math.Min(index + 1, points.Length - 1)] - points[Math.Max(index - 1, 0)]).Orthogonal().Normalized();
            float lit = MathF.Pow(Math.Abs(way.Dot(Vector2.Right.Rotated(from))), 3), glint = MathF.Pow(Math.Max(0, MathF.Cos(index * 0.42f + from)), 6);
            body[index] = new Color((0.01f + 0.03f * lit) * light, (0.03f + 0.24f * lit) * light, (0.02f + 0.03f * lit) * light);
            shine[index] = new Color(0.16f * light, 0.78f * light, 0.2f * light, 0.12f + 0.45f * lit + 0.4f * glint);
        }
        pen.Line(points, Colors.Black, thick * 1.35f);
        pen.Line(points, body, thick);
        pen.Line(points, shine, thick * 0.24f);
    }

    private static void Cable(IntroPen pen, Vector2 at, float wide, float tall, int side, float light) =>
        Tube(pen, [.. Enumerable.Range(0, 25).Select(index => at + new Vector2(side * wide * MathF.Sin(MathF.PI * index / 24), -tall * MathF.Cos(MathF.PI * index / 24) * 0.5f))], 15, light, side * 0.5f);

    private static Vector2[] Oval(Vector2 middle, float wide, float tall, float from = 0, float to = MathF.Tau, int joints = 40)
    {
        var points = new Vector2[joints + 1];
        for (int index = 0; index <= joints; index++)
        {
            float turn = Mathf.Lerp(from, to, index / (float)joints);
            points[index] = middle + new Vector2(wide * MathF.Cos(turn), tall * MathF.Sin(turn));
        }
        return points;
    }

    private static void Turret(IntroPen pen, Vector2 at, float light, int facing)
    {
        if (light <= 0)
            return;
        Color Metal(float level, float alpha = 1) => new(0.06f * level * light, 0.62f * level * light, 0.08f * level * light, alpha);
        pen.Fan(at, Oval(at, 214, 136), Metal(0.2f), Metal(0.03f));
        (float Wide, float Tall, float Thick, float Level, float From)[] rings = [(206, 130, 22, 0.75f, 0.6f), (178, 110, 15, 1, 2.2f), (150, 92, 24, 0.7f, 1.1f), (120, 72, 13, 1, -0.4f), (98, 58, 17, 0.8f, 1.8f)];
        foreach (var ring in rings)
            Tube(pen, Oval(at + new Vector2(0, facing * (ring.Wide - 110) * 0.2f), ring.Wide, ring.Tall, joints: 60), ring.Thick, light * ring.Level, ring.From);
        // Teeth around the ring and the lights of its middle.
        for (int tooth = 0; tooth < 18; tooth++)
        {
            float turn = MathF.Tau * tooth / 18;
            var way = new Vector2(MathF.Cos(turn), MathF.Sin(turn) * 0.62f);
            pen.Line([at + way * 166, at + way * 214], Metal(0.1f + 0.35f * Math.Max(0, MathF.Cos(turn * 2 + 1))), 11);
        }
        var core = at + new Vector2(0, facing * 4);
        pen.Fan(core, Oval(core, 82, 50), Metal(0.42f), Metal(0.12f));
        for (int lamp = 0; lamp < 9; lamp++)
        {
            float turn = MathF.Tau * lamp / 8;
            var place = core + (lamp == 8 ? Vector2.Zero : new Vector2(50 * MathF.Cos(turn), 30 * MathF.Sin(turn)));
            pen.Dot(place, 7.5f, new Color(0.2f * light, 0.95f * light, 0.2f * light));
        }
    }

    private static Vector2[] Blob(float t, float size)
    {
        var rim = new Vector2[72];
        int beat = (int)MathF.Floor(t * 5.5f);
        float swing = t * 5.5f - beat, wild = Ease(t, 2.4f, 4.6f);
        for (int index = 0; index < rim.Length; index++)
        {
            float turn = MathF.Tau * index / rim.Length, reach = 1 + 0.06f * MathF.Sin(turn * 3 + t * 4.1f) + 0.07f * wild * MathF.Sin(turn * 5 - t * 6.3f);
            for (int arm = 0; arm < 3; arm++)
            {
                float way = Jumble(beat * 3 + arm) * MathF.Tau, near = Math.Max(0, MathF.Cos(turn - way));
                reach += (0.12f + 0.75f * wild) * Jumble(beat * 7 + arm + 50) * MathF.Pow(near, 9) * MathF.Sin(swing * MathF.PI);
            }
            rim[index] = new Vector2(MathF.Cos(turn), MathF.Sin(turn)) * size * reach;
        }
        return rim;
    }

    private static float Jumble(int seed)
    {
        float value = MathF.Sin(seed * 127.1f + 311.7f) * 43758.547f;
        return value - MathF.Floor(value);
    }

    public override void Light(IntroPen pen, float t)
    {
        if (t >= Burst)
            return;
        float heat = Ease(t, 2.6f, 5.2f), flash = MathF.Pow(Part(t, 5.05f, 6.0f), 1.7f), alive = Ease(t, 0.35f, 1.1f), pulse = 0.8f + 0.2f * MathF.Sin(t * 17);
        pen.Glow(Vector2.Zero, 110 + 120 * heat, new Color(0.18f, 0.75f, 0.1f, (0.35f + 0.6f * heat) * alive * pulse));
        pen.Glow(new(-120 * flash, 0), new Vector2(300 + 1500 * flash, 200 + 1000 * flash), new Color(0.4f, 0.86f, 0.28f, Math.Min(1, 0.3f * heat + 0.62f * flash)));
        if (flash <= 0)
            return;
        pen.Fill(new Color(0.28f, 0.5f, 0.2f, flash * 0.85f));
        pen.Glow(Vector2.Zero, 160 + 330 * flash, new Color(0.62f, 0.42f, 0.3f, Math.Min(1, flash * 1.3f)));
    }

    public override void Front(IntroPen pen, float t)
    {
        if (t < Burst)
        {
            float heat = Ease(t, 2.0f, 5.0f), alive = Ease(t, 0.35f, 1.1f);
            var skin = new Color(Mathf.Lerp(0.12f, 0.93f, heat), Mathf.Lerp(0.5f, 1, heat), Mathf.Lerp(0.12f, 0.72f, heat), alive);
            pen.Fan(Vector2.Zero, Blob(t, 46 + 8 * heat), skin.Lerp(new Color(1, 1, 1, alive), heat * 0.7f), skin, true);
            // The green planes that close in are what is left around the X, seen from very near.
            float close = Ease(t, 5.62f, 6.06f);
            if (close > 0)
            {
                Color plane = new(0.68f, 0.84f, 0.4f, 0.9f), deep = new(0.55f, 0.68f, 0.16f, 0.95f);
                float wide = pen.Half.X + 40, tall = pen.Half.Y + 40, x = Mathf.Lerp(wide + 160, 96, close), y = Mathf.Lerp(tall + 300, 96, MathF.Pow(close, 1.4f));
                foreach (int side in new[] { -1, 1 })
                {
                    pen.Fan(new(side * x, 0), [new(side * x, 0), new(side * (x + wide), -tall * 1.7f), new(side * (x + wide), tall * 1.7f)], plane, deep);
                    pen.Fan(new(0, side * y), [new(0, side * y), new(-wide * 1.5f, side * (y + tall * 1.4f)), new(wide * 1.5f, side * (y + tall * 1.4f))], plane, deep);
                }
            }
            return;
        }
    }

    private static void Logo(IntroPen pen, float t)
    {
        float fall = 1 - MathF.Pow(1 - Part(t, Burst, 6.42f), 2.4f), size = Mathf.Lerp(3.9f, 1, fall), hot = 1 - Ease(t, 6.1f, 6.7f);
        Vector2 at = new(0, Mathf.Lerp(-10, -134, fall));
        pen.Glow(at + new Vector2(70, -6) * size, new Vector2(150, 175) * size, new Color(0.62f, 0.6f, 0.7f, 0.62f));
        for (int echo = 3; echo >= 1 && fall < 1; echo--)
            pen.Picture(X, at, 332 * (size + echo * 0.16f * (1 - fall)), new Color(1, 1, 1, 0.22f));
        pen.Picture(X, at, 332 * size, new Color(1 + hot * 0.22f, 1 + hot * 0.22f, 1 + hot * 0.22f));
        float slide = Part(t, 6.42f, 6.66f);
        if (slide <= 0)
            return;
        float come = 1 - MathF.Pow(1 - slide, 2.2f), tall = Mathf.Lerp(330, 98, come);
        Vector2 word = new(0, Mathf.Lerp(390, 147, come));
        var green = new Color(0.36f, 0.66f, 0.12f);
        for (int echo = 4; echo >= 1 && slide < 1; echo--)
            pen.Picture(IntroLetters.Angular, word + new Vector2(0, echo * 12 * (1 - come)), tall * (1 + echo * 0.07f), green with { A = 0.26f });
        pen.Picture(IntroLetters.Angular, word, tall, green);
    }
}

/// <summary>Canales, after the Wii: the notice over black, the button that goes on by itself and the menu that lights up.</summary>
public sealed class WiiIntro(bool spanish) : ConsoleIntro
{
    private const float Click = 3.12f;
    public override float Length => 4.35f;
    public override float Leaving => 0.7f;
    public override float Volume => -5;
    public override float? Press(float time) => time < 2.95f ? 2.95f : null;

    public override void Paint(IntroPen pen, float t)
    {
        pen.Fill(Colors.Black);
        float seen = Seen(t, 0.25f, 0.7f, 3.4f, 3.75f);
        if (seen <= 0)
            return;
        const string face = "MPR-Bold";
        string title = spanish ? "ADVERTENCIA: SALUD Y SEGURIDAD" : "WARNING-HEALTH AND SAFETY";
        float wide = IntroPen.Measure(title, 50, face, 700);
        pen.Text(title, new(34, -262), 50, Grey(1, seen), face);
        Vector2 sign = new(-wide / 2 - 8, -262);
        var yellow = new Color(1, 0.94f, 0.1f, seen);
        pen.Quad(sign + new Vector2(0, -27), sign + new Vector2(0, -27), sign + new Vector2(30, 25), sign + new Vector2(-30, 25), yellow, true);
        pen.Quad(sign + new Vector2(-4, -11), sign + new Vector2(4, -11), sign + new Vector2(2.4f, 9), sign + new Vector2(-2.4f, 9), new Color(0, 0, 0, seen));
        pen.Dot(sign + new Vector2(0, 16), 3.6f, new Color(0, 0, 0, seen));
        string[] lines = spanish ? ["ANTES DE JUGAR, LEE EL MANUAL DE INSTRUCCIONES", "PARA OBTENER INFORMACIÓN IMPORTANTE", "SOBRE TU SALUD Y SEGURIDAD."]
            : ["BEFORE PLAYING, READ YOUR OPERATIONS", "MANUAL FOR IMPORTANT INFORMATION", "ABOUT YOUR HEALTH AND SAFETY."];
        for (int line = 0; line < lines.Length; line++)
            pen.Text(lines[line], new(0, -130 + line * 62), 39, Grey(0.94f, seen), face);
        pen.Text(spanish ? "También en" : "Also online at", new(0, 104), 28, Grey(0.94f, seen), face);
        pen.Text("PRISM", new(0, 160), 42, new Color(0.53f, 0.71f, 0.92f, seen), face, spacing: 3);
        float beat = t < 0.95f ? 0 : t < 2.95f ? 0.5f - 0.5f * MathF.Cos((t - 0.95f) * MathF.Tau / 1.9f) : 1, press = t > Click && t < Click + 0.16f ? 1.09f : 1;
        string before = spanish ? "Pulsa" : "Press", after = spanish ? "para continuar." : "to continue.";
        float first = IntroPen.Measure(before, 41, face, 700), last = IntroPen.Measure(after, 41, face, 700), all = first + last + 74, x = -all / 2;
        var ink = Grey(1, seen * beat);
        pen.Text(before, new(x + first / 2, 262), 41, ink, face);
        var ring = new Vector2(x + first + 37, 262);
        var rim = new Vector2[33];
        for (int index = 0; index < rim.Length; index++)
            rim[index] = ring + Vector2.Right.Rotated(MathF.Tau * index / 32) * 21 * press;
        pen.Line(rim, ink, 3.4f);
        pen.Text("A", ring, 29 * press, ink, face);
        pen.Text(after, new(x + first + 74 + last / 2, 262), 41, ink, face);
    }
}

/// <summary>Espiral, after the Dreamcast: the ball that bounces as the letters come up and then draws the spiral.</summary>
public sealed class SpiralIntro : ConsoleIntro
{
    public override float Length => 8.05f;
    public override float Leaving => 0.75f;
    public override float Volume => -12;
    private const string Name = "PRISM";
    private const float Size = 118, Base = 172;
    private static readonly Color Orange = new(0.925f, 0.29f, 0.02f);
    /// <summary>When the ball touches the ground: a letter comes up with each.</summary>
    private static readonly float[] Hops = [1.36f, 1.95f, 2.5f, 3.03f, 3.54f, 3.98f];
    /// <summary>The fall and the leap of the ball, measured on the original (seconds of its sound, units).</summary>
    private static readonly (float T, float X, float Y)[] Fall = [(0.5f, -515, -420), (0.65f, -479, -325), (0.72f, -443, -291), (0.78f, -412, -249), (0.85f, -395, -227), (0.92f, -352, -156), (0.98f, -326, -106), (1.05f, -314, -80), (1.12f, -291, -29), (1.18f, -272, 26), (1.25f, -255, 80), (1.32f, -242, 126), (1.36f, -238, 134)];
    private static readonly (float T, float X, float Y)[] Leap = [(3.98f, 249, 118), (4.05f, 252, 55), (4.12f, 245, -12), (4.18f, 233, -78), (4.25f, 220, -127), (4.32f, 197, -182), (4.38f, 166, -220), (4.45f, 137, -240), (4.52f, 117, -245), (4.58f, 102, -245), (4.65f, 84, -242), (4.72f, 70, -234), (4.78f, 57, -224), (4.85f, 42, -205), (4.92f, 27, -179), (4.98f, 12, -136), (5.05f, 0, -60), (5.1f, -4, -22)];
    private readonly float[] _wide = new float[Name.Length], _left = new float[Name.Length];

    public SpiralIntro()
    {
        float x = 0;
        for (int index = 0; index < Name.Length; index++)
        {
            _wide[index] = IntroPen.Measure(Name[index].ToString(), Size, "OpenSans", 500);
            _left[index] = x;
            x += _wide[index] + 5;
        }
        for (int index = 0; index < Name.Length; index++)
            _left[index] -= (x - 5) / 2;
    }

    private static Vector2 Along((float T, float X, float Y)[] path, float t)
    {
        int next = Array.FindIndex(path, point => point.T >= t);
        if (next <= 0)
            return next == 0 ? new(path[0].X, path[0].Y) : new(path[^1].X, path[^1].Y);
        var (a, b) = (path[next - 1], path[next]);
        float part = (t - a.T) / (b.T - a.T);
        return new(Mathf.Lerp(a.X, b.X, part), Mathf.Lerp(a.Y, b.Y, part));
    }

    private Vector2 Ball(float t)
    {
        if (t <= Hops[0])
            return Along(Fall, t);
        if (t >= Hops[^1])
            return Along(Leap, t);
        int hop = Array.FindLastIndex(Hops, at => at <= t);
        float part = (t - Hops[hop]) / (Hops[hop + 1] - Hops[hop]);
        Vector2 from = Ground(hop), to = Ground(hop + 1);
        return new(Mathf.Lerp(from.X, to.X, part), Mathf.Lerp(from.Y, to.Y, part) - (hop == 0 ? 118 : 88 - hop * 7) * 4 * part * (1 - part));
    }

    private Vector2 Ground(int hop) => hop == 0 ? new(-238, 134) : hop == Hops.Length - 1 ? new(249, 118) : new(_left[hop - 1] + _wide[hop - 1] + 16, 150);

    private static Vector2 Coil(float turn)
    {
        float part = turn / (MathF.Tau * 2.92f);
        float reach = Mathf.Lerp(13, 150, MathF.Pow(part, 0.94f)) * (1 + 0.035f * MathF.Sin(turn * 1.7f + 0.6f));
        float angle = turn + 0.95f;
        return new Vector2(4, -36) + new Vector2(MathF.Cos(angle) * reach, MathF.Sin(angle) * reach * 0.93f);
    }

    public override void Paint(IntroPen pen, float t)
    {
        pen.Fill(Colors.White);
        float gone = 1 - Ease(t, 8.0f, 8.6f);
        for (int index = 0; index < Name.Length; index++)
        {
            float since = t - Hops[index] - 0.06f;
            if (since <= 0)
                continue;
            // Up past its place, stretched, and down again until it settles.
            float rise = Math.Min(1, since / 0.26f), up = 1 - (1 - rise) * (1 - rise), sway = since < 0.26f ? 0 : MathF.Exp(-(since - 0.26f) * 7) * MathF.Sin((since - 0.26f) * 15);
            float tall = Mathf.Lerp(0.72f, 1.2f, up) - (since < 0.26f ? 0 : 0.2f * (1 - MathF.Exp(-(since - 0.26f) * 9))) - 0.2f * sway;
            float y = Mathf.Lerp(150, 0, up);
            // Its foot stays on the line; what is under it is not seen yet.
            pen.Text(Name[index].ToString(), new(_left[index] + _wide[index] / 2, Base + y - Size * 0.36f * tall), Size, new Color(0, 0, 0, gone), "OpenSans", 500, 0, 0, tall);
        }
        if (t < 4.6f)
            pen.Box(new Rect2(-400, Base + 26, 800, 200), Colors.White);
        float drawn = Part(t, 5.1f, 6.13f);
        if (drawn > 0)
        {
            int joints = Math.Max(2, (int)(drawn * 190));
            var line = new Vector2[joints + 1];
            for (int index = 0; index <= joints; index++)
                line[index] = Coil(MathF.Tau * 2.92f * drawn * index / joints);
            var ink = Orange with { A = gone };
            pen.Line(line, ink, 17);
            if (gone >= 1)
            {
                pen.Dot(line[0], 8.5f, ink);
                pen.Dot(line[^1], 8.5f, ink);
            }
        }
        if (t > 0.5f && drawn < 1)
        {
            var at = drawn > 0 ? Coil(MathF.Tau * 2.92f * drawn) : Ball(t);
            var before = drawn > 0 ? at : Ball(t - 0.025f);
            pen.Glow((at + before) / 2, 27, new Color(1, 0.45f, 0.15f, 0.75f));
            pen.Dot(at, 14, new Color(0.97f, 0.38f, 0.08f));
        }
    }
}

/// <summary>Plaza, after the Wii U: its name still over white, with the melody.</summary>
public sealed class PlazaIntro : ConsoleIntro
{
    public override float Length => 3.1f;
    public override float Volume => -6;

    public override void Paint(IntroPen pen, float t)
    {
        pen.Fill(Colors.Black);
        pen.Fill(new Color(1, 1, 1, Ease(t, 0, 0.25f)));
        float seen = Ease(t, 0.18f, 0.5f);
        const float size = 168;
        var grey = new Color(0.55f, 0.56f, 0.58f, seen);
        float wide = IntroPen.Measure("PRIS", size, "MPR-Bold", 700), all = wide + 22 + 138, x = -all / 2;
        pen.Text("PRIS", new(x + wide / 2, 0), size, grey, "MPR-Bold");
        // The last letter is cut out of a blue square, as its U was.
        pen.Picture(IntroPen.Drawing("prism-plaza", () => """<rect width="138" height="138" rx="32" fill="#009ac7"/><path d="M34 106V34H46L69 70L92 34H104V106" fill="none" stroke="#fff" stroke-width="17" stroke-linejoin="round" stroke-linecap="round"/>""", 138, 138),
            new Vector2(x + wide + 22 + 69, 0), 138, new Color(1, 1, 1, seen));
    }
}

/// <summary>Burbujas, after the PS Vita: the white mark over black and its notice. That console starts in silence.</summary>
public sealed class BubblesIntro(bool spanish) : ConsoleIntro
{
    public override float Length => 7.3f;
    public override void Paint(IntroPen pen, float t)
    {
        pen.Fill(Colors.Black);
        pen.Picture(IntroLetters.StandingWhite, Vector2.Zero, 190, Grey(1, Seen(t, 0.3f, 0.65f, 3.35f, 3.7f)));
        float seen = Seen(t, 4.2f, 4.45f, 6.95f, 7.25f);
        string[] lines = spanish
            ? ["ADVERTENCIA:", "ANTES DE USAR PRISM, LEE LA DOCUMENTACIÓN", "DEL PRODUCTO PARA OBTENER INFORMACIÓN", "IMPORTANTE SOBRE TU SALUD Y", "SEGURIDAD."]
            : ["WARNING:", "BEFORE USING PRISM, READ PRODUCT", "DOCUMENTATION FOR IMPORTANT", "INFORMATION ABOUT YOUR HEALTH AND", "SAFETY."];
        float left = -lines.Max(line => IntroPen.Measure(line, 44, "Archivo", 700)) / 2;
        for (int line = 0; line < lines.Length; line++)
            pen.Text(lines[line], new(left + IntroPen.Measure(lines[line], 44, "Archivo", 700) / 2, -116 + line * 58), 44, Grey(1, seen), "Archivo", 700);
    }
}
