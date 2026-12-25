using Godot;

/// <summary>Espectro, after the first PlayStation: the diamond over grey, and the two standing letters over black.</summary>
public sealed class SpectrumIntro : ConsoleIntro
{
    public override float Length => 14.9f;
    public override float Volume => -9;
    private static readonly Color Red = new(0.72f, 0.03f, 0), Gold = new(0.73f, 0.53f, 0), Ink = new("0b2148");

    public override void Paint(IntroPen pen, float t)
    {
        pen.Fill(Colors.Black);
        if (t < 8.86f)
        {
            pen.Fill(Grey(0.705f * Part(t, 1.45f, 2.6f) * (1 - Part(t, 8.56f, 8.8f))));
            if (t < 2.62f || t > 8.56f)
                return;
            Diamond(pen, Part(t, 2.86f, 3.62f));
            if (t < 3.64f)
                return;
            pen.Picture(IntroLetters.Diamond, new(0, -278), 78, Colors.White);
            pen.Text("COMPUTER", new(0, 258), 57, Ink, "Archivo", 420, 366);
            pen.Text("ENTERTAINMENT", new(0, 304), 39, Ink, "Archivo", 480, 366);
            return;
        }
        // The colours come one after another, as the console lit them.
        float light = Ease(t, 8.86f, 9.26f);
        pen.Picture(IntroLetters.Standing, new(0, -139), 332, new Color(light, light, light, Ease(t, 8.82f, 8.95f)));
        pen.Text("PRISM", new(0, 72), 82, Grey(0.93f, Ease(t, 9.36f, 9.95f)), "Share-Regular", spacing: 2);
        if (t < 9.32f)
            return;
        pen.Text("Licensed by", new(0, 159), 25, Grey(0.72f), "MPLUS1p-Regular", spacing: 2);
        pen.Text("PRISM Computer Entertainment Inc.", new(0, 193), 25, Grey(0.72f), "MPLUS1p-Regular", spacing: 2);
        pen.Text("PRISM", new(0, 259), 25, Grey(0.72f), "MPLUS1p-Regular", spacing: 4);
    }

    private static void Diamond(IntroPen pen, float part)
    {
        Vector2 at = new(0, -11), wide = new(194, 0), tall = new(0, 213);
        pen.Quad(at - tall, at + new Vector2(0.5f, 0), at + tall, at - wide, Gold, Gold, Gold, Red);
        pen.Quad(at - tall, at + wide, at + tall, at - new Vector2(0.5f, 0), Gold, Red, Gold, Gold);
        pen.Line([at - tall, at + wide, at + tall, at - wide, at - tall], [Gold, Red, Gold, Red, Gold], 1.5f);
        if (part <= 0)
            return;
        // Two triangles slide in from the corners and leave the S between them.
        float seen = Math.Min(1, part * 1.6f);
        Vector2 corner = new Vector2(-168, -14).Lerp(new(-71, -80), part), top = new Vector2(-70, -118).Lerp(new(5, -156), part), middle = new Vector2(-52, 74).Lerp(new(4, -4), part);
        foreach (int side in new[] { 1, -1 })
            pen.Quad(at + corner * side, at + top * side, at + middle * side, at + middle * side, Red with { A = seen }, Gold with { A = seen }, Gold with { A = seen }, Gold with { A = seen });
        Vector2 edge = new(10 * part, 8 * part);
        foreach (int side in new[] { 1, -1 })
            pen.Quad(at + corner * side, at + middle * side, at + (middle + edge) * side, at + corner * side, new Color(0.9f, 0.62f, 0.04f, 0.75f * seen), new Color(0.9f, 0.62f, 0.04f, 0.75f * seen), new Color(0.9f, 0.6f, 0, 0), new Color(0.9f, 0.6f, 0, 0));
    }
}

