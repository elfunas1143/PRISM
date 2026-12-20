using System.Globalization;
using Godot;
using ProjectLauncher.Core;

/// <summary>The twelve new analog styles (2026-12-20).</summary>
internal sealed partial class GridAnalogDesigns
{
    private void SimpleHands(float cx, float cy, float r, Color ink, Color? second, float hour, float minute)
    {
        Shape(cx, cy, hour, ink, Baton(r * 0.5f, 4.4f, 6));
        Shape(cx, cy, minute, ink, Baton(r * 0.76f, 3.2f, 6));
        if (second is { } colour && SecondHand)
            Hand(cx, cy, SecondAngle, r * 0.82f, 10, 1.2f, colour);
        c.Circle(cx, cy, 3.4f, second ?? ink);
    }

    private (DateTime Time, string Name) Zone(string option, int fallback)
    {
        int city = clock.Choice(option, fallback, GridClockZones.Cities.Count - 1);
        var entry = GridClockZones.Cities[city];
        return (GridClockZones.Time(city, now), Spanish ? entry.Spanish : entry.English);
    }

    private void WorldClock()
    {
        var ink = Hex("1b2440");
        var (other, name) = Zone("city", 0);
        if (!Wide)
        {
            c.Fill(Hex("eef2f8"));
            const float r = 76;
            c.Circle(84, Y, r, White);
            c.Outline(84, Y, r, 3, Hex("d5dbe6"));
            ArcDegrees(84, Y, r - 7, 90, 270, 7, Hex("ffd36b"));
            ArcDegrees(84, Y, r - 7, 270, 450, 7, Hex("1c2440", 0.9f));
            Numbers(84, Y, r - 7, ["0", "", "", "", "", "", "6", "", "", "", "", "", "12", "", "", "", "", "", "18", "", "", "", "", ""], Black, 6.5f, Hex("5a6a8f"));
            Ticks(84, Y, r - 18, r - 13, 12, ink, 2);
            c.Text(Black, Upper(name), 84, Y + r * 0.38f, 8, Hex("2f7bff"), HorizontalAlignment.Center, 90, 0.1f);
            SimpleHands(84, Y, r * 0.82f, ink, Hex("e2483d"), HourAngle, MinuteAngle);
            // The second zone on the 24-hour ring, midnight at the bottom.
            float zone = ((float)other.TimeOfDay.TotalHours + 12) * 15;
            Shape(84, Y, zone, Hex("2f7bff"), [new(-1.4f, 0), new(-1.4f, -r + 16), new(0, -r + 10), new(1.4f, -r + 16), new(1.4f, 0)]);
            return;
        }
        c.Vertical(Hex("f7f9fc"), Hex("e7edf6"));
        var (third, thirdName) = Zone("city2", 1);
        float step = W / 3;
        void Mini(float cx, DateTime time, string label, string caption)
        {
            bool night = time.Hour is < 7 or >= 19;
            const float r = 40;
            c.Circle(cx, 66, r, night ? Hex("1c2440") : White);
            Ticks(cx, 66, r - 4, r - 1, 12, night ? Hex("8f9bc0") : Hex("9aa3b5"), 1.2f);
            float hour = (time.Hour % 12 + time.Minute / 60f) * 30, minute = (time.Minute + time.Second / 60f) * 6;
            SimpleHands(cx, 66, r, night ? Hex("e9ecf6") : ink, null, hour, minute);
            c.Text(Black, Upper(label), cx, 120, 10, ink, HorizontalAlignment.Center, step - 12, 0.08f);
            c.Text(Bold, caption, cx, 134, 9, Hex("5a6a8f"), HorizontalAlignment.Center, step - 12);
        }
        Mini(step / 2, now, T("Aquí", "Here"), Date ? $"{DayShort} {now.Day}" : HourMinute);
        Mini(step * 1.5f, other, name, GridClockZones.Difference(now, other, culture));
        Mini(step * 2.5f, third, thirdName, GridClockZones.Difference(now, third, culture));
    }

