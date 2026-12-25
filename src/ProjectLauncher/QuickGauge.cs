using Godot;

/// <summary>
/// The small drawings of the quick settings of the menu (mockup A approved 2026-12-23): the volume slider, the four
/// quality bars, the numbered screens and the desktop with or without its taskbar. They show the state and take the
/// mouse; the controller works on the tile that holds them.
/// </summary>
public sealed partial class QuickGauge : Control
{
    public enum Form { Slider, Bars, Screens, Desktop }

    private float _value;
    private int _count = 1;
    private bool _dimmed;

    public Form Kind { get; init; }
    public Color Tint { get; init; }
    public Color Track { get; init; }
    public Color OnTint { get; init; } = Colors.White;
    public Color OnTrack { get; init; } = Colors.White;
    public Font? NumberFont { get; init; }
    public int Unit { get; init; } = 16;
    /// <summary>Thin lines and square corners, as the XMB draws.</summary>
    public bool Slim { get; init; }
    /// <summary>The level as ten rising bars, as the HOME menu of the Wii.</summary>
    public bool Steps { get; init; }
    public Color Knob { get; init; } = Colors.White;

    /// <summary>The slider was moved with the mouse: the new level, from 0 to 1.</summary>
    public event Action<float>? Dragged;
    /// <summary>One of the other drawings was clicked.</summary>
    public event Action? Clicked;

    /// <summary>The level (0 to 1), the bars lit, the index of the screen in use, or 1 when the taskbar shows.</summary>
    public float Value => _value;

    private float Px(float value) => value * Unit / 16f;

    public void Show(float value, int count = 1, bool dimmed = false)
    {
        (_value, _count, _dimmed) = (value, Math.Max(1, count), dimmed);
        CustomMinimumSize = Kind switch
        {
            Form.Slider => new Vector2(0, Px(28)),
            Form.Bars => new Vector2(Px(40), Px(26)),
            Form.Screens => new Vector2(_count * (ScreenWidth + Px(4)) - Px(4), Px(26)),
            _ => new Vector2(Px(38), Px(26))
        };
        QueueRedraw();
    }

    private float ScreenWidth => Math.Min(Px(30), Px(120) / _count - Px(4));

    public override void _GuiInput(InputEvent input)
    {
        if (Kind == Form.Slider)
        {
            if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
            {
                AcceptEvent();
                if (button.Pressed)
                    Drag(button.Position.X);
            }
            else if (input is InputEventMouseMotion motion && motion.ButtonMask.HasFlag(MouseButtonMask.Left))
            {
                AcceptEvent();
                Drag(motion.Position.X);
            }
        }
        else if (Clicked is not null && input is InputEventMouseButton { ButtonIndex: MouseButton.Left } click)
        {
            AcceptEvent();
            if (click.Pressed)
                Clicked();
        }
    }

    private void Drag(float x) => Dragged?.Invoke(Math.Clamp((x - Px(11)) / Math.Max(1, Size.X - Px(22)), 0, 1));

    private void Pill(Rect2 rect, float radius, Color fill, Color? border = null)
    {
        var box = new StyleBoxFlat { BgColor = fill, AntiAliasing = true };
        box.SetCornerRadiusAll(Slim && Kind != Form.Slider ? 1 : (int)MathF.Round(radius));
        if (border is { } edge)
        {
            box.BorderColor = edge;
            box.SetBorderWidthAll(Math.Max(2, (int)MathF.Round(Px(Slim ? 1.5f : Kind == Form.Slider ? 3 : 2))));
        }
        DrawStyleBox(box, rect);
    }

    public override void _Draw()
    {
        float middle = Size.Y / 2;
        switch (Kind)
        {
            case Form.Slider when Steps:
                float step = (Size.X - Px(22)) / 10;
                for (int index = 0; index < 10; index++)
                {
                    float height = Px(7) + (Size.Y - Px(9)) * index / 9;
                    Pill(new Rect2(Px(11) + index * step, Size.Y - Px(1) - height, step * 0.76f, height), Px(2), index < MathF.Round(_value * 10) ? _dimmed ? Tint.Lerp(Track, 0.6f) : Tint : Track);
                }
                break;
            case Form.Slider:
                float edge = Px(11), knob = Px(Slim ? 7 : 11), bar = Px(Slim ? 4 : 12), reach = edge + (Size.X - edge * 2) * _value;
                var tint = _dimmed ? Tint.Lerp(Track, 0.6f) : Tint;
                Pill(new Rect2(0, middle - bar / 2, Size.X, bar), bar / 2, Track);
                Pill(new Rect2(0, middle - bar / 2, reach, bar), bar / 2, tint);
                Pill(new Rect2(reach - knob, middle - knob, knob * 2, knob * 2), knob, Knob, tint);
                break;
            case Form.Bars:
                for (int index = 0; index < 4; index++)
                {
                    float height = Px(9 + index * 5);
                    Pill(new Rect2(index * Px(11), Size.Y - height, Px(Slim ? 5 : 7), height), Px(3), index < _value ? Tint : Track);
                }
                break;
            case Form.Screens:
                for (int index = 0; index < _count; index++)
                {
                    bool used = index == (int)_value;
                    var rect = new Rect2(index * (ScreenWidth + Px(4)), middle - Px(11), ScreenWidth, Px(22));
                    Pill(rect, Px(5), used ? Tint : Track);
                    if (NumberFont is null)
                        continue;
                    int size = (int)MathF.Round(Px(12));
                    float baseline = middle + (NumberFont.GetAscent(size) - NumberFont.GetDescent(size)) / 2;
                    DrawString(NumberFont, new Vector2(rect.Position.X, baseline), (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                        HorizontalAlignment.Center, rect.Size.X, size, used ? OnTint : OnTrack);
                }
                break;
            default:
                var screen = new Rect2(0, middle - Px(12), Px(38), Px(24));
                if (_value > 0)
                    Pill(new Rect2(screen.Position.X + Px(1), screen.End.Y - Px(8), screen.Size.X - Px(2), Px(7)), Px(3), Tint);
                Pill(screen, Px(5), Colors.Transparent, Tint);
                break;
        }
    }
}