/// <summary>Torres, after the PlayStation 2: the city of towers from above, the dive into the blue and the name out of a haze.</summary>
public sealed class TowersIntro : ConsoleIntro
{
    public override float Length => 10.7f;
    public override float Volume => -6;
    private const float Word = 8.94f;
    /// <summary>The tops as the original shows them: place and brightness.</summary>
    private static readonly (float X, float Y, float Light)[] Tops =
    [
        (-62, -188, 0.42f), (-155, -129, 0.34f), (-200, -25, 0.44f), (59, 3, 0.62f), (-245, 76, 0.3f), (-278, 135, 0.24f), (-87, 121, 1), (-129, 172, 0.5f), (121, 104, 0.5f), (25, 217, 0.72f),
        (270, -17, 0.24f), (208, -65, 0.14f), (222, 146, 0.22f), (267, 186, 0.13f), (118, 200, 0.08f), (-340, 40, 0.07f), (330, 90, 0.07f), (-20, -300, 0.09f), (150, -190, 0.08f), (-330, 230, 0.06f), (380, 250, 0.06f), (-420, -120, 0.05f)
    ];

    public override void Paint(IntroPen pen, float t)
    {
        pen.Fill(new Color(0.02f, 0.02f, 0.024f));
        float seen = Ease(t, 0, 0.35f) * (1 - Ease(t, 4.05f, 4.75f));
        if (seen <= 0)
            return;
        var (dive, turn) = Camera(t);
        // Each tower goes down into the dark: its sides are lost in the blue.
        foreach (var top in Tops.OrderBy(top => top.Light))
        {
            float deep = Mathf.Lerp(1.5f, 1, top.Light), near = deep - dive * 0.78f;
            if (near < 0.12f)
                continue;
            float grow = deep / near, foot = deep / (near + 1.5f);
            Vector2 Turned(Vector2 point) => (point - Aim(dive)).Rotated(turn);
            var world = new Vector2(top.X, top.Y);
            float half = 22.5f * (0.85f + 0.2f * top.Light), fade = seen * Math.Clamp((near - 0.12f) * 5, 0, 1);
            var up = new Vector2[4];
            var down = new Vector2[4];
            for (int corner = 0; corner < 4; corner++)
            {
                var point = Turned(world + new Vector2(half, half).Rotated(MathF.PI / 2 * corner + 0.12f));
                (up[corner], down[corner]) = (point * grow, point * foot);
            }
            var side = new Color(0.1f, 0.15f, 0.42f, 0.3f * top.Light * fade * (0.4f + dive));
            for (int corner = 0; corner < 4; corner++)
                pen.Quad(up[corner], up[(corner + 1) % 4], down[(corner + 1) % 4], down[corner], side, side, side with { A = 0 }, side with { A = 0 });
            float haze = 0.75f + 0.25f * MathF.Sin(t * 0.8f + top.X);
            Color lit = new(0.72f * top.Light * haze, 0.78f * top.Light * haze, 0.95f * top.Light * haze, fade), dim = new(lit.R * 0.72f, lit.G * 0.72f, lit.B * 0.78f, fade);
            pen.Quad(up[0], up[1], up[2], up[3], lit, dim, lit, dim);
            pen.Line([up[0], up[1], up[2], up[3], up[0]], dim, 1.2f);
        }
    }

    private static Vector2 Aim(float dive) => new(-60 * dive, -20 * dive);
    private static (float Dive, float Turn) Camera(float t)
    {
        float dive = MathF.Pow(Part(t, 2.55f, 4.75f), 1.9f);
        return (dive, -0.05f - t * 0.018f - dive * 1.15f);
    }