    private void Complications()
    {
        var ink = Hex("1b2440");
        void Sub(float cx, float cy, float r, float angle, string[] labels, string title)
        {
            c.Circle(cx, cy, r, Hex("f1f3f7"));
            c.Outline(cx, cy, r, 1, Hex("c9d0dc"));
            Ticks(cx, cy, r - 3, r - 1, labels.Length, Hex("8a93a6"), 0.8f);
            Numbers(cx, cy, r - 8, labels, Black, r > 20 ? 5.5f : 4.6f, Hex("5a6a8f"));
            Hand(cx, cy, angle, r * 0.7f, 2, 1.4f, Hex("e2483d"));
            c.Circle(cx, cy, 1.6f, ink);
            c.Text(Black, title, cx, cy + r * 0.42f, 5, ink, HorizontalAlignment.Center);
        }
        void Dial(float cx, float r)
        {
            c.Circle(cx, Y, r, White);
            c.Outline(cx, Y, r, 3, ink);
            Ticks(cx, Y, r - 6, r - 3, 60, Hex("8a93a6"), 0.8f, 5);
            Ticks(cx, Y, r - 9, r - 3, 12, ink, 2.4f);
            int weekday = ((int)now.DayOfWeek + 6) % 7;
            string[] days = Spanish ? ["L", "M", "X", "J", "V", "S", "D"] : ["M", "T", "W", "T", "F", "S", "S"];
            string[] months = Spanish ? ["E", "F", "M", "A", "M", "J", "J", "A", "S", "O", "N", "D"] : ["J", "F", "M", "A", "M", "J", "J", "A", "S", "O", "N", "D"];
            var dates = Enumerable.Range(1, 31).Select(day => day % 7 == 1 ? day.ToString(CultureInfo.InvariantCulture) : "").ToArray();
            Sub(cx - r * 0.42f, Y, r * 0.26f, weekday * 360f / 7, days, T("DÍA", "DAY"));
            Sub(cx + r * 0.42f, Y, r * 0.26f, (now.Day - 1) * 360f / 31, dates, T("FECHA", "DATE"));
            Sub(cx, Y + r * 0.44f, r * 0.24f, (now.Month - 1) * 30, months, T("MES", "MONTH"));
            Shape(cx, Y, HourAngle, ink, Dauphine(r * 0.52f, 4));
            Shape(cx, Y, MinuteAngle, ink, Dauphine(r * 0.8f, 3.2f));
            if (SecondHand)
                Hand(cx, Y, SecondAngle, r * 0.86f, 12, 1, Hex("e2483d"));
            c.Circle(cx, Y, 3, ink);
        }
        if (!Wide)
        {
            c.Fill(Hex("e7ebf2"));
            Dial(84, 76);
            return;
        }
        c.Fill(ink);
        Dial(84, 72);
        float space = (W - 186 - 22) / 2;
        float weekX = 186 + space / 2, yearX = 186 + space * 1.5f;
        void Counter(float x, int ticks, float fraction, Color colour, string label, string value)
        {
            c.Circle(x, Y, 32, Hex("f1f3f7"));
            Ticks(x, Y, 29, 31, ticks, Hex("8a93a6"), 0.8f);
            ArcDegrees(x, Y, 26, 0, fraction * 360, 3, colour);
            c.Text(Black, Upper(label), x, 40, 10, new Color(1, 1, 1, 0.7f), HorizontalAlignment.Center, space, 0.1f);
            c.Text(Black, value, x, Y, 17, ink, HorizontalAlignment.Center, 50);
        }
        Counter(weekX, 52, WeekOfYear / 52f, Hex("2f7bff"), T("Semana", "Week"), WeekOfYear.ToString(culture));
        Counter(yearX, 12, YearFraction, Hex("e2483d"), T("Año", "Year"), $"{Mathf.RoundToInt(YearFraction * 100)} %");
        if (Date)
            c.Text(Black, $"{Capital(DayName)} {DayAndMonth}", (186 + W - 22) / 2, 150, 13, new Color(1, 1, 1, 0.8f), HorizontalAlignment.Center, W - 208);
    }

