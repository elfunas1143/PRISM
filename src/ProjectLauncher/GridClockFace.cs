using System.Globalization;
using Godot;
using ProjectLauncher.Core;

/// <summary>The live face shared by a placed clock and the widget editor.</summary>
internal sealed class GridClockFace(GridClock? digital, CultureInfo culture, bool reduceMotion)
{
    private static readonly int[] Segments = [0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F];
    private static readonly Color LedGreen = new("65ff67");
    private static readonly Color LedDim = new("12361a");
    private static readonly Color FlipCard = new("414247");
    private static SystemFont? _serif;
    private static SystemFont? _mono;
    private DateTime _time = DateTime.Now;

    public bool Default => digital?.Style == GridClockStyle.Default;
    public bool HideDate => digital?.HideDefaultDate == true;
    public string[] DefaultLines => HideDate ? [DisplayTime] : [_time.ToString("dddd d MMM", culture), DisplayTime];
    private string DisplayTime => digital?.Use24Hour is null && digital?.HasSeconds != true
        ? _time.ToString("t", culture) : (digital!.Digits(_time, culture) + " " + digital.Period(_time, culture)).TrimEnd();

    public bool Tick()
    {
        var now = DateTime.Now;
        long interval = digital is null || digital.HasSeconds || digital.Style == GridClockStyle.Circular
            ? TimeSpan.TicksPerSecond : TimeSpan.TicksPerMinute;
        bool redraw = now.Ticks / interval != _time.Ticks / interval;
        if (!reduceMotion)
        {
            redraw |= digital?.Style == GridClockStyle.Circular;
            if (digital?.Style == GridClockStyle.Flip)
            {
                const long duration = TimeSpan.TicksPerMillisecond * 320;
                redraw |= now.Ticks % interval < duration || _time.Ticks % interval < duration;
            }
        }
        _time = now;
        return redraw;
    }

    public void Draw(Control face, Rect2 area, Font font)
    {
        float side = Mathf.Min(area.Size.X, area.Size.Y);
        var center = area.GetCenter();
        if (digital is null)
        {
            DrawAnalog(face, area, font, side, center);
            return;
        }

        string digits = digital.Digits(_time, culture);
        string period = digital.Period(_time, culture);
        bool light = digital.Style switch
        {
            GridClockStyle.Minimal => !digital.MinimalDark,
            GridClockStyle.Circular => digital.CircularLight,
            _ => false
        };
        Color ink = light ? Colors.Black : Colors.White;
        Color background = light ? Colors.White : Colors.Black;
        if (digital.Style == GridClockStyle.Vertical)
        {
            background = new Color(digital.VerticalBackground);
            ink = new Color(digital.VerticalInk);
        }
        face.DrawRect(area, background);
        switch (digital.Style)
        {
            case GridClockStyle.Minimal:
                bool dateVisible = !digital.HideMinimalDate;
                var timeCenter = center - new Vector2(0, dateVisible ? side * 0.10f : 0);
                DrawTime(face, font, digits, period, timeCenter, area.Size.X * 0.88f, side * 0.37f, ink);
                if (dateVisible)
                {
                    string date = _time.ToString(culture.TwoLetterISOLanguageName == "es" ? "dddd, d 'de' MMMM" : "dddd, MMMM d", culture);
                    Text(face, font, culture.TextInfo.ToUpper(date[..1]) + date[1..], center + new Vector2(0, side * 0.18f),
                        area.Size.X * 0.86f, side * 0.12f, ink);
                }
                break;
            case GridClockStyle.Flip:
                DrawFlip(face, font, area, digits, period, side, center);
                break;
            case GridClockStyle.Led:
                DrawLed(face, font, area, digits, period, side, center);
                break;
            case GridClockStyle.Circular:
                float radius = side * 0.42f;
                float thickness = side * 0.034f;
                float start = -Mathf.Pi / 2;
                float seconds = _time.Second + (reduceMotion ? 0 : (float)(_time.Ticks % TimeSpan.TicksPerSecond) / TimeSpan.TicksPerSecond);
                face.DrawArc(center, radius, start, start + Mathf.Tau, 96, light ? new Color("dadce0") : new Color("272a31"), thickness, true);
                if (seconds > 0)
                    face.DrawArc(center, radius, start, start + seconds * Mathf.Tau / 60, 96, new Color(digital.RingColor), thickness, true);
                DrawTime(face, font, digits, period, center - new Vector2(0, side * 0.075f), side * 0.72f, side * 0.23f, ink);
                string shortDate = _time.ToString("ddd", culture).TrimEnd('.') + " " + _time.ToString("%d", culture);
                Text(face, font, shortDate.ToUpper(culture), center + new Vector2(0, side * 0.15f), side * 0.65f, side * 0.11f, ink);
                break;
            case GridClockStyle.Vertical:
                Font type = digital.Typeface switch
                {
                    GridClockTypeface.Serif => _serif ??= new SystemFont { FontNames = ["Georgia", "Times New Roman"], FontWeight = 700 },
                    GridClockTypeface.Monospace => _mono ??= new SystemFont { FontNames = ["Consolas", "Courier New"], FontWeight = 700 },
                    _ => font
                };
                Text(face, type, digits[..2], center - new Vector2(0, side * 0.23f), area.Size.X * 0.88f, side * 0.51f, ink);
                Text(face, type, digits[3..5], center + new Vector2(0, side * (period.Length == 0 ? 0.23f : 0.16f)),
                    area.Size.X * 0.88f, side * 0.51f, ink);
                Text(face, font, period, center + new Vector2(0, side * 0.43f), side * 0.65f, side * 0.10f, ink);
                break;
        }
    }

