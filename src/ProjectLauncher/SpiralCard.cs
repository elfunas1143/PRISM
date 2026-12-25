using System.Globalization;
using System.Text;
using Godot;
using ProjectLauncher.Core;

/// <summary>What the card needs to know of the program, read each time it is drawn.</summary>
public sealed record SpiralCardFacts(DateTime Now, bool Clock24, string Title, TimeSpan Played, TimeSpan Most, int Song, bool Playing, float[] Levels);

/// <summary>
/// The memory card with a screen of its own (48 × 32 points, as the console's): what it shows is chosen in Archivo and is
/// the same in every window.
/// </summary>
public sealed class SpiralCard
{
    public const int Wide = 48, Tall = 32;
    private const double Beat = 1 / 60.0;
    // Three points across by five down; each digit is a row, its bits from left to right.
    private static readonly Dictionary<char, string> Letters = new()
    {
        ['A'] = "25755", ['B'] = "65656", ['C'] = "34443", ['D'] = "65556", ['E'] = "74647", ['F'] = "74644", ['G'] = "34553", ['H'] = "55755", ['I'] = "72227", ['J'] = "11152",
        ['K'] = "55655", ['L'] = "44447", ['M'] = "57755", ['N'] = "65555", ['O'] = "25552", ['P'] = "65644", ['Q'] = "25563", ['R'] = "65655", ['S'] = "34216", ['T'] = "72222",
        ['U'] = "55557", ['V'] = "55552", ['W'] = "55775", ['X'] = "55255", ['Y'] = "55222", ['Z'] = "71247", ['0'] = "75557", ['1'] = "26227", ['2'] = "71747", ['3'] = "71717",
        ['4'] = "55711", ['5'] = "74717", ['6'] = "74757", ['7'] = "71111", ['8'] = "75757", ['9'] = "75717", [':'] = "02020", ['-'] = "00700"
    };

    private readonly bool[,] _points = new bool[Wide, Tall];
    private readonly Random _chance = new(7);
    private readonly float[] _posts = [52, 82];
    private float _height, _rise;
    private double _clock, _left, _hop, _seconds;
    private bool _over = true, _held;

    public SpiralCardMode Mode { get; set; }
    public int Score { get; private set; }
    public int Record { get; set; }
    public bool Over => _over;
    public bool Still { get; init; }
    public bool Spanish { get; init; } = true;
    public Action<WiiCue>? Sound { get; init; }
    public Action<int>? Beaten { get; init; }
    public Action? Music { get; init; }

    /// <summary>Its round button: jumps in the minigame, plays or pauses the music, greets the pet and shows the seconds.</summary>
    public void Press()
    {
        switch (Mode)
        {
            case SpiralCardMode.Minigame:
                if (_over)
                    Restart();
                else if (_height <= 0)
                {
                    _rise = 2.05f;
                    Sound?.Invoke(WiiCue.Label);
                }
                break;
            case SpiralCardMode.Music:
                Sound?.Invoke(WiiCue.Select);
                Music?.Invoke();
                break;
            case SpiralCardMode.Pet:
                _hop = 1.6;
                Sound?.Invoke(WiiCue.Label);
                break;
            case SpiralCardMode.Clock:
                _seconds = 6;
                Sound?.Invoke(WiiCue.Letter);
                break;
            default:
                Sound?.Invoke(WiiCue.Letter);
                break;
        }
    }

    private void Restart()
    {
        (_over, Score, _height, _rise) = (false, 0, 0, 0);
        (_posts[0], _posts[1]) = (52, 82);
        Sound?.Invoke(WiiCue.Select);
    }

    /// <param name="held">The card is large and answers to the user; small, its minigame plays by itself.</param>
    public void Step(double delta, bool held)
    {
        _clock += delta;
        _hop = Math.Max(0, _hop - delta);
        _seconds = Math.Max(0, _seconds - delta);
        if (held != _held)
        {
            _held = held;
            (_over, Score, _height, _rise) = (held, 0, 0, 0);
            (_posts[0], _posts[1]) = (52, 82);
        }
        if (Mode != SpiralCardMode.Minigame || Still && !held)
            return;
        // Steps of the same length whatever the speed of the screen, and never more than a few at once.
        for (_left = Math.Min(_left + delta, 0.1); _left >= Beat; _left -= Beat)
            Advance();
    }