    private void MinutePie()
    {
        var slice = Colour("slice", "ff8a3d");
        Color plate = slice.Lerp(White, 0.68f), ink = slice.Darkened(0.72f), back = slice.Lerp(White, 0.88f);
        void Dial(float cx, float r)
        {
            c.Circle(cx, Y, r, plate);
            Pie(cx, Y, r - 4, 0, MinuteAngle, slice);
            Ticks(cx, Y, r - 8, r - 3, 12, new Color(ink, 0.5f), 2);
            Shape(cx, Y, HourAngle, ink, Baton(r * 0.5f, 7));
            c.Circle(cx, Y, 6, ink);
            c.Text(Black, $"{now.Minute} min", cx, Y + r * 0.5f, 12, new Color(ink, 0.7f), HorizontalAlignment.Center);
        }
        c.Fill(back);
        if (!Wide)
        {
            Dial(84, 74);
            return;
        }
        Dial(84, 70);
        int left = 60 - now.Minute;
        float x = 178 + c.Text(Bold, T("Faltan ", "In "), 178, 64, 16, ink);
        x += c.Text(Black, left.ToString(culture), x, 62, 34, ink) + 6;
        c.Text(Bold, "min", x, 64, 16, ink);
        string next = now.Date.AddHours(now.Hour + 1).ToString(culture.DateTimeFormat.ShortTimePattern.Contains('H') ? "HH:mm" : "h:mm", CultureInfo.InvariantCulture);
        c.Text(Bold, T($"para las {next}", $"until {next}"), 178, 92, 15, new Color(ink, 0.75f), maxWidth: Room());
        if (Date)
            c.Text(Black, Upper($"{DayShort} {now.Day} {MonthShort}"), 178, 118, 12, new Color(ink, 0.7f), maxWidth: Room(), spacing: 0.1f);
    }

    private void RotatingRing()
    {
        Color ink = Hex("1b2440"), faint = Hex("b8c0d0"), red = Hex("e2483d");
        c.Fill(Hex("f6f3ec"));
        float hours = now.Hour % 12 + now.Minute / 60f + now.Second / 3600f;
        if (!Wide)
        {
            const float r = 54;
            float cy = Y + r * 0.92f, radius = r * 1.2f;
            for (int index = 0; index < 12; index++)
            {
                float angle = index * 30 - hours * 30;
                var at = Pol(84, cy, radius, angle);
                if (at.Y > 175)
                    continue;
                bool current = index == (int)hours % 12;
                c.Text(Serif, (index == 0 ? 12 : index).ToString(culture), at.X, at.Y, current ? 26 : 15, current ? ink : faint, HorizontalAlignment.Center);
            }
            Ticks(84, cy, radius + 16, radius + 22, 60, Hex("8a93a6"), 0.8f, 0, -hours * 30);
            float top = cy - radius - 30;
            c.Poly(red, 84, top, 78, top - 10, 90, top - 10);
            c.Text(Black, T($"y {now.Minute} min", $"and {now.Minute} min"), 84, 152, 14, ink, HorizontalAlignment.Center);
            return;
        }
        float centre = W / 2, minute = now.Minute + now.Second / 60f;
        for (int index = 0; index < 60; index += 5)
        {
            float x = centre + (index - minute) * 11;
            if (x is < -20 or > 900 || x > W + 20)
                continue;
            bool near = Math.Abs(index - minute) < 2.5f;
            c.Text(Serif, index.ToString(culture), x, 124, near ? 18 : 12, near ? ink : Hex("a4acbd"), HorizontalAlignment.Center);
        }
        for (int index = 0; index <= 60; index++)
        {
            float x = centre + (index - minute) * 11;
            if (x < 0 || x > W)
                continue;
            c.Line(x, 140, x, index % 5 == 0 ? 150 : 146, 1, Hex("8a93a6"));
        }
        c.Line(centre, 96, centre, 160, 2, red);
        string hourText = (now.Hour % 12 == 0 ? 12 : now.Hour % 12).ToString(culture);
        if (culture.DateTimeFormat.ShortTimePattern.Contains('H'))
            hourText = now.Hour.ToString(culture);
        float width = c.Measure(Serif, hourText, 52) + c.Measure(Serif, " h", 28);
        float hx = centre - width / 2;
        hx += c.Text(Serif, hourText, hx, 44, 52, ink);
        c.Text(Serif, " h", hx, 52, 28, Hex("a4acbd"));
        if (Date)
            c.Text(Black, Upper($"{DayName} {now.Day} {MonthShort}"), centre, 80, 11, Hex("5a6a8f"), HorizontalAlignment.Center, W - 40, 0.1f);
    }