    public override void Light(IntroPen pen, float t)
    {
        float seen = Ease(t, 0, 0.35f) * (1 - Ease(t, 4.05f, 4.75f));
        if (seen > 0)
        {
            var (dive, turn) = Camera(t);
            float grow = 1 / (1 - dive * 0.72f);
            for (int cloud = 0; cloud < 9; cloud++)
            {
                var at = new Vector2(-90 + 130 * MathF.Cos(cloud * 2.4f + t * 0.12f), -40 + 120 * MathF.Sin(cloud * 1.7f - t * 0.1f)).Rotated(turn) * grow;
                pen.Glow(at, (150 + 34 * (cloud % 4)) * grow, new Color(0.02f, 0.07f, 0.62f, 0.23f * seen));
            }
            // The glass cubes turning in the middle.
            for (int cube = 0; cube < 7; cube++)
            {
                float spin = t * (0.35f + cube * 0.07f) + cube * 1.3f;
                var at = (new Vector2(-70 + 62 * MathF.Cos(cube * 0.9f + t * 0.2f), -72 + 44 * MathF.Sin(cube * 1.4f + t * 0.17f)) - Aim(dive)).Rotated(turn) * grow;
                float size = (22 + cube % 3 * 7) * grow;
                var face = new Color(0.1f, 0.14f, 0.4f, 0.17f * seen);
                Vector2 a = Vector2.Right.Rotated(spin) * size, b = Vector2.Up.Rotated(spin * 0.8f) * size * 0.8f, c = new Vector2(0.5f, 0.6f).Rotated(spin * 0.4f) * size;
                pen.Quad(at + a, at + b, at - a, at - b, face, face with { A = 0.05f * seen }, face, face with { A = 0.05f * seen });
                pen.Quad(at + a, at + a + c, at - b + c, at - b, face with { A = 0.04f * seen }, face, face with { A = 0.04f * seen }, face);
            }
            // Four lights that leave a trail.
            Color[] colours = [new(1, 0.12f, 0.16f), new(0.1f, 1, 0.2f), new(0.45f, 0.2f, 1), new(0.25f, 0.5f, 1)];
            for (int spark = 0; spark < colours.Length; spark++)
            {
                Vector2 Where(float when) => (new Vector2(-40 + (170 + spark * 30) * MathF.Cos(when * (0.75f + spark * 0.13f) + spark * 1.9f), -10 + (110 + spark * 18) * MathF.Sin(when * (0.95f - spark * 0.11f) + spark * 2.6f)) - Aim(dive)).Rotated(turn) * grow;
                var trail = new Vector2[20];
                var inks = new Color[20];
                for (int index = 0; index < trail.Length; index++)
                    (trail[index], inks[index]) = (Where(t - index * 0.03f), colours[spark] with { A = 0.5f * seen * (1 - index / 19f) });
                pen.Line(trail, inks, 1.8f * grow);
                pen.Glow(trail[0], 13 * grow, colours[spark] with { A = 0.95f * seen });
            }
            pen.Glow(Vector2.Zero, 900 * dive, new Color(0.02f, 0.05f, 0.4f, 0.7f * dive * seen));
        }
        float come = Part(t, Word, Word + 0.34f);
        if (come <= 0 || come >= 1)
            return;
        // The name gathers from blue pieces of light on both sides.
        for (int piece = 0; piece < 9; piece++)
        {
            float x = (piece - 4) * 62 * Mathf.Lerp(1.5f, 1, come);
            pen.Glow(new(x + 14 * MathF.Sin(piece * 3), 7 * MathF.Cos(piece * 5)), new Vector2(66 - 24 * come, 44 - 14 * come), new Color(0.25f, 0.42f, 1, 0.75f * MathF.Sin(come * MathF.PI)));
        }
        for (int echo = 1; echo <= 4; echo++)
            pen.Text("PRISM", Vector2.Zero, 106 * (1 + echo * 0.16f * (1 - come)), new Color(0.08f, 0.1f, 0.95f, 0.5f * MathF.Sin(come * MathF.PI)), "Share-Regular", spacing: 6);
    }

    public override void Front(IntroPen pen, float t)
    {
        pen.Text("PRISM Computer Entertainment", new(0, 6), 41, Grey(1, 0.96f * Seen(t, 0.72f, 1.1f, 2.4f, 2.75f)), "Archivo", 700, 588);
        pen.Text("PRISM", Vector2.Zero, 106, Grey(1, Ease(t, Word + 0.16f, Word + 0.36f) * (1 - Ease(t, 10.75f, 11.2f))), "Share-Regular", spacing: 6);
    }
}