    private void Advance()
    {
        if (_over)
            return;
        if (!_held && _height <= 0 && _posts.Any(post => post is > 12.4f and <= 14.4f))
            _rise = 2.05f;
        _rise -= 0.11f;
        _height = Math.Max(0, _height + _rise);
        if (_height == 0 && _rise < 0)
            _rise = 0;
        float speed = 0.48f + Math.Min(0.12f, _held ? Score * 0.004f : 0);
        for (int index = 0; index < _posts.Length; index++)
        {
            _posts[index] -= speed;
            if (_posts[index] < -4)
            {
                _posts[index] = _posts.Max() + 27 + _chance.Next(14);
                Score++;
            }
        }
        if (!_posts.Any(post => post is > 1 and < 12) || _height >= 5)
            return;
        _over = true;
        if (!_held)
        {
            // It plays by itself: it goes on as if nothing had happened.
            (_over, Score, _height, _rise) = (false, 0, 0, 0);
            (_posts[0], _posts[1]) = (52, 82);
            return;
        }
        Sound?.Invoke(WiiCue.Error);
        if (Score > Record)
            Beaten?.Invoke(Record = Score);
    }

    // ---- Its screen ----

    private void Put(float x, float y, int wide, int tall, bool on = true)
    {
        int left = (int)MathF.Round(x), top = (int)MathF.Round(y);
        for (int column = Math.Max(0, left); column < Math.Min(Wide, left + wide); column++)
            for (int row = Math.Max(0, top); row < Math.Min(Tall, top + tall); row++)
                _points[column, row] = on;
    }

    internal static string Plain(string text)
    {
        var plain = new StringBuilder();
        foreach (char letter in text.Normalize(NormalizationForm.FormD))
        {
            char upper = char.ToUpperInvariant(letter);
            if (Letters.ContainsKey(upper))
                plain.Append(upper);
            else if (CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark && letter is not ('\'' or '’' or '.') && plain.Length > 0 && plain[^1] != ' ')
                plain.Append(' ');
        }
        return plain.ToString().Trim();
    }

    private void Write(string text, float x, float y, int size = 1)
    {
        foreach (char letter in text)
        {
            if (Letters.TryGetValue(letter, out var rows))
                for (int row = 0; row < 5; row++)
                    for (int bit = 0; bit < 3; bit++)
                        if (((rows[row] - '0') & (4 >> bit)) != 0)
                            Put(x + bit * size, y + row * size, size, size);
            x += 4 * size;
        }
    }

    private void Pet(float x, float y, bool other)
    {
        (x, y) = (MathF.Round(x), MathF.Round(y));
        Put(x + 2, y, 5, 1);
        Put(x + 1, y + 1, 7, 1);
        Put(x, y + 2, 9, 4);
        Put(x + 1, y + 6, 7, 1);
        Put(x + (other ? 1 : 2), y + 7, 2, 1);
        Put(x + (other ? 6 : 5), y + 7, 2, 1);
        Put(x + 2, y + 3, 1, 2, false);
        Put(x + 6, y + 3, 1, 2, false);
    }