    private void Orbits()
    {
        void System(float cx, float cy, float r)
        {
            c.Outline(cx, cy, r * 0.45f, 1, Hex("3b4a80"));
            c.Outline(cx, cy, r * 0.78f, 1, Hex("3b4a80"));
            for (int index = 0; index < 60; index++)
                ArcDegrees(cx, cy, r * 0.96f, index * 6, index * 6 + 2, 0.6f, Hex("3b4a80"));
            c.Glow(cx, cy, r * 0.3f, r * 0.3f, Hex("ffb02e", 0.3f));
            c.Radial(cx, cy, r * 0.16f, r * 0.16f, Hex("fff3b0"), Hex("ffb02e"));
            Ticks(cx, cy, r * 0.96f - 2, r * 0.96f + 2, 12, Hex("5a6aa6"), 1);
            var planet = Pol(cx, cy, r * 0.45f, HourAngle);
            c.Circle(planet.X, planet.Y, r * 0.11f, Hex("ff6b8a"));
            int hour = now.Hour % 12 == 0 ? 12 : now.Hour % 12;
            c.Text(Black, hour.ToString(culture), planet.X, planet.Y, r * 0.1f, White, HorizontalAlignment.Center);
            var moon = Pol(cx, cy, r * 0.78f, MinuteAngle);
            c.Circle(moon.X, moon.Y, r * 0.085f, Hex("61c9ff"));
            c.Text(Black, now.Minute.ToString("00", culture), moon.X, moon.Y, r * 0.08f, Hex("0b1030"), HorizontalAlignment.Center);
            if (SecondHand)
            {
                var satellite = Pol(cx, cy, r * 0.96f, SecondAngle);
                c.Circle(satellite.X, satellite.Y, 2.4f, White);
            }
        }
        if (!Wide)
        {
            c.Fill(Hex("0b1030"));
            Stars(168, 24, 41, false);
            System(84, 84, 76);
            return;
        }
        c.Horizontal(Hex("0b1030"), Hex("1a2160"), -1, -1, W + 2, 170);
        Stars(W, 24, 41, false);
        System(84, 84, 74);
        var ink = Hex("e9ecf6");
        int hours = now.Hour % 12 == 0 ? 12 : now.Hour % 12;
        c.Circle(184, 60, 6, Hex("ff6b8a"));
        c.Text(Black, T($"{hours} horas", $"{hours} hours"), 198, 60, 14, ink, maxWidth: Room(198));
        c.Circle(184, 84, 5, Hex("61c9ff"));
        c.Text(Black, T($"{now.Minute} minutos", $"{now.Minute} minutes"), 198, 84, 14, ink, maxWidth: Room(198));
        if (Date)
            c.Text(Black, Upper($"{DayShort} {now.Day} {MonthShort}"), 178, 114, 12, new Color(ink, 0.7f), maxWidth: Room(), spacing: 0.1f);
    }

    private void Radar()
    {
        var green = Colour("screen", "49f2a1");
        float sweep = (now.Second + (reduceMotion ? 0 : now.Millisecond / 1000f)) * 6;
        void Scope(float cx, float r)
        {
            c.Radial(cx, Y, r, r, Hex("0d3a26"), Hex("04140d"));
            foreach (float k in new[] { 0.33f, 0.66f, 1f })
                c.Outline(cx, Y, r * k, 0.7f, new Color(green, 0.45f));
            c.Line(cx - r, Y, cx + r, Y, 0.6f, new Color(green, 0.35f));
            c.Line(cx, Y - r, cx, Y + r, 0.6f, new Color(green, 0.35f));
            Ticks(cx, Y, r - 4, r, 12, green, 1.4f);
            for (int step = 0; step < 12; step++)
                Pie(cx, Y, r, sweep - 60 + step * 5, sweep - 55 + step * 5, new Color(green, 0.04f * step));
            Hand(cx, Y, sweep, r, 0, 1.4f, green);
            var hour = Pol(cx, Y, r * 0.5f, HourAngle);
            c.Circle(hour.X, hour.Y, 6, new Color(green, 0.25f));
            c.Circle(hour.X, hour.Y, 3.4f, green);
            var minute = Pol(cx, Y, r * 0.82f, MinuteAngle);
            c.Circle(minute.X, minute.Y, 5, new Color(1, 1, 1, 0.25f));
            c.Circle(minute.X, minute.Y, 2.6f, White);
        }
        c.Fill(Hex("04140d"));
        if (!Wide)
        {
            Scope(84, 74);
            return;
        }
        Scope(84, 72);
        int hours = now.Hour % 12 == 0 ? 12 : now.Hour % 12;
        c.Circle(182, 60, 4, green);
        c.Text(Mono, $"{T("HORA", "HOUR")}   {hours,2} · {Mathf.RoundToInt(HourAngle):000}°", 192, 60, 12, green, maxWidth: Room(192));
        c.Circle(182, 82, 4, White);
        c.Text(Mono, $"{T("MINUTO", "MINUTE")} {now.Minute,2} · {Mathf.RoundToInt(MinuteAngle):000}°", 192, 82, 12, green, maxWidth: Room(192));
        if (Date)
            c.Text(Mono, ShortDate, 178, 110, 12, new Color(green, 0.6f), maxWidth: Room());
    }

