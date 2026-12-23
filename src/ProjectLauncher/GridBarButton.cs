using Godot;

/// <summary>
/// A button of the Grid's bars (canvas approved 2026-12-23): a drawn icon, a picture or words over its own shape, with
/// the launcher's glowing outline when selected. It draws itself, so its circle or capsule never stretches, and it can
/// show its name (A), rise with the name above it (B) or fill with its colour (D) while selected.
/// </summary>
public sealed partial class GridBarButton : Button
{
    private readonly HBoxContainer _content = new() { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
    private readonly List<(CanvasItem Item, float Alpha)> _inked = [];
    private Label? _name, _tip;

    public float Unit { get; init; } = 1;
    /// <summary>The height, and the width of a button that only holds an icon, in units.</summary>
    public float Extent { get; init; } = 52;
    public bool Wide { get; set; }
    public float Radius { get; init; } = 26;
    public float PadLeft { get; set; }
    public float PadRight { get; set; }
    public float Gap { get; init; } = 10;
    /// <summary>How far it rises while selected.</summary>
    public float Lift { get; init; }
    /// <summary>The room it opens at each side while selected, so the glow does not touch its neighbours.</summary>
    public float Room { get; init; }
    public Color Fill { get; set; } = Colors.Transparent;
    public Color Ink { get; set; } = Colors.White;
    public Color? SelectedFill { get; set; }
    public Color? SelectedInk { get; set; }
    /// <summary>The outline while selected: outside, inside and its glow. The music panel takes them from the theme.</summary>
    public Color RingOuter { get; init; } = GridPalette.Usual.Accent;
    public Color RingInner { get; init; } = Colors.White;
    public Color Halo { get; init; } = new(0.306f, 0.769f, 0.98f, 0.38f);

    public GridBarButton()
    {
        FocusMode = FocusModeEnum.All;
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
            AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        AddChild(_content);
    }

    public override void _Ready()
    {
        _content.AddThemeConstantOverride("separation", Px(Gap));
        _content.MinimumSizeChanged += Measure;
        Resized += Place;
        FocusEntered += Refresh;
        FocusExited += Refresh;
        MouseEntered += QueueRedraw;
        MouseExited += QueueRedraw;
        Refresh();
    }

    private int Px(float value) => (int)MathF.Round(value * Unit);

    /// <summary>Adds a piece to the button; an inked one follows the button's colour of ink.</summary>
    public T Put<T>(T item, bool inked = false, float alpha = 1) where T : Control
    {
        item.MouseFilter = MouseFilterEnum.Ignore;
        _content.AddChild(item);
        if (inked)
            Inked(item, alpha);
        return item;
    }

    public void Inked(CanvasItem item, float alpha = 1) => _inked.Add((item, alpha));

    /// <summary>The name appears beside the icon only while the button is selected.</summary>
    public void NameWhenSelected(Label label) => _name = Put(label, inked: true);

    /// <summary>The name appears in a small dark label above the button while it is selected.</summary>
    public void TipWhenSelected(Label label)
    {
        label.AddThemeColorOverride("font_color", Colors.White);
        label.AddThemeStyleboxOverride("normal", new StyleBoxFlat
        {
            BgColor = GridPalette.Usual.Ink, CornerRadiusTopLeft = Px(12), CornerRadiusTopRight = Px(12), CornerRadiusBottomLeft = Px(12), CornerRadiusBottomRight = Px(12),
            ContentMarginLeft = Px(16), ContentMarginRight = Px(16), ContentMarginTop = Px(7), ContentMarginBottom = Px(7)
        });
        label.MouseFilter = MouseFilterEnum.Ignore;
        label.ZIndex = 1;
        AddChild(label);
        _tip = label;
    }

    public void Clear()
    {
        _inked.Clear();
        _name = null;
        foreach (var child in _content.GetChildren())
        {
            _content.RemoveChild(child);
            child.QueueFree();
        }
    }

    public void Refresh()
    {
        bool on = HasFocus();
        var ink = on ? SelectedInk ?? Ink : Ink;
        foreach (var (item, alpha) in _inked)
            item.SelfModulate = new Color(ink, ink.A * alpha);
        if (_name is not null)
            _name.Visible = on;
        if (_tip is not null)
            _tip.Visible = on;
        Measure();
        Place();
        QueueRedraw();
    }

    private int Side => HasFocus() ? Px(Room) : 0;

    private bool Words => Wide || _name is { Visible: true };

    private void Measure()
    {
        float width = Words ? _content.GetCombinedMinimumSize().X + Px(PadLeft) + Px(PadRight) : Px(Extent);
        CustomMinimumSize = new Vector2(MathF.Ceiling(width) + Side * 2, Px(Extent));
    }

    private void Place()
    {
        float lift = HasFocus() ? Px(Lift) : 0, left = Words ? Px(PadLeft) : 0, right = Words ? Px(PadRight) : 0;
        _content.Position = new Vector2(left + Side, -lift);
        _content.Size = new Vector2(Size.X - left - right - Side * 2, Size.Y);
        if (_tip is { } tip)
        {
            tip.Size = tip.GetCombinedMinimumSize();
            tip.Position = new Vector2((Size.X - tip.Size.X) / 2, Size.Y - Px(84) - tip.Size.Y);
        }
    }

    public override void _Draw()
    {
        bool on = HasFocus();
        var area = new Rect2(Side, on ? -Px(Lift) : 0, Size.X - Side * 2, Size.Y);
        var fill = on ? SelectedFill ?? Fill : Fill;
        if (ButtonPressed || GetDrawMode() is DrawMode.Pressed or DrawMode.HoverPressed)
            fill = fill.A < 0.05f ? new Color(Ink, 0.2f) : fill.Darkened(0.14f);
        else if (IsHovered() && !on)
            fill = fill.A < 0.05f ? new Color(Ink, 0.1f) : fill.Lerp(new Color(Ink, fill.A), 0.08f);
        if (on)
        {
            var outer = Shape(Colors.Transparent, 7);
            outer.DrawCenter = false;
            outer.BorderColor = RingOuter;
            outer.SetBorderWidthAll(Math.Max(2, Px(4)));
            outer.ShadowColor = Halo;
            outer.ShadowSize = Px(14);
            DrawStyleBox(outer, area.Grow(Px(7)));
            var inner = Shape(Colors.Transparent, 3);
            inner.DrawCenter = false;
            inner.BorderColor = RingInner;
            inner.SetBorderWidthAll(Math.Max(2, Px(4)));
            DrawStyleBox(inner, area.Grow(Px(3)));
        }
        if (fill.A > 0)
            DrawStyleBox(Shape(fill, 0), area);
    }

    private StyleBoxFlat Shape(Color fill, float grow)
    {
        var box = new StyleBoxFlat { BgColor = fill, AntiAliasing = true, CornerDetail = 16 };
        box.SetCornerRadiusAll(Px(Radius + grow));
        if (Shadow && grow == 0)
        {
            box.ShadowColor = new Color(0.149f, 0.188f, 0.29f, 0.16f);
            box.ShadowSize = Px(6);
            box.ShadowOffset = new Vector2(0, Px(3));
        }
        return box;
    }

    /// <summary>A soft shadow under the button (the white round buttons of D).</summary>
    public bool Shadow { get; init; }
}

/// <summary>Three bars that move while the music plays and rest low when it is paused.</summary>
public sealed partial class GridEqualizer : Control
{
    private static readonly float[] Rest = [9, 18, 12];
    private double _time;

    public float Unit { get; init; } = 1;
    public Color Tint { get; init; } = Colors.White;
    public bool Playing { get; set; }
    public bool Still { get; init; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(18, 18) * Unit;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    public override void _Process(double delta)
    {
        if (!Playing || Still || !IsVisibleInTree())
            return;
        _time += delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var bar = new StyleBoxFlat { BgColor = Tint, AntiAliasing = true };
        bar.SetCornerRadiusAll((int)MathF.Max(1, 2 * Unit));
        for (int index = 0; index < 3; index++)
        {
            float height = !Playing ? 6 : Still ? Rest[index] : 11 + 7 * MathF.Sin((float)_time * (5 + index * 1.7f) + index * 2.1f);
            DrawStyleBox(bar, new Rect2(index * 7 * Unit, Size.Y - height * Unit, 4 * Unit, height * Unit));
        }
    }
}