/// <summary>Cubo, after the GameCube: the little cube that rolls over the big one leaving its track, and falls inside.</summary>
public sealed class CubeIntro : ConsoleIntro
{
    public override float Length => 5.9f;
    public override float Volume => -5;
    private const float Side = 72.5f, Start = 0.46f, Step = 0.2f, Fly = Start + Step * 15, Drop = 3.95f, Hit = 4.07f;
    private static readonly Vector2 Middle = new(2, -88);
    private static readonly Color Track = new(0.365f, 0.305f, 0.73f);
    private static readonly (Vector3 At, Vector3 Up)[] Path =
    [
        .. Tiles(Vector3.Up, new(1.5f, 3, 0.5f), new(0.5f, 3, 0.5f), new(0.5f, 3, 1.5f), new(0.5f, 3, 2.5f)),
        .. Tiles(Vector3.Back, new(0.5f, 2.5f, 3), new(0.5f, 1.5f, 3), new(0.5f, 0.5f, 3), new(1.5f, 0.5f, 3), new(2.5f, 0.5f, 3)),
        .. Tiles(Vector3.Right, new(3, 0.5f, 2.5f), new(3, 0.5f, 1.5f), new(3, 0.5f, 0.5f), new(3, 1.5f, 0.5f), new(3, 2.5f, 0.5f), new(3, 1.5f, 0.5f), new(3, 1.5f, 1.5f))
    ];
    private static IEnumerable<(Vector3, Vector3)> Tiles(Vector3 up, params Vector3[] places) => places.Select(place => (place, up));

    private static Vector2 Seen(Vector3 point) => new Vector2((point.X - point.Z) * 0.8660254f, (point.X + point.Z) * 0.5f - point.Y) * Side;

    private static ImageTexture Mark => IntroPen.Drawing("prism-cube", () => """
        <defs><linearGradient id="t" x1="0" y1=".6" x2="1" y2=".4"><stop offset="0" stop-color="#ffffff"/><stop offset=".3" stop-color="#b9b0e0"/><stop offset=".6" stop-color="#7f73c4"/><stop offset="1" stop-color="#cfc8ee"/></linearGradient>
        <linearGradient id="l" x1="0" y1="0" x2=".9" y2="1"><stop offset="0" stop-color="#6c5fc4"/><stop offset=".35" stop-color="#5a4db0"/><stop offset=".7" stop-color="#8d82d2"/><stop offset="1" stop-color="#b8b0e2"/></linearGradient>
        <linearGradient id="r" x1="0" y1=".9" x2="1" y2="0"><stop offset="0" stop-color="#6a5db8"/><stop offset=".3" stop-color="#2e2270"/><stop offset=".6" stop-color="#4a3d9a"/><stop offset="1" stop-color="#6f64ae"/></linearGradient>
        <linearGradient id="c" x1=".5" y1="0" x2=".5" y2="1"><stop offset="0" stop-color="#8f86cc"/><stop offset="1" stop-color="#ffffff"/></linearGradient>
        <linearGradient id="k" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#9a90dc"/><stop offset="1" stop-color="#5b4eb4"/></linearGradient></defs>
        <path d="M177 4L307 82L255 119L177 72L59 139L4 107Z" fill="url(#t)"/><path d="M177 72L255 119L255 124L177 78L59 145V139Z" fill="#8d84c8" opacity=".8"/>
        <path d="M4 107L59 139V282L177 352V420L4 316Z" fill="url(#l)"/><path d="M4 107V316" stroke="#a79fdc" stroke-width="2" fill="none"/>
        <path d="M352 104V316L177 420V352L297 284V209L260 232V262L177 309V212Z" fill="url(#r)"/><path d="M59 282L177 352L297 284" stroke="#f2f0ff" stroke-width="4" fill="none"/>
        <path d="M177 114L257 161L177 212L95 161Z" fill="url(#c)"/><path d="M95 161L177 212V309L95 259Z" fill="url(#k)"/><path d="M257 161L352 104L352 110L260 166Z" fill="#ffffff"/><path d="M260 232L297 209" stroke="#cfc8ee" stroke-width="2.5" fill="none"/>
        """, 356, 424);