    internal bool[,] Paint(SpiralCardFacts facts)
    {
        Array.Clear(_points);
        double clock = Still ? 0 : _clock;
        switch (Mode)
        {
            case SpiralCardMode.Clock:
                int hour = facts.Clock24 ? facts.Now.Hour : (facts.Now.Hour + 11) % 12 + 1;
                Write($"{hour:00}{(facts.Now.Second % 2 == 0 ? ":" : " ")}{facts.Now.Minute:00}", 5, 8, 2);
                Write(_seconds > 0 ? $"  {facts.Now.Second:00} S" : facts.Clock24 ? facts.Now.ToString("dd-MM-yy", CultureInfo.InvariantCulture)
                    : facts.Now.ToString("dd-MM ", CultureInfo.InvariantCulture) + (facts.Now.Hour < 12 ? "AM" : "PM"), 8, 23);
                Put(2, 2, 44, 1);
                Put(2, 30, 44, 1);
                break;
            case SpiralCardMode.Game:
                string title = Plain(facts.Title);
                // A long name goes by, waiting a little at its start.
                int over = title.Length * 4 - 45;
                float shift = over <= 0 || Still ? 0 : Math.Clamp((float)((clock * 9) % (over + 34)) - 14, 0, over);
                Write(title, 2 - shift, 2);
                Put(2, 9, 44, 1);
                Write(facts.Played.TotalHours >= 1 ? $"{(int)facts.Played.TotalHours}H" : $"{(int)facts.Played.TotalMinutes}M", 4, 12, 2);
                Put(2, 26, 44, 4);
                int part = facts.Most > TimeSpan.Zero ? (int)Math.Round(Math.Clamp(facts.Played / facts.Most, 0, 1) * 42) : 0;
                Put(3 + part, 27, 42 - part, 2, false);
                break;
            case SpiralCardMode.Pet:
                float x = 19 + MathF.Sin((float)clock * 0.7f) * 16, jump = _hop > 0 ? MathF.Abs(MathF.Sin((float)_hop * 6)) * 9 : Math.Max(0, MathF.Sin((float)clock * 4)) * 5;
                Pet(x, 20 - jump, (int)(clock * 4) % 2 == 1);
                Put(0, 29, 48, 1);
                for (int step = 0; step < Wide; step += 6)
                    Put(step, 30, 2, 1);
                if (_hop > 0 || MathF.Sin((float)clock * 0.9f) > 0.4f)
                    Write(Spanish ? "HOLA" : "HI", Math.Clamp(x - 3, 1, 31), _hop > 0 ? 2 : 8);
                break;
            case SpiralCardMode.Minigame:
                Pet(4, 21 - _height, (int)(_clock * 8) % 2 == 1 && !_over);
                Put(0, 29, 48, 1);
                foreach (float post in _posts)
                {
                    Put(post, 24, 3, 5);
                    Put(post + 1, 23, 1, 1);
                }
                if (_held)
                    Write(Score.ToString(CultureInfo.InvariantCulture), 2, 2);
                string best = "MAX " + Record.ToString(CultureInfo.InvariantCulture);
                Write(best, 47 - best.Length * 4, 2);
                if (_over && _held)
                    Write(Spanish ? "PULSA A" : "PRESS A", 11, 12);
                break;
            default:
                for (int bar = 0; bar < 12; bar++)
                {
                    int tall = facts.Playing ? 2 + (int)MathF.Round(facts.Levels.ElementAtOrDefault(bar) * 17) : 2;
                    Put(1 + bar * 4, 28 - tall, 3, tall);
                }
                Write(facts.Song > 0 ? $"{facts.Song:00} {(facts.Playing ? "PLAY" : Spanish ? "PAUSA" : "PAUSE")}" : Spanish ? "SIN MUSICA" : "NO MUSIC", 2, 2);
                Put(0, 30, 48, 1);
                break;
        }
        return _points;
    }

    // ---- The card itself ----

    private static readonly string[] Reds = ["ff7a62", "c42a18"], Blues = ["6aa6ff", "1f58c0"];

    private static string[] Shell(SpiralCardColour colour) => colour switch
    {
        SpiralCardColour.Blue => ["d6ecff", "7fb8ee@.6", "3f78bd"], SpiralCardColour.Green => ["e2f8d2", "93d07a@.6", "4b8f3c"], SpiralCardColour.Red => ["ffdcd6", "ec8a7e@.6", "b0423a"],
        SpiralCardColour.Yellow => ["fff6cc", "f5cf5a@.6", "c4922a"], _ => ["ffffff", "e2e6f1@.6", "aab2ca"]
    };

    public static readonly Rect2 ButtonA = new(238, 436, 86, 86), ButtonB = new(328, 374, 72, 72), ButtonMode = new(150, 546, 140, 40), Before = new(48, 420, 56, 56), After = new(142, 420, 56, 56);