    private void Speedometer()
    {
        void Gauge(float cx, float cy, float r, float value, float maximum, string shown, string label, Color colour)
        {
            const float start = -120, end = 120;
            float angle = start + (end - start) * value / maximum;
            ArcDegrees(cx, cy, r, start, end, 9, Hex("262b3a"));
            ArcDegrees(cx, cy, r, start, angle, 9, colour);
            for (int index = 0; index <= 12; index++)
            {
                var a = Pol(cx, cy, r - 12, start + index * 20);
                var b = Pol(cx, cy, r - 7, start + index * 20);
                c.Line(a.X, a.Y, b.X, b.Y, 1.2f, Hex("8a93a6"));
            }
            Hand(cx, cy, angle, r - 10, 8, 2.4f, White);
            c.Circle(cx, cy, 5, White);
            c.Circle(cx, cy, 2, colour);
            c.Text(Condensed, shown, cx, cy + r * 0.46f, 26, White, HorizontalAlignment.Center);
            c.Text(Black, label, cx, cy + r * 0.46f + 16, 8, Hex("8a93a6"), HorizontalAlignment.Center, spacing: 0.14f);
        }
        c.Fill(Hex("0b0d14"));
        float hours = now.Hour % 12 + now.Minute / 60f;
        int hourShown = now.Hour % 12 == 0 ? 12 : now.Hour % 12;
        if (!Wide)
        {
            c.Glow(84, 76, 110, 110, Hex("1b2030"));
            Gauge(84, 88, 64, hours, 12, hourShown.ToString(culture), T("HORAS", "HOURS"), Colour("hourColour", "ff4d4d"));
            ArcDegrees(84, 88, 50, -120, -120 + 240 * (now.Minute + now.Second / 60f) / 60, 3, Colour("minuteColour", "ffb02e"));
            return;
        }
        c.Glow(W / 2, 84, W / 2, 110, Hex("1b2030"));
        Gauge(W * 0.27f, 88, 66, hours, 12, hourShown.ToString(culture), T("HORAS", "HOURS"), Colour("hourColour", "ff4d4d"));
        Gauge(W * 0.73f, 88, 66, now.Minute + now.Second / 60f, 60, now.Minute.ToString(culture), T("MINUTOS", "MINUTES"), Colour("minuteColour", "ffb02e"));
        if (Date)
            c.Text(Black, Upper($"{DayShort} {now.Day} {MonthShort}"), W / 2, 16, 11, Hex("8a93a6"), HorizontalAlignment.Center, spacing: 0.1f);
    }

    private static readonly string[] RuneMarks = ["ᚠ", "ᚢ", "ᚦ", "ᚨ", "ᚱ", "ᚲ", "ᚷ", "ᚹ", "ᚺ", "ᚾ", "ᛁ", "ᛃ"];
    private static Font? _runes;
    /// <summary>Runic letters come with Segoe UI Historic on Windows 10 and 11.</summary>
    private static Font RuneFont => _runes ??= new SystemFont { FontNames = ["Segoe UI Historic", "Segoe UI Symbol", "Segoe UI"] };