    public override void Paint(IntroPen pen, float t)
    {
        pen.Fill(Colors.Black);
        float out_ = 1 - Ease(t, 5.9f, 6.3f), since = t - Hit, sway = since < 0 ? 0 : MathF.Exp(-since * 5.5f) * MathF.Cos(since * 21);
        var squash = new Vector2(1 - sway * 0.05f, 1 + sway * 0.1f);
        pen.Group(Middle, squash);
        // The big cube, which is only guessed at the beginning.
        float ghost = Part(t, 0.1f, 0.14f) * MathF.Pow(1 - Part(t, 0.14f, 1.0f), 1.6f);
        if (ghost > 0)
        {
            float sway0 = 0.12f * MathF.Sin(Part(t, 0.12f, 0.62f) * MathF.PI);
            for (int side = 0; side < 6; side++)
            {
                Vector2 a = Vector2.Up.Rotated(side * MathF.Tau / 6 + sway0) * Side * 3, b = Vector2.Up.Rotated((side + 1) * MathF.Tau / 6 + sway0) * Side * 3;
                float level = new[] { 0.16f, 0.1f, 0.2f, 0.34f, 0.44f, 0.5f }[side] * ghost;
                pen.Quad(Vector2.Zero, a, b, Vector2.Zero, new Color(level * 1.1f, level, level * 1.6f), new Color(level * 0.5f, level * 0.45f, level * 0.7f), new Color(level * 0.9f, level * 0.8f, level * 1.2f), Colors.Black);
                pen.Line([Vector2.Zero, a, b], new Color(0.4f, 0.38f, 0.5f, 0.4f * ghost), 1.5f);
            }
        }
        float metal = Ease(t, 4.55f, 5.05f);
        if (metal < 1)
        {
            float moved = (t - Start) / Step;
            int at = Math.Clamp((int)MathF.Floor(moved), 0, Path.Length - 1);
            float hollow = Ease(t, 4.0f, 4.12f);
            if (hollow > 0)
                Hollow(pen, hollow);
            for (int index = 0; index < Path.Length; index++)
            {
                if (index == 14)
                    continue;
                float age = moved - index;
                if (age > 0)
                    Tile(pen, Path[index], Math.Min(1, age * 1.4f));
            }
            if (t > 0.04f)
                Rolling(pen, t, moved, at);
        }
        if (metal > 0)
            pen.Picture(Mark, new Vector2(1, 0), 424 * Side * 6 / 416, new Color(1, 1, 1, metal * out_));
        pen.Group();
        if (t < 4.05f)
            return;
        float rise = Ease(t, 4.05f, 4.2f), stretch = 1 + 0.5f * Math.Max(0, sway) * (1 - Ease(t, 4.1f, 4.5f)), y = 239 - 20 * (1 - rise);
        for (int echo = 3; echo >= 1; echo--)
            pen.Picture(IntroLetters.Square, new Vector2(0, y - echo * 9 * Math.Max(0, sway)), 66 * stretch, new Color(1, 1, 1, 0.22f * rise * Math.Max(0, sway) * out_));
        pen.Picture(IntroLetters.Square, new Vector2(0, y), 66, new Color(1, 1, 1, rise * out_));
    }

