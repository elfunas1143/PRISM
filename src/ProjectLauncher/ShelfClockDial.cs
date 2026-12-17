using System.Globalization;
using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The face of a Shelf clock (instrucción del usuario, 2026-12-17): the Grid's own digital or analogue face, drawn into
/// the texture the clock's screen or dial shows in the room, so a clock looks the same in both interfaces.
/// </summary>
internal sealed partial class ShelfClockDial : Control
{
    private readonly GridClockFace? _digital;
    private readonly GridAnalogFace? _analog;
    private readonly GridClock? _settings;
    private readonly CultureInfo _culture;
    private readonly Font _font;
    private DateTime _time = DateTime.Now;

    public ShelfClockDial() : this(new ShelfClock(), CultureInfo.InvariantCulture, true, ThemeDB.FallbackFont)
    {
    }

    public ShelfClockDial(ShelfClock clock, CultureInfo culture, bool reduceMotion, Font font)
    {
        _culture = culture;
        _font = font;
        if (clock.IsAnalog)
            _analog = new GridAnalogFace(clock.Analog, culture, reduceMotion);
        else
        {
            _settings = clock.Face;
            _digital = new GridClockFace(_settings, culture, reduceMotion);
        }
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Whether the analogue face leaves its background to the case (glass and hologram styles).</summary>
    public bool Transparent => _analog?.Transparent == true;

    /// <summary>Advances the time; true when the face changed (the minute, a second shown, a card falling, a hand sweeping).</summary>
    public bool Tick()
    {
        _time = DateTime.Now;
        return _analog?.Tick() ?? _digital!.Tick();
    }

    public override void _Draw()
    {
        var area = new Rect2(Vector2.Zero, Size);
        if (_analog is not null)
        {
            _analog.Draw(this, area, _font);
            return;
        }
        if (_digital is { Default: false })
        {
            _digital.Draw(this, area, _font);
            return;
        }
        // The Grid's default face is a coloured tile with the time (and the date) in white.
        var colour = new Color(_settings!.DefaultColor);
        DrawRect(area, colour.Darkened(0.25f));
        DrawRect(new Rect2(area.Position, new Vector2(area.Size.X, area.Size.Y * 0.55f)), colour);
        string time = _settings.Use24Hour is null && !_settings.HasSeconds
            ? _time.ToString("t", _culture) : (_settings.Digits(_time, _culture) + " " + _settings.Period(_time, _culture)).TrimEnd();
        float side = Mathf.Min(area.Size.X, area.Size.Y);
        if (_settings.HideDefaultDate)
            GridClockFace.Text(this, _font, time, area.GetCenter(), area.Size.X * 0.86f, side * 0.42f, Colors.White);
        else
        {
            GridClockFace.Text(this, _font, _time.ToString("dddd d MMM", _culture), area.GetCenter() - new Vector2(0, side * 0.22f),
                area.Size.X * 0.86f, side * 0.15f, Colors.White);
            GridClockFace.Text(this, _font, time, area.GetCenter() + new Vector2(0, side * 0.1f), area.Size.X * 0.86f, side * 0.36f, Colors.White);
        }
    }
}