    /// <summary>The whole card, 440 × 600 at size 1, in the group it is drawn in.</summary>
    /// <param name="pixels">Pixels of the screen for each unit of the card, so its points are all as large.</param>
    public void Draw(WiiCanvas canvas, SpiralCardFacts facts, SpiralCardColour colour, float pixels, string mode)
    {
        bool contrast = canvas.Ink.Contrast, large = pixels > 0.7f;
        var dark = contrast ? Colors.White : new Color("5d6788");
        canvas.Fill(new Rect2(56, 0, 328, 110), 34, contrast ? ["333333", "333333"] : ["c3cade", "98a2c0"]);
        var body = new Rect2(0, 40, 440, 556);
        if (large)
            canvas.Shadow(body, 80, 40, 0.35f, 16);
        canvas.Fill(body, 80, contrast ? ["000000", "000000"] : Shell(colour));
        canvas.Edge(body.Grow(-2), 78, large ? 4 : 10, contrast ? Colors.White : new Color(1, 1, 1, 0.7f));
        canvas.Fill(new Rect2(40, 82, 360, 252), 26, new Color("6f7896"));
        var glass = new Rect2(58, 97, 324, 222);
        canvas.Fill(glass, 6, new Color("b4d39c"));

        float unit = Math.Max(1, MathF.Floor(Math.Min(glass.Size.X / Wide, glass.Size.Y / Tall) * pixels)) / Math.Max(0.01f, pixels);
        var at = glass.GetCenter() - new Vector2(Wide, Tall) * unit / 2;
        var (points, ink) = (Paint(facts), new Color("22331d"));
        for (int row = 0; row < Tall; row++)
            for (int column = 0; column < Wide; column++)
            {
                if (!points[column, row])
                    continue;
                int from = column;
                while (column < Wide && points[column, row])
                    column++;
                canvas.Fill(new Rect2(at.X + from * unit, at.Y + row * unit, (column - from) * unit, unit), 0, ink);
            }
        if (unit * pixels >= 5)
        {
            var line = new Color("b4d39c") with { A = 0.6f };
            for (int column = 1; column < Wide; column++)
                canvas.Fill(new Rect2(at.X + column * unit, at.Y, 1 / pixels, Tall * unit), 0, line);
            for (int row = 1; row < Tall; row++)
                canvas.Fill(new Rect2(at.X, at.Y + row * unit, Wide * unit, 1 / pixels), 0, line);
        }

        canvas.Fill(new Rect2(100, 372, 48, 150), 10, dark);
        canvas.Fill(new Rect2(48, 424, 150, 48), 10, dark);
        Round(ButtonA, "A", 38, Reds);
        Round(ButtonB, "B", 32, Blues);
        canvas.Fill(ButtonMode, 20, contrast ? ["333333", "333333"] : ["8f99b8", "5f6886"]);
        if (!large)
            return;
        canvas.Text(ButtonMode.GetCenter().X, ButtonMode.GetCenter().Y, mode, 22, Colors.White, WiiAlign.Middle, bold: true);
        foreach (int side in new[] { -1, 1 })
            canvas.Line([new(123 + side * 47, 438), new(123 + side * 58, 448), new(123 + side * 47, 458)], 5, contrast ? Colors.Black : Colors.White);

        void Round(Rect2 place, string letter, float size, string[] fill)
        {
            canvas.Fill(place, place.Size.X / 2, contrast ? ["000000", "000000"] : fill);
            if (contrast)
                canvas.Edge(place, place.Size.X / 2, 4, Colors.White);
            if (large)
                canvas.Text(place.GetCenter().X, place.GetCenter().Y, letter, size, Colors.White, WiiAlign.Middle, bold: true);
        }
    }
}

/// <summary>The colours of «Espiral» for a look of the user's, or high contrast.</summary>
public sealed class SpiralInk(SpiralColour colour, bool contrast)
{
    // The sky from top to bottom and the clouds that drift over it.
    private static readonly string[][] Skies =
    [
        ["cfdcf4", "a9c0ec", "8fa6e0", "c4b8f0", "96bef5"], ["fbdcea", "f1b4d2", "d88cba", "ffd2c0", "e2b0f0"], ["d6f2de", "a5dcb8", "7cc0a0", "e2f2b4", "9cdcdc"],
        ["e2d8f8", "c0acec", "9a88d8", "f0c0ea", "a8b4f8"], ["fdeccf", "f8cb98", "e8a070", "ffc4b0", "fce494"], ["2c3a70", "1c2650", "10162f", "4a3a8c", "24589a"]
    ];
    public bool Contrast { get; } = contrast;
    public bool Dark { get; } = contrast || colour == SpiralColour.Night;
    public Color[] Sky { get; } = [.. Skies[(int)colour].Select(tone => contrast ? Colors.Black : new Color(tone))];
    public Color Ink => Contrast ? Colors.White : new("34406a");
    public Color Soft => Contrast ? Colors.White : new("4a5788");
    /// <summary>What is written straight on the sky.</summary>
    public Color OnSky => Dark ? Colors.White : new("2c375f");
    public Color Focus => Contrast ? Colors.Yellow : new("f08a1c");
    public Color Glass => Contrast ? Colors.Black : new(1, 1, 1, Dark ? 0.86f : 0.66f);

