using System.Globalization;
using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The designs of the last game, random game, image, application and music widgets in 1 × 1 and 2 × 1 (and the larger
/// pictures), drawn in the units of their mock-ups through <see cref="GridClockCanvas"/> (2026-12-20).
/// </summary>
internal sealed partial class GridWidgetDesigns(GridWidgetKind kind, GridWidgetLook look, GridWidgetData data, CultureInfo culture,
    DateTime now, bool reduceMotion, bool selected)
{
    private GridClockCanvas c = null!;
    private bool Wide => c.Wide;
    private float W => c.W;
    private bool Spanish => culture.TwoLetterISOLanguageName == "es";
    private string T(string spanish, string english) => Spanish ? spanish : english;
    private float Motion => reduceMotion ? 0 : (float)(now.TimeOfDay.TotalSeconds % 3600);
    private static readonly Color White = Colors.White;
    private static readonly Color Ink = new("1b2440");

    public void Draw(Control face, Rect2 area)
    {
        c = new GridClockCanvas(face, area, stretch: kind == GridWidgetKind.Image);
        switch (kind)
        {
            case GridWidgetKind.LastGame: LastGame(); break;
            case GridWidgetKind.RandomGame: RandomGame(); break;
            case GridWidgetKind.Image: Image(); break;
            case GridWidgetKind.App: App(); break;
            case GridWidgetKind.Music: Music(); break;
        }
        c.Straight();
    }

    // ── Shared pieces ──────────────────────────────────────────────────────────

    private static Font Black => GridClockDesigns.Black;
    private static Font Bold => GridClockDesigns.Bold;
    private static Font Heavy => GridClockDesigns.Heavy;
    private static Font Regular => GridClockDesigns.Regular;
    private static Font Serif => GridClockDesigns.Serif;
    private static Font Mono => GridClockDesigns.Mono;
    private static Font Hand => GridClockDesigns.Hand;
    private static Font Condensed => GridClockDesigns.Condensed;
    private static Font Rounded => GridClockDesigns.Rounded;

    private static Color Hex(string value) => new(value);
    private static Color Hex(string value, float alpha) => new(new Color(value), alpha);
    private string Upper(string text) => text.ToUpper(culture);

    /// <summary>A rounded label; y is its middle. Returns its width.</summary>
    private float Pill(Font font, string text, float x, float y, float size, Color ink, Color fill, float padX = 9, float padY = 4,
        HorizontalAlignment align = HorizontalAlignment.Left, float maxWidth = 0, float spacing = 0)
    {
        if (maxWidth > 0)
            size = c.Fit(font, text, size, maxWidth - padX * 2, spacing);
        float width = c.Measure(font, text, size, spacing) + padX * 2, height = size * 1.1f + padY * 2;
        float left = align switch { HorizontalAlignment.Center => x - width / 2, HorizontalAlignment.Right => x - width, _ => x };
        c.Round(left, y - height / 2, width, height, height / 2, fill);
        c.Text(font, text, left + padX, y, size, ink, spacing: spacing);
        return width;
    }

    /// <summary>A picture fitted inside a box, keeping its proportions; returns where it went.</summary>
    private Rect2 Contain(Texture2D texture, float x, float y, float w, float h, Color? modulate = null)
    {
        var size = texture.GetSize();
        float scale = Mathf.Min(w / size.X, h / size.Y);
        float pw = size.X * scale, ph = size.Y * scale;
        var at = new Rect2(x + (w - pw) / 2, y + (h - ph) / 2, pw, ph);
        c.Picture(texture, at.Position.X, at.Position.Y, pw, ph, modulate);
        return at;
    }

    /// <summary>The shade at the foot of a picture that keeps text readable.</summary>
    private void Shade(float from = 0.4f, float alpha = 0.75f) =>
        c.Vertical(new Color(0, 0, 0, 0), new Color(0, 0, 0, alpha), -1, 168 * from, W + 2, 168 * (1 - from) + 1);

    /// <summary>Art, or the tinted placeholder when it has not loaded.</summary>
    private void Backdrop(Texture2D? picture, float focusX = 0.5f, float focusY = 0.35f)
    {
        if (picture is not null)
            c.Cover(picture, -1, -1, W + 2, 170, focusX, focusY);
        else
            c.Diagonal(data.Tint.Lightened(0.2f), data.Tint.Darkened(0.35f));
    }

    private Texture2D? Wide_ => data.Art ?? data.Screenshot ?? data.Cover;

    private string Ago(DateTimeOffset? when)
    {
        if (when is not { } at)
            return "";
        var span = DateTimeOffset.Now - at;
        if (span.TotalMinutes < 2)
            return T("ahora mismo", "just now");
        if (span.TotalHours < 1)
            return T($"hace {(int)span.TotalMinutes} min", $"{(int)span.TotalMinutes} min ago");
        if (span.TotalDays < 1)
            return T($"hace {(int)span.TotalHours} h", $"{(int)span.TotalHours} h ago");
        if (span.TotalDays < 2)
            return T("ayer", "yesterday");
        return T($"hace {(int)span.TotalDays} días", $"{(int)span.TotalDays} days ago");
    }

    private static string Duration(TimeSpan? span)
    {
        if (span is not { } value)
            return "";
        return value.TotalHours >= 1 ? $"{(int)value.TotalHours} h {value.Minutes:00} min" : $"{Math.Max(1, value.Minutes)} min";
    }

    private static string Hours(TimeSpan span) => span.TotalHours >= 10 ? $"{(int)span.TotalHours} h" : $"{span.TotalHours:0.#} h";

    private string StatusName => data.Status switch
    {
        GameStatus.Playing => T("Jugando", "Playing"),
        GameStatus.Completed => T("Completado", "Completed"),
        GameStatus.Abandoned => T("Abandonado", "Dropped"),
        _ => T("Pendiente", "Pending")
    };

    private void Stars(float x, float y, float size, int? rating, Color on, Color off)
    {
        int value = Math.Clamp(rating ?? 0, 0, 5);
        for (int index = 0; index < 5; index++)
            Star(x + index * size * 1.15f + size / 2, y, size / 2, index < value ? on : off);
    }

    private void Star(float x, float y, float r, Color colour)
    {
        var flat = new float[20];
        for (int index = 0; index < 10; index++)
        {
            float angle = Mathf.DegToRad(index * 36 - 90);
            float radius = index % 2 == 0 ? r : r * 0.45f;
            flat[index * 2] = x + radius * Mathf.Cos(angle);
            flat[index * 2 + 1] = y + radius * Mathf.Sin(angle);
        }
        c.Poly(colour, flat);
    }

    /// <summary>Title or logo in a box at the bottom-left.</summary>
    private void TitleOrLogo(float x, float y, float w, float size, Color ink, float logoHeight)
    {
        if (data.Logo is not null)
        {
            var logo = data.Logo.GetSize();
            float scale = Mathf.Min(w / logo.X, logoHeight / logo.Y);
            c.Picture(data.Logo, x, y - logo.Y * scale, logo.X * scale, logo.Y * scale);
            return;
        }
        c.Text(Black, data.Title, x, y - size * 0.5f, size, ink, maxWidth: w);
    }

    /// <summary>Animated bars that tell the music is playing.</summary>
    private void Bars(float x, float y, float h, Color colour, int count = 4)
    {
        for (int index = 0; index < count; index++)
        {
            float level = reduceMotion ? 0.6f : 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(Motion * (3 + index * 1.3f) + index));
            c.Round(x + index * 5, y - h * level, 3, h * level, 1.5f, colour);
        }
    }

    private void Empty(string glyphText, string text)
    {
        c.Diagonal(data.Tint.Lightened(0.15f), data.Tint.Darkened(0.3f));
        c.Text(Black, glyphText, Wide ? 30 : 18, 46, 26, new Color(1, 1, 1, 0.9f));
        c.Text(Black, data.Empty.Length > 0 ? data.Empty : text, Wide ? 30 : 18, 130, 15, White, maxWidth: W - 36);
    }
}
