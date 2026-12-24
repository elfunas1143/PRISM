using Godot;

/// <summary>What a universal row shows after its text: nothing, a submenu arrow or the mark of the current choice.</summary>
public enum RowTrail { None, Submenu, Current }

/// <summary>
/// One option of the universal menus and windows (R2): an icon on the left, the name, an optional short description
/// below it, and a submenu arrow or a check on the right. It is a button, so the controller, the keyboard and the mouse
/// work as everywhere else; the selection highlight is drawn by <see cref="SelectionIndicator"/>.
/// </summary>
public sealed partial class UniversalRow : Button
{
    private readonly MarginContainer _margin = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly TextureRect _icon = new()
    {
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter
    };
    private readonly TextureRect _trail = new()
    {
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter
    };
    // One line each: a wrapping label reports no height until it has a width, and the rows of a list then collapse
    // on top of each other. The name keeps its whole width, so a row that is not stretched still shows it; only the
    // description gives way with an ellipsis.
    private readonly Label _title = new() { Name = "Title", MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly Label _description = new()
    {
        Name = "Description", MouseFilter = MouseFilterEnum.Ignore, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
        SizeFlagsHorizontal = SizeFlags.ExpandFill
    };
    // The current value of a setting (R12), right-aligned before the trail.
    private readonly Label _value = new() { Name = "Value", MouseFilter = MouseFilterEnum.Ignore, Visible = false, SizeFlagsVertical = SizeFlags.ShrinkCenter,
        HorizontalAlignment = HorizontalAlignment.Right };
    private string _iconName;
    private RowTrail _trailKind;

    public UniversalRow(string name, string icon, string title, string? description = null, RowTrail trail = RowTrail.None)
    {
        Name = name;
        _iconName = icon;
        _trailKind = trail;
        ThemeTypeVariation = "UniversalRow";
        Alignment = HorizontalAlignment.Left;
        ClipText = false;
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        var words = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        words.AddThemeConstantOverride("separation", 0);
        words.AddChild(_title);
        words.AddChild(_description);
        row.AddChild(_icon);
        row.AddChild(words);
        row.AddChild(_value);
        row.AddChild(_trail);
        _margin.AddChild(row);
        AddChild(_margin, false, InternalMode.Front);
        Title = title;
        Description = description;
        _margin.MinimumSizeChanged += FitContent;
    }

    /// <summary>The visible name of the option.</summary>
    public string Title
    {
        get => _title.Text;
        set
        {
            _title.Text = value;
            UpdateAccessibleName();
        }
    }

    public string? Description
    {
        get => _description.Visible ? _description.Text : null;
        set
        {
            _description.Text = value ?? "";
            _description.Visible = !string.IsNullOrWhiteSpace(value);
            UpdateAccessibleName();
        }
    }

    /// <summary>The current value of a setting, shown on the right (R12); null hides it.</summary>
    public string? Value
    {
        get => _value.Visible ? _value.Text : null;
        set
        {
            _value.Text = value ?? "";
            _value.Visible = !string.IsNullOrWhiteSpace(value);
            UpdateAccessibleName();
        }
    }

    public string IconName
    {
        get => _iconName;
        set
        {
            _iconName = value;
            RefreshLook();
        }
    }

    public RowTrail Trail
    {
        get => _trailKind;
        set
        {
            _trailKind = value;
            RefreshLook();
        }
    }

    /// <summary>A picture in place of the icon, in 16:9 (R11: a video's thumbnail); null shows the icon.</summary>
    public Texture2D? Picture
    {
        get => _picture;
        set
        {
            _picture = value;
            RefreshLook();
        }
    }
    private Texture2D? _picture;

    /// <summary>Destructive options (delete, remove) read in a warm red, so they are never mistaken for safe ones.</summary>
    public bool Destructive { get; set; }

    public override void _Ready()
    {
        _margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        RefreshLook();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationThemeChanged)
            RefreshLook();
    }

    /// <summary>
    /// A Button measures only its own text, and its engine code does not ask <c>_GetMinimumSize</c>; the row's content
    /// is a child, so its height is passed on as the custom minimum, or the rows of a list collapse into one line.
    /// </summary>
    /// <summary>Takes the height of its content now, without waiting for the next layout.</summary>
    public void FitNow() => FitContent();