    public static readonly string[] Orange = ["ffb84a", "ee7a10"], Cyan = ["6fe0f4", "1a9cc4"], Green = ["9be06a", "3f9a2c"], Pink = ["ff9cc6", "d8407e"], Lilac = ["b9c4e6", "6d7cb4"], White = ["ffffff", "c3cdea"];

    public GridPalette Palette => new(new("f4f6fd"), new(0.925f, 0.945f, 0.99f, 0.97f), new("ffffff"), new("ffffff"), new("f3f6ff"), new("ffe9cc"), new("c3cdea"), new("e3e9f7"), new("ccd5ec"),
        new("ffffff"), new("34406a"), new("2c375f"), new("55629a"), new("b45306"), Colors.White, new("f08a1c"), new("c8402f"));
}

/// <summary>The sky behind every window: soft clouds that drift, and the drawing chosen over them.</summary>
public partial class SpiralSky : ColorRect
{
    private const string Code = """
        shader_type canvas_item;
        uniform vec3 sky[5];
        uniform float clock = 0.0;
        uniform float shape = 1.78;
        uniform int drawing = 0;
        uniform float light = 0.62;
        void fragment() {
            vec3 colour = UV.y < 0.5 ? mix(sky[0], sky[1], UV.y * 2.0) : mix(sky[1], sky[2], UV.y * 2.0 - 1.0);
            for (int i = 0; i < 13; i++) {
                float f = float(i);
                vec2 at = vec2(0.5 + 0.55 * sin(clock * 0.07 + f * 1.9), 0.5 + 0.5 * cos(clock * 0.055 + f * 2.7));
                float round = 0.16 + 0.1 * float((i * 7) % 5) / 5.0;
                float near = max(0.0, 1.0 - length((UV - at) * vec2(1.0, 1.0 / shape)) / round);
                int which = i % 5;
                vec3 cloud = which == 0 ? mix(sky[0], vec3(1.0), 0.8) : which == 1 ? sky[3] : which == 2 ? sky[4] : which == 3 ? mix(sky[3], vec3(1.0), 0.5) : sky[2];
                colour = mix(colour, cloud, near * light);
            }
            if (drawing == 0) {
                for (int k = 0; k < 7; k++) {
                    float f = float(k);
                    float line = 0.12 + f * 0.14 + sin(UV.x * 5.0 + clock * 0.3 + f) * 0.052 + sin(UV.x * 11.0 - clock * 0.2 + f * 2.0) * 0.022;
                    float half_wide = (5.0 + f) / 540.0;
                    colour = mix(colour, vec3(1.0), 0.2 * (1.0 - smoothstep(half_wide * 0.75, half_wide * 1.15, abs(UV.y - line))));
                }
            } else if (drawing == 1) {
                vec2 at = (UV - vec2(0.5, 0.54)) * vec2(shape, 1.0);
                float away = length(at), turn = atan(at.y, at.x) / 6.2831853;
                float ring = abs(fract(away * 4.2 - turn - clock * 0.03) - 0.5);
                float edge = fwidth(away * 4.2) * 1.5;
                colour = mix(colour, vec3(1.0), 0.24 * smoothstep(0.02, 0.1, away) * (1.0 - smoothstep(0.19 - edge, 0.19 + edge, ring)));
            }
            COLOR = vec4(colour, 1.0);
        }
        """;
    private static Shader? _code;

    public SpiralSky()
    {
        (Name, MouseFilter) = ("SpiralSky", MouseFilterEnum.Ignore);
        Material = new ShaderMaterial { Shader = _code ??= new Shader { Code = Code } };
        Resized += () => Set("shape", Size.X / Math.Max(1, Size.Y));
    }

    private void Set(string name, Variant value) => ((ShaderMaterial)Material).SetShaderParameter(name, value);
    public void Tell(double clock) => Set("clock", (float)(clock % 7200));

    public void Wear(SpiralInk ink, SpiralBackdrop drawing)
    {
        Set("sky", ink.Sky.Select(colour => new Vector3(colour.R, colour.G, colour.B)).ToArray());
        Set("drawing", ink.Contrast ? 2 : (int)drawing);
        Set("light", ink.Contrast ? 0f : 0.62f);
    }
}