    private static void Tile(IntroPen pen, (Vector3 At, Vector3 Up) tile, float seen)
    {
        Vector3 a = tile.Up == Vector3.Up ? Vector3.Right : Vector3.Up, b = tile.Up.Cross(a);
        const float half = 0.465f;
        Vector2 Corner(float x, float y) => Seen(tile.At + a * x * half + b * y * half);
        pen.Quad(Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1), Track with { A = seen }, true);
    }

    /// <summary>The dark walls between the track and the cube inside.</summary>
    private static void Hollow(IntroPen pen, float seen)
    {
        var rim = new Vector2[6];
        for (int side = 0; side < 6; side++)
            rim[side] = Vector2.Up.Rotated(side * MathF.Tau / 6) * Side * 2.05f;
        float[] levels = [0.05f, 0.04f, 0.03f, 0.1f, 0.42f, 0.3f];
        for (int side = 0; side < 6; side++)
        {
            Color outer = Grey(levels[side], seen), inner = Grey(0.02f, seen);
            pen.Quad(rim[side], rim[(side + 1) % 6], rim[(side + 1) % 6] * 0.62f, rim[side] * 0.62f, outer, Grey(levels[(side + 1) % 6], seen), inner, inner);
        }
    }

    private static void Rolling(IntroPen pen, float t, float moved, int at)
    {
        Vector3 place = Path[at].At + Path[at].Up * 0.5f;
        var turn = Quaternion.Identity;
        float size = 1;
        if (t < 0.13f)
            place += Vector3.Up * 2.4f * (1 - Part(t, 0.04f, 0.13f));
        else if (moved > 0 && at < Path.Length - 1)
        {
            // It rolls over the edge that both squares share: a quarter of a turn, or half to reach the next side of the cube.
            float part = moved - at, eased = Math.Clamp(part * 1.12f, 0, 1);
            eased = eased * eased * (3 - 2 * eased) * 0.5f + eased * 0.5f;
            var (from, to) = (Path[at], Path[at + 1]);
            bool corner = from.Up != to.Up;
            var way = corner ? to.Up : (to.At - from.At).Normalized();
            var pivot = from.At + way * 0.5f;
            turn = new Quaternion(from.Up.Cross(way).Normalized(), eased * (corner ? MathF.PI : MathF.PI / 2));
            place = pivot + turn * (place - pivot);
        }
        else if (t >= Fly)
        {
            var last = Path[^1].At + Path[^1].Up * 0.5f;
            Vector3 over = new(1.5f, 4.33f, 1.5f), inside = new(1.5f, 1.5f, 1.5f);
            float up = Ease(t, Fly, 3.78f), down = Part(t, Drop, Hit);
            place = last.Lerp(over, up) + new Vector3(1, 1, 1) * 1.2f * MathF.Sin(up * MathF.PI) * 0.5f;
            place = place.Lerp(inside, down * down);
            turn = new Quaternion(new Vector3(1, 0.3f, -0.6f).Normalized(), (up - 1) * MathF.PI * 1.5f);
            size = Mathf.Lerp(1, 1.41f, up) + 0.12f * MathF.Sin(up * MathF.PI);
        }
        Block(pen, place, turn, size);
    }

    private static void Block(IntroPen pen, Vector3 place, Quaternion turn, float size)
    {
        var eye = new Vector3(1, 1, 1).Normalized();
        Vector3[] ways = [Vector3.Right, Vector3.Left, Vector3.Up, Vector3.Down, Vector3.Back, Vector3.Forward];
        foreach (var way in ways)
        {
            var normal = turn * way;
            if (normal.Dot(eye) <= 0.01f)
                continue;
            Vector3 a = turn * (Math.Abs(way.Y) > 0.5f ? Vector3.Right : Vector3.Up), b = normal.Cross(a);
            Vector2 Corner(float x, float y) => Seen(place + (normal + a * x + b * y) * 0.5f * size) - Seen(new(1.5f, 1.5f, 1.5f));
            float light = 0.62f + 0.38f * Math.Max(0, normal.Dot(new Vector3(-0.25f, 1, 0.35f).Normalized()));
            Color Shade(float level) => new(0.62f * level, 0.53f * level, 1.02f * level);
            pen.Quad(Corner(1, -1), Corner(1, 1), Corner(-1, 1), Corner(-1, -1), Shade(light * 1.04f), Shade(light), Shade(light * 0.82f), Shade(light * 0.88f));
            pen.Line([Corner(1, -1), Corner(1, 1), Corner(-1, 1), Corner(-1, -1), Corner(1, -1)], Shade(light * 1.12f) with { A = 0.7f }, 1.6f);
        }
    }
}

/// <summary>Nave, after the Saturn: the splinters that come from afar and gather in the name, the flash and the brushed metal.</summary>
public sealed class ShipIntro : ConsoleIntro
{
    public override float Length => 8.0f;
    public override float Volume => -7;
    private const float Word = 250;
    private static readonly Vector2 At = new(0, 0);
    private static ImageTexture? _metal;
    private readonly Splinter[] _splinters;
    private sealed record Splinter(Vector2 Goal, Vector3 Way, float Far, float Size, float Shape, float Spin, float Late, float Turn);