    private void FitContent()
    {
        var needed = _margin.GetCombinedMinimumSize();
        if (!Mathf.IsEqualApprox(CustomMinimumSize.Y, needed.Y))
            CustomMinimumSize = new Vector2(CustomMinimumSize.X, needed.Y);
    }

    private void UpdateAccessibleName() =>
        AccessibilityName = string.Join(". ", new[] { _title.Text, _value.Visible ? _value.Text : "", _description.Visible ? _description.Text : "" }
            .Where(part => !string.IsNullOrWhiteSpace(part)));

    private void RefreshLook()
    {
        if (!IsInsideTree())
            return;
        int size = GetThemeFontSize("font_size", "UniversalRow");
        if (size <= 0)
            size = GetThemeDefaultFontSize();
        int pad = Math.Max(6, size / 2);
        foreach (string side in new[] { "left", "right" })
            _margin.AddThemeConstantOverride($"margin_{side}", pad + 4);
        foreach (string side in new[] { "top", "bottom" })
            _margin.AddThemeConstantOverride($"margin_{side}", pad);
        int iconSize = (int)Math.Round(size * 1.45);
        _icon.Texture = _picture ?? UniversalIcons.Get(_iconName, iconSize);
        _icon.CustomMinimumSize = _picture is null ? new Vector2(iconSize, iconSize) : new Vector2(iconSize * 3.2f, iconSize * 1.8f);
        int trailSize = (int)Math.Round(size * 1.1);
        _trail.Texture = _trailKind switch
        {
            RowTrail.Submenu => UniversalIcons.Get("chevron", trailSize),
            RowTrail.Current => UniversalIcons.Get("check", trailSize),
            _ => null
        };
        _trail.CustomMinimumSize = _trailKind == RowTrail.None ? Vector2.Zero : new Vector2(trailSize, trailSize);
        _trail.Visible = _trailKind != RowTrail.None;
        ((HBoxContainer)_margin.GetChild(0)).AddThemeConstantOverride("separation", pad + 6);
        var text = GetThemeColor("font_color", "UniversalRow");
        var dim = GetThemeColor("font_disabled_color", "UniversalRow");
        if (Destructive)
            text = new Color("#ff8a80");
        _title.AddThemeColorOverride("font_color", Disabled ? dim : text);
        _title.AddThemeFontSizeOverride("font_size", size);
        _description.AddThemeColorOverride("font_color", dim);
        _description.AddThemeFontSizeOverride("font_size", Math.Max(11, (int)Math.Round(size * 0.78)));
        _value.AddThemeColorOverride("font_color", Disabled ? dim : text.Lerp(dim, 0.35f));
        _value.AddThemeFontSizeOverride("font_size", Math.Max(11, (int)Math.Round(size * 0.9)));
        bool tinted = GetThemeConstant("tinted_icons", "UniversalRow") == 1;
        _icon.Modulate = Disabled ? new Color(1, 1, 1, 0.4f) : Destructive ? tinted ? GridKit.Danger : new Color("#ff8a80")
            : tinted && _picture is null ? GridKit.IconTint(_iconName) : Colors.White;
        if (tinted && Destructive)
            _title.AddThemeColorOverride("font_color", GridKit.Danger);
        // On a light menu (the Grid's) the arrows are dark.
        _trail.Modulate = tinted ? new Color(GridKit.InkSoft, 0.8f) : new Color(1, 1, 1, 0.7f);
        // The menu of the Shelf (2026-12-23): brass icons and arrows, and the names in its serif.
        if (HasThemeColor("icon_color", "UniversalRow"))
        {
            var metal = GetThemeColor("icon_color", "UniversalRow");
            if (_picture is null && !Disabled && !Destructive)
                _icon.Modulate = metal;
            _trail.Modulate = new Color(metal, 0.8f);
        }
        if (HasThemeFont("title_font", "UniversalRow"))
            _title.AddThemeFontOverride("font", GetThemeFont("title_font", "UniversalRow"));
        else
            _title.RemoveThemeFontOverride("font");
        FitContent();
    }

    /// <summary>Call after changing <see cref="BaseButton.Disabled"/> so the text dims.</summary>
    public void Refresh() => RefreshLook();
}