    private void DrawFlip(Control face, Font font, Rect2 area, string digits, string period, float side, Vector2 center)
    {
        long interval = digital!.HasSeconds ? TimeSpan.TicksPerSecond : TimeSpan.TicksPerMinute;
        float phase = reduceMotion ? 1 : Mathf.Clamp((float)(_time.Ticks % interval) / (TimeSpan.TicksPerMillisecond * 320), 0, 1);
        var previous = phase < 1 && _time.Ticks >= interval ? digital.Digits(_time.AddTicks(-interval), culture) : digits;
        float width = Mathf.Min(side * 0.23f, area.Size.X * 0.91f / (digits.Count(char.IsDigit) * 1.08f + digits.Count(c => c == ':') * 0.32f));
        float height = Mathf.Min(side * 0.55f, width * 1.68f);
        float step = width * 1.08f;
        float x = center.X - (digits.Count(char.IsDigit) * step + digits.Count(c => c == ':') * width * 0.32f) / 2;
        float y = center.Y - (period.Length == 0 ? 0 : side * 0.055f);
        for (int index = 0; index < digits.Length; index++)
        {
            if (digits[index] == ':')
            {
                Text(face, font, ":", new Vector2(x + width * 0.16f, y), width * 0.32f, height * 0.58f, Colors.White);
                x += width * 0.32f;
                continue;
            }
            bool turning = previous[index] != digits[index];
            float squash = turning ? Mathf.Max(0.04f, Mathf.Abs(Mathf.Cos(phase * Mathf.Pi))) : 1;
            char digit = turning && phase < 0.5f ? previous[index] : digits[index];
            var pivot = new Vector2(x + width / 2, y);
            var cardSize = new Vector2(width, height);
            face.DrawRect(new Rect2(pivot - cardSize / 2, cardSize), new Color("26272a"));
            cardSize.Y *= squash;
            face.DrawRect(new Rect2(pivot - cardSize / 2, cardSize), FlipCard);
            Text(face, font, digit.ToString(), pivot, width * 0.94f, cardSize.Y * 0.78f, Colors.White);
            var hinge = new Vector2(width / 2, 0);
            face.DrawLine(pivot - hinge, pivot + hinge, new Color(0, 0, 0, 0.55f), Mathf.Max(1, height * 0.025f));
            x += step;
        }
        Text(face, font, period, new Vector2(center.X, y + height / 2 + side * 0.09f), area.Size.X * 0.8f, side * 0.11f, Colors.White);
    }