    public ShipIntro()
    {
        // The splinters end where the letters are.
        var picture = IntroLetters.Ring(true).GetImage();
        if (picture.IsCompressed())
            picture.Decompress();
        var chance = new Random(1994);
        float unit = Word / picture.GetHeight();
        var list = new List<Splinter>();
        for (int tries = 0; tries < 20000 && list.Count < 460; tries++)
        {
            int x = chance.Next(picture.GetWidth()), y = chance.Next(picture.GetHeight());
            if (picture.GetPixel(x, y).A < 0.5f)
                continue;
            Vector3 way;
            do
                way = new((float)chance.NextDouble() * 2 - 1, (float)chance.NextDouble() * 2 - 1, (float)chance.NextDouble() * 2 - 1);
            while (way.LengthSquared() is > 1 or < 0.02f);
            list.Add(new(At + new Vector2(x - picture.GetWidth() / 2f, y - picture.GetHeight() / 2f) * unit, way, 420 + 780 * (float)chance.NextDouble(), 7 + 15 * (float)chance.NextDouble(),
                1 + 2.6f * MathF.Pow((float)chance.NextDouble(), 2), 2 + 7 * (float)chance.NextDouble(), (float)chance.NextDouble(), (float)chance.NextDouble() * MathF.Tau));
        }
        _splinters = [.. list];
    }

    private static ImageTexture Metal()
    {
        if (_metal is not null)
            return _metal;
        const int wide = 256, tall = 270;
        var chance = new Random(95);
        var pixels = new byte[wide * tall * 3];
        for (int y = 0; y < tall; y++)
        {
            float row = (float)chance.NextDouble(), run = 0;
            for (int x = 0; x < wide; x++)
            {
                run = run * 0.94f + ((float)chance.NextDouble() - 0.5f) * 0.12f;
                float level = 0.72f + 0.1f * (row - 0.5f) + run * 0.32f + 0.07f * MathF.Sin(y / (float)tall * 5 + 0.6f);
                (pixels[(y * wide + x) * 3], pixels[(y * wide + x) * 3 + 1], pixels[(y * wide + x) * 3 + 2]) = ((byte)Math.Clamp(level * 246, 0, 255), (byte)Math.Clamp(level * 253, 0, 255), (byte)Math.Clamp(level * 268, 0, 255));
            }
        }
        return _metal = ImageTexture.CreateFromImage(Image.CreateFromData(wide, tall, false, Image.Format.Rgb8, pixels));
    }

    public override void Paint(IntroPen pen, float t)
    {
        if (t < 4.42f)
        {
            pen.Fill(Grey(0.94f * MathF.Pow(Part(t, 4.18f, 4.42f), 1.3f)));
            Fly(pen, t);
            pen.Picture(IntroLetters.Ring(true), At, Word, new Color(1, 1, 1, Ease(t, 3.86f, 4.04f)));
            return;
        }
        pen.Fill(Colors.White);
        float metal = Ease(t, 4.98f, 5.2f), seen = Ease(t, 4.5f, 5.05f);
        if (metal > 0)
            pen.Picture(Metal(), new Rect2(-pen.Half, pen.Half * 2), new Color(1, 1, 1, metal));
        pen.Picture(IntroLetters.Ring(false), At + new Vector2(2, 3), Word, new Color(0, 0, 0, 0.16f * metal));
        pen.Picture(IntroLetters.Ring(false), At, Word, new Color(1, 1, 1, seen));
        // The little ringed planet and the line of the maker.
        const string line = "© PRISM 2026   Ver.1.00";
        float wide = IntroPen.Measure(line, 31, "SairaXC-Medium", 500);
        pen.Text(line, new(28, 318), 31, new Color(0.05f, 0.05f, 0.07f, seen), "SairaXC-Medium");
        Vector2 planet = new(28 - wide / 2 - 46, 318);
        pen.Dot(planet, 14, new Color(0.13f, 0.3f, 0.62f, seen));
        pen.Dot(planet + new Vector2(-4, -5), 5, new Color(0.5f, 0.72f, 0.95f, 0.8f * seen));
        var ring = new Vector2[41];
        for (int index = 0; index < ring.Length; index++)
            ring[index] = planet + new Vector2(27 * MathF.Cos(-0.35f + index * 0.0935f), 7.5f * MathF.Sin(-0.35f + index * 0.0935f)).Rotated(-0.3f);
        pen.Line(ring, new Color(0.03f, 0.06f, 0.16f, seen), 4);
    }