    private void Runes()
    {
        Color gold = Hex("d8c38a"), frame = Hex("b79a5a"), gem = Colour("gem", "7cf2ff");
        int lit = now.Hour % 12;
        void Dial(float cx, float r)
        {
            c.Radial(cx, Y, r, r, Hex("3a2a5e"), Hex("140c24"));
            c.Outline(cx, Y, r, 3, frame);
            c.Outline(cx, Y, r - 20, 0.8f, new Color(frame, 0.6f));
            for (int index = 0; index < 12; index++)
            {
                var at = Pol(cx, Y, r - 10, index * 30);
                if (index == lit)
                    c.Glow(at.X, at.Y, 9, 9, new Color(gem, 0.45f));
                c.Text(RuneFont, RuneMarks[index], at.X, at.Y, 11, index == lit ? gem : gold, HorizontalAlignment.Center);
            }
            Shape(cx, Y, HourAngle, gold, [new(0, 6), new(-4, -4), new(0, -r * 0.48f), new(4, -4)]);
            Shape(cx, Y, MinuteAngle, gold, [new(0, 6), new(-3, -4), new(0, -r * 0.7f), new(3, -4)]);
            if (SecondHand)
                Hand(cx, Y, SecondAngle, r * 0.78f, 6, 0.8f, new Color(gem, 0.8f));
            c.Poly(gem, cx, Y - 8, cx + 6, Y, cx, Y + 8, cx - 6, Y);
            c.PolyLine(White, 0.8f, new(cx, Y - 8), new(cx + 6, Y), new(cx, Y + 8), new(cx - 6, Y), new(cx, Y - 8));
        }
        if (!Wide)
        {
            c.Fill(Hex("140c24"));
            Dial(84, 74);
            return;
        }
        c.Horizontal(Hex("140c24"), Hex("2a1a48"), -1, -1, W + 2, 170);
        Dial(84, 72);
        string[] days = Spanish
            ? ["Día del Sol", "Día de la Luna", "Día de Marte", "Día de Mercurio", "Día de Júpiter", "Día de Venus", "Día de Saturno"]
            : ["Day of the Sun", "Day of the Moon", "Day of Mars", "Day of Mercury", "Day of Jupiter", "Day of Venus", "Day of Saturn"];
        string[] moons = Spanish
            ? ["Luna del Lobo", "Luna de Nieve", "Luna del Gusano", "Luna Rosa", "Luna de las Flores", "Luna de Fresa", "Luna del Ciervo", "Luna del Esturión", "Luna de la Cosecha", "Luna del Cazador", "Luna del Castor", "Luna de Hielo"]
            : ["Wolf Moon", "Snow Moon", "Worm Moon", "Pink Moon", "Flower Moon", "Strawberry Moon", "Buck Moon", "Sturgeon Moon", "Harvest Moon", "Hunter's Moon", "Beaver Moon", "Ice Moon"];
        float x = 178 + c.Text(Black, Upper(T("Runa de la hora · ", "Rune of the hour · ")), 178, 52, 11, gem, spacing: 0.1f);
        c.Text(RuneFont, RuneMarks[lit], x, 52, 12, gem);
        c.Text(Serif, days[(int)now.DayOfWeek], 178, 82, 26, gold, maxWidth: Room());
        if (Date)
            c.Text(Black, T($"{now.Day} de la {moons[now.Month - 1]}", $"{now.Day} of the {moons[now.Month - 1]}"), 178, 110, 13, new Color(gold, 0.8f), maxWidth: Room());
    }

    private void Vinyl()
    {
        var label = Colour("label", "e94e77");
        float spin = reduceMotion ? 0 : (now.Second + now.Millisecond / 1000f) * 6;
        void Record(float cx, float r)
        {
            c.Circle(cx, Y, r, Hex("111111"));
            for (int index = 0; index < 9; index++)
                c.Outline(cx, Y, r - 4 - index * r * 0.06f, 0.7f, Hex("2a2a2a"));
            ArcDegrees(cx, Y, r - 8, 300 + spin, 340 + spin, 10, new Color(1, 1, 1, 0.18f));
            ArcDegrees(cx, Y, r - 8, 120 + spin, 150 + spin, 6, new Color(1, 1, 1, 0.1f));
            c.Circle(cx, Y, r * 0.42f, label);
            Ticks(cx, Y, r * 0.42f - 4, r * 0.42f - 1, 12, White, 1.4f);
            Hand(cx, Y, HourAngle, r * 0.22f, 0, 3, White);
            Hand(cx, Y, MinuteAngle, r * 0.34f, 0, 2, White);
            c.Circle(cx, Y, 2.4f, Hex("111111"));
        }
        void Arm(float bx, float by, float tx, float ty)
        {
            c.Circle(bx, by, 9, Hex("c9ced8"));
            c.Circle(bx, by, 4, Hex("7a8090"));
            c.PolyLine(Hex("c9ced8"), 3, new(bx, by), new(tx + 10, ty - 14), new(tx, ty));
            c.Turn(30, tx, ty);
            c.Round(tx - 5, ty - 3, 10, 7, 1, Hex("7a8090"));
            c.Straight();
        }
        c.Diagonal(Hex("f2ede4"), Hex("ddd3c2"));
        if (!Wide)
        {
            Record(80, 72);
            Arm(150, 22, 120, 120);
            return;
        }
        Record(84, 72);
        Arm(176, 22, 128, 120);
        var ink = Hex("3a2f24");
        float room = Room(200);
        var playing = GridAnalogFace.NowPlaying?.Invoke();
        c.Text(Black, Upper(playing is null ? T("Cara A", "Side A") : T("Sonando", "Now playing")), 200, 44, 11, label, maxWidth: room, spacing: 0.1f);
        c.Text(Black, playing?.Title ?? Capital($"{DayPartName} {T("de", "of")} {DayName}"), 200, 68, 18, ink, maxWidth: room);
        c.Text(Bold, playing?.Artist ?? (Date ? $"{Capital(DayName)} {now.Day} {MonthShort}" : HourMinute), 200, 90, 13, new Color(ink, 0.7f), maxWidth: room);
        float progress = playing?.Progress ?? DayFraction;
        c.Round(200, 106, room, 4, 2, new Color(ink, 0.15f));
        c.Round(200, 106, room * Mathf.Clamp(progress, 0, 1), 4, 2, label);
    }