    private static void DrawLed(Control face, Font font, Rect2 area, string digits, string period, float side, Vector2 center)
    {
        float width = Mathf.Min(side * 0.21f, area.Size.X * 0.84f / (digits.Count(char.IsDigit) * 1.23f + digits.Count(c => c == ':') * 0.50f));
        float height = width * 1.85f;
        float x = center.X - (digits.Count(char.IsDigit) * width * 1.23f + digits.Count(c => c == ':') * width * 0.50f) / 2;
        float y = center.Y - height / 2 - (period.Length == 0 ? 0 : side * 0.06f);
        foreach (char digit in digits)
        {
            if (digit == ':')
            {
                face.DrawCircle(new Vector2(x + width * 0.16f, y + height * 0.32f), width * 0.09f, LedGreen, antialiased: true);
                face.DrawCircle(new Vector2(x + width * 0.16f, y + height * 0.68f), width * 0.09f, LedGreen, antialiased: true);
                x += width * 0.50f;
                continue;
            }
            int lit = Segments[digit - '0'];
            Segment(0, 0.17f, 0, 0.83f, 0);
            Segment(1, 1, 0.09f, 1, 0.41f);
            Segment(2, 1, 0.59f, 1, 0.91f);
            Segment(3, 0.17f, 1, 0.83f, 1);
            Segment(4, 0, 0.59f, 0, 0.91f);
            Segment(5, 0, 0.09f, 0, 0.41f);
            Segment(6, 0.17f, 0.50f, 0.83f, 0.50f);
            x += width * 1.23f;

            void Segment(int index, float ax, float ay, float bx, float by)
            {
                var from = new Vector2(x + ax * width, y + ay * height);
                var to = new Vector2(x + bx * width, y + by * height);
                bool on = (lit & (1 << index)) != 0;
                if (on)
                    face.DrawLine(from, to, new Color(LedGreen, 0.21f), width * 0.27f, true);
                face.DrawLine(from, to, on ? LedGreen : LedDim, width * 0.16f, true);
            }
        }
        Text(face, font, period, new Vector2(center.X, y + height + side * 0.105f), area.Size.X * 0.8f, side * 0.11f, LedGreen);
    }

    private void DrawAnalog(Control face, Rect2 area, Font font, float side, Vector2 center)
    {
        Color ink = new("182438");
        Color accent = new("267acc");
        float radius = side * 0.43f;
        face.DrawRect(area, new Color("e5edf8"));
        face.DrawCircle(center, radius, new Color("b8c7dc"), antialiased: true);
        face.DrawCircle(center, radius * 0.97f, Colors.White, antialiased: true);
        for (int index = 0; index < 60; index++)
        {
            var direction = Direction(index / 60f);
            bool hour = index % 5 == 0;
            face.DrawLine(center + direction * radius * (hour ? 0.82f : 0.88f), center + direction * radius * 0.92f,
                hour ? ink : new Color("8391a7"), Mathf.Max(1, radius * (hour ? 0.029f : 0.012f)), true);
            if (hour)
                Text(face, font, (index == 0 ? 12 : index / 5).ToString(CultureInfo.InvariantCulture), center + direction * radius * 0.70f,
                    radius * 0.33f, radius * 0.22f, ink);
        }
        Hand((_time.Hour + _time.Minute / 60f) / 12, 0.48f, 0.061f, ink);
        Hand((_time.Minute + _time.Second / 60f) / 60, 0.65f, 0.040f, ink);
        Hand(_time.Second / 60f, 0.77f, 0.020f, accent);
        face.DrawCircle(center, radius * 0.052f, accent, antialiased: true);

        void Hand(float turn, float length, float width, Color color)
        {
            var direction = Direction(turn);
            face.DrawLine(center - direction * radius * 0.08f, center + direction * radius * length, color, Mathf.Max(1, radius * width), true);
        }
        static Vector2 Direction(float turn) => Vector2.FromAngle(turn * Mathf.Tau - Mathf.Pi / 2);
    }

    private static void DrawTime(Control face, Font font, string digits, string period, Vector2 center, float width, float size, Color ink)
    {
        if (period.Length > 0)
        {
            center.Y -= size * 0.14f;
            Text(face, font, period, center + new Vector2(0, size * 0.69f), width, size * 0.36f, ink);
        }
        Text(face, font, digits, center, width, size, ink);
    }

    private static void Text(Control face, Font font, string text, Vector2 center, float width, float height, Color ink)
    {
        if (text.Length == 0)
            return;
        int size = Mathf.Max(1, (int)height);
        float actual = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        if (actual > width)
        {
            size = Mathf.Max(1, (int)(size * width / actual));
            actual = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        }
        float baseline = (font.GetAscent(size) - font.GetDescent(size)) / 2;
        face.DrawString(font, center + new Vector2(-actual / 2, baseline), text, HorizontalAlignment.Left, -1, size, ink);
    }
}