    private void Fly(IntroPen pen, float t)
    {
        float gone = 1 - Ease(t, 3.98f, 4.12f);
        if (t < 0.2f || gone <= 0)
            return;
        const float eye = 640;
        float open = 1 - MathF.Pow(1 - Part(t, 0.2f, 2.7f), 1.8f), swirl = 0.9f * (t - 0.4f), tilt = 0.5f * MathF.Sin(t * 0.9f);
        foreach (var splinter in _splinters)
        {
            // First they open from a point far away; then each finds its place in the letters.
            var spread = splinter.Way * splinter.Far * (0.12f + open);
            spread = new Vector3(spread.X * MathF.Cos(swirl) + spread.Z * MathF.Sin(swirl), spread.Y * MathF.Cos(tilt) - spread.Z * 0.3f, spread.Z * MathF.Cos(swirl) - spread.X * MathF.Sin(swirl));
            var home = new Vector3(splinter.Goal.X, splinter.Goal.Y, 0);
            var away = new Vector3(0, -170, 2300) * (1 - open) + spread;
            float back = Ease(t, 2.2f + 0.55f * splinter.Late, 3.45f + 0.55f * splinter.Late);
            var point = away.Lerp(home, back);
            float depth = point.Z + eye;
            if (depth < 45)
                continue;
            float near = eye / depth, calm = 1 - back, turn = splinter.Turn + t * splinter.Spin * (0.25f + calm);
            Vector2 middle = new Vector2(point.X, point.Y) * near;
            if (Math.Abs(middle.X) > pen.Half.X + 300 || Math.Abs(middle.Y) > pen.Half.Y + 300)
                continue;
            float size = splinter.Size * near * Mathf.Lerp(0.75f, 1.5f, calm);
            Vector2 a = Vector2.Right.Rotated(turn * 0.6f) * size * Mathf.Lerp(1, splinter.Shape, calm), b = Vector2.Right.Rotated(turn * 0.6f + 1.2f) * size * (0.25f + 0.75f * Math.Abs(MathF.Cos(turn)));
            float level = 0.3f + 0.6f * Math.Abs(MathF.Sin(turn * 1.3f + splinter.Late * 5));
            var ink = new Color(level * 0.86f, level * 0.96f, level * 1.04f, gone * Math.Clamp(1.15f - near * 0.09f, 0.4f, 0.9f) * Ease(t, 0.2f, 0.5f));
            pen.Quad(middle - a - b, middle + a - b, middle + a + b, middle - a + b, ink, ink with { A = ink.A * 0.7f }, ink, ink with { A = ink.A * 0.85f });
        }
    }

    public override void Light(IntroPen pen, float t)
    {
        float flare = Part(t, 4.1f, 4.42f) * (t < 4.42f ? 1 : 0);
        if (flare <= 0)
            return;
        // A lens flare at the tip of the S.
        Vector2 at = At + new Vector2(66, -108);
        pen.Glow(at, 95 + 210 * flare, new Color(1, 0.2f, 0.14f, Math.Min(1, flare * 1.8f)));
        pen.Glow(at, 45 + 130 * flare, new Color(1, 0.95f, 0.88f, Math.Min(1, flare * 2.4f)));
        for (int ray = 0; ray < 16; ray++)
        {
            var way = Vector2.Right.Rotated(ray * MathF.Tau / 16 + 0.1f);
            pen.Line([at + way * 20, at + way * (90 + 60 * (ray % 3)) * (0.5f + flare)], [new Color(1, 0.6f, 0.5f, 0.35f * flare), new Color(1, 0.3f, 0.2f, 0)], 3);
        }
        pen.Dot(at + new Vector2(110, 150), 118, new Color(0.03f, 0.22f, 0.21f, 0.6f * flare));
        pen.Glow(at + new Vector2(-105, -88), 62, new Color(0.25f, 0.35f, 0.6f, 0.6f * flare));
        pen.Glow(Vector2.Zero, new Vector2(1500, 900), new Color(1, 1, 1, MathF.Pow(flare, 5)));
    }
}