    private void Bauhaus()
    {
        Color red = Hex("e63a2e"), blue = Hex("2459c6"), yellow = Hex("f2c230"), ink = Hex("111111");
        void Dial(float cx, float r)
        {
            c.Circle(cx, Y, r, Hex("f4efe4"));
            Pie(cx, Y, r, 270, 360, red);
            Pie(cx, Y, r, 90, 180, blue);
            c.Rect(cx - r * 0.7f, Y + r * 0.18f, r * 0.5f, r * 0.5f, yellow);
            Shape(cx, Y, HourAngle, ink, Baton(r * 0.5f, 7));
            Shape(cx, Y, MinuteAngle, ink, Baton(r * 0.82f, 4));
            if (SecondHand)
                Hand(cx, Y, SecondAngle, r * 0.84f, 0, 1.4f, ink);
            c.Circle(cx, Y, 6, ink);
        }
        c.Fill(Hex("f4efe4"));
        if (!Wide)
        {
            Dial(84, 74);
            return;
        }
        Dial(84, 72);
        c.Rect(196, 22, 12, 124, ink);
        c.Circle(W - 36, 132, 22, blue);
        float room = Room(224);
        c.Text(Black, Upper(DayShort), 224, 46, 40, ink, maxWidth: room);
        c.Text(Black, now.Day.ToString(culture), 224, 88, 40, red, maxWidth: room);
        if (Date)
            c.Text(Black, Upper(MonthName), 224, 122, 12, ink, maxWidth: room - 50, spacing: 0.12f);
    }

    private static readonly string[][] PaperPalettes =
    [
        ["fff1e6", "ffd9c2", "ffb38a", "ff8a65", "e2604a", "7a2a1a"], ["eafaf3", "c8f0dc", "92dcb8", "5cc399", "2f9a73", "14513b"],
        ["f3eefe", "ddd0fb", "bda6f4", "9a7ce8", "7650cf", "36206e"], ["eaf3fd", "c8e0fa", "97c4f2", "6aa6e8", "3f80d2", "17396b"]
    ];

