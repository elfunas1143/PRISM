using System.Globalization;
using Godot;
using ProjectLauncher.Core;

/// <summary>Live state for one analog widget: when to redraw and how the tile around it behaves. The designs are in <see cref="GridAnalogDesigns"/>.</summary>
internal sealed class GridAnalogFace(GridAnalogClock options, CultureInfo culture, bool reduceMotion)
{
    /// <summary>What the program's Music is playing, for the Vinyl design; null when nothing is playing.</summary>
    internal static Func<(string Title, string Artist, float Progress)?>? NowPlaying;

    private DateTime _time = DateTime.Now;
    private long _frame;
    private readonly bool _animated = GridAnalogDesigns.Animated(options, reduceMotion);

    public bool Glass => options.Style == GridAnalogStyle.Glass;
    public bool Transparent => Glass || options.Style == GridAnalogStyle.Holographic;
    public bool CharacterArt => options.Style == GridAnalogStyle.Jewel && options.Themes.For(GridClockTheme.Jewel).SelectedDigital is 1 or 2 or >= 4;
    public float Blur => options.Choice("blur", 2, 3) * 0.85f;
    public float GlassAlpha => 1 - options.Choice("opacity", 3, 5) * 0.2f;
    public Color GlassColour => new(options.Colour("face", "d8edff"));

    public bool Tick()
    {
        var now = DateTime.Now;
        long elapsedSeconds = now.Ticks / TimeSpan.TicksPerSecond - _time.Ticks / TimeSpan.TicksPerSecond;
        _time = now;
        // Decorative movement is drawn at 30 Hz at most; the hands stay on wall time.
        long frame = now.Ticks / (TimeSpan.TicksPerSecond / 30);
        if (elapsedSeconds == 0 && (frame == _frame || !_animated))
            return false;
        _frame = frame;
        return true;
    }

    public void Draw(Control face, Rect2 area, Font font) =>
        new GridAnalogDesigns(options, culture, _time, reduceMotion).Draw(face, area);
}
