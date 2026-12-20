using System.Globalization;
using Godot;
using ProjectLauncher.Core;

/// <summary>The live face shared by a placed clock and the widget editor.</summary>
internal sealed class GridClockFace(GridClock digital, CultureInfo culture, bool reduceMotion)
{
    private static SystemFont? _mono;
    internal static Font Monospace => _mono ??= new SystemFont { FontNames = ["Consolas", "Courier New"], FontWeight = 700 };
    private DateTime _time = DateTime.Now;
    private long _frame;

    public bool Default => digital.Style == GridClockStyle.Default;
    public bool HideDate => digital.HideDefaultDate;
    /// <summary>Designs with illustrations, which need smooth texture filtering.</summary>
    public bool CharacterArt => digital.Style == GridClockStyle.Jewel && digital.Themes.For(GridClockTheme.Jewel).SelectedDigital is 1 or 2 or >= 4;
    public string[] DefaultLines => HideDate ? [DisplayTime] : [_time.ToString("dddd d MMM", culture), DisplayTime];
    private string DisplayTime => digital.Use24Hour is null && !digital.HasSeconds
        ? _time.ToString("t", culture) : (digital.Digits(_time, culture) + " " + digital.Period(_time, culture)).TrimEnd();

    public bool Tick()
    {
        var now = DateTime.Now;
        long interval = GridClockDesigns.Interval(digital, reduceMotion);
        bool redraw = now.Ticks / interval != _time.Ticks / interval;
        if (redraw)
            _frame++;
        _time = now;
        return redraw;
    }

    public void Draw(Control face, Rect2 area, Font font) =>
        new GridClockDesigns(digital, culture, _time, reduceMotion, _frame).Draw(face, area);

    internal static void Text(Control face, Font font, string text, Vector2 center, float width, float height, Color ink)
    {
        if (text.Length == 0)
            return;
        int size = FitText(font, text, width, height, out float actual);
        float baseline = (font.GetAscent(size) - font.GetDescent(size)) / 2;
        face.DrawString(font, center + new Vector2(-actual / 2, baseline), text, HorizontalAlignment.Left, -1, size, ink);
    }

    internal static int FitText(Font font, string text, float width, float height, out float actual)
    {
        int size = Mathf.Max(1, (int)height);
        actual = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        if (actual > width)
        {
            size = Mathf.Max(1, (int)(size * width / actual));
            actual = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        }
        return size;
    }
}