    private void PaperCut()
    {
        string[] palette = PaperPalettes[clock.Choice("paper", 0, PaperPalettes.Length - 1)];
        var shadow = new Color(Hex(palette[5]), 0.22f);
        void Layers(float cx, float r)
        {
            float[] sizes = [1, 0.82f, 0.64f, 0.46f];
            for (int layer = 0; layer < 4; layer++)
            {
                var flat = new float[48];
                for (int index = 0; index < 24; index++)
                {
                    var at = Pol(cx, Y, r * sizes[layer] * (index % 2 == 1 ? 0.94f : 1), index * 15);
                    flat[index * 2] = at.X;
                    flat[index * 2 + 1] = at.Y;
                }
                var offset = flat.Select((value, index) => index % 2 == 1 ? value + 2 + layer : value).ToArray();
                c.Poly(shadow, offset);
                c.Poly(Hex(palette[layer + 1]), flat);
            }
            for (int index = 0; index < 4; index++)
            {
                var at = Pol(cx, Y, r * 0.9f, index * 90);
                c.Circle(at.X, at.Y, 3, White);
            }
            Shape(cx + 1, Y + 2, HourAngle, shadow, Leaf(r * 0.5f, 6));
            Shape(cx, Y, HourAngle, White, Leaf(r * 0.5f, 6));
            Shape(cx + 1, Y + 2, MinuteAngle, shadow, Leaf(r * 0.78f, 4.6f));
            Shape(cx, Y, MinuteAngle, White, Leaf(r * 0.78f, 4.6f));
            c.Circle(cx, Y, 4, Hex(palette[5]));
        }
        c.Fill(Hex(palette[0]));
        if (!Wide)
        {
            Layers(84, 74);
            return;
        }
        var hill = new List<float> { 196, 169 };
        var low = new List<float> { 230, 169 };
        for (float x = 196; x <= W + 4; x += 8)
        {
            float t = (x - 196) / (W - 196);
            hill.Add(x);
            hill.Add(150 - t * 50 + Mathf.Sin(t * 5) * 8);
        }
        hill.Add(W + 4);
        hill.Add(169);
        for (float x = 230; x <= W + 4; x += 8)
        {
            float t = (x - 230) / (W - 230);
            low.Add(x);
            low.Add(160 - t * 24 + Mathf.Sin(t * 6 + 1) * 5);
        }
        low.Add(W + 4);
        low.Add(169);
        c.Poly(Hex(palette[1]), [.. hill]);
        c.Poly(Hex(palette[2]), [.. low]);
        Layers(84, 72);
        var ink = Hex(palette[5]);
        c.Text(Black, Capital(DayName), 200, 50, 30, ink, maxWidth: Room(200));
        if (Date)
            c.Text(Heavy, DayAndMonth, 200, 80, 16, ink, maxWidth: Room(200));
    }

    private void Compass()
    {
        Color brown = Hex("6b4a2a"), red = Hex("c23a2a");
        void Dial(float cx, float r)
        {
            c.Circle(cx, Y, r, brown);
            Disc(cx, Y, r - 6, Hex("f6ecd2"), Hex("d8c69c"));
            Ticks(cx, Y, r - 12, r - 8, 72, brown, 0.6f);
            Numbers(cx, Y, r - 19, Spanish ? ["N", "", "", "E", "", "", "S", "", "", "O", "", ""] : ["N", "", "", "E", "", "", "S", "", "", "W", "", ""], SerifBold, 12, brown);
            c.Poly(new Color(brown, 0.12f), cx, Y - r * 0.6f, cx + 6, Y, cx, Y + r * 0.6f, cx - 6, Y);
            Shape(cx, Y, HourAngle, red, [new(0, 0), new(-5, 0), new(0, -r * 0.52f), new(5, 0)]);
            Shape(cx, Y, HourAngle + 180, Hex("3a3a3a"), [new(0, 0), new(-5, 0), new(0, -r * 0.3f), new(5, 0)]);
            Shape(cx, Y, MinuteAngle, Hex("3a2a1a"), [new(-1.4f, 0), new(0, -r * 0.74f), new(1.4f, 0)]);
            if (SecondHand)
                Hand(cx, Y, SecondAngle, r * 0.8f, 6, 0.8f, new Color(red, 0.7f));
            c.Circle(cx, Y, 3, Hex("b8963a"));
        }
        if (!Wide)
        {
            c.Diagonal(Hex("4a3420"), Hex("2a1c10"));
            Dial(84, 76);
            return;
        }
        c.Diagonal(Hex("e9dcbc"), Hex("cdb98c"));
        var path = new List<Vector2>();
        for (float x = 196; x <= W - 20; x += 4)
        {
            float t = (x - 196) / (W - 216);
            path.Add(new(x, 112 - Mathf.Sin(t * 5.5f) * 16 - t * 8));
        }
        for (int index = 0; index + 1 < path.Count; index += 3)
            c.Line(path[index].X, path[index].Y, path[Math.Min(path.Count - 1, index + 1)].X, path[Math.Min(path.Count - 1, index + 1)].Y, 2, Hex("8a6a3a"));
        var end = path[^1];
        c.Stroke(end.X - 4, end.Y - 4, end.X + 4, end.Y + 4, 3, red);
        c.Stroke(end.X + 4, end.Y - 4, end.X - 4, end.Y + 4, 3, red);
        Dial(84, 72);
        var ink = Hex("3a2a1a");
        c.Text(Black, Upper(T("Diario de viaje", "Travel log")), 200, 36, 11, new Color(ink, 0.75f), maxWidth: Room(200), spacing: 0.1f);
        if (Date)
            c.Text(Serif, $"{Capital(DayName)} {now.Day}", 200, 60, 24, ink, maxWidth: Room(200));
    }
}
