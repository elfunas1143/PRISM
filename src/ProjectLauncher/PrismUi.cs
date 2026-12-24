using Godot;

public enum PrismButton { Plain, Main, Ghost, Danger }

/// <summary>
/// The pieces of the violet screens of PRISM (canvas approved 2026-12-23): profiles, setup, settings, downloads, library,
/// videos, soundtracks and manual. The canvas is drawn on a board of 1680 × 1050; every measure here is given in the
/// units of that board and grows with the window, and the texts also with the text size of the profile. High contrast
/// replaces the violets with black, white and yellow.
/// </summary>
public sealed class PrismUi
{
    public const float BoardWidth = 1680, BoardHeight = 1050;

    /// <summary>Pixels per unit of the board.</summary>
    public float K { get; }
    /// <summary>The text size of the profile, 1 at 100 %.</summary>
    public float TextScale { get; }
    public bool Contrast { get; }
    public bool ReduceMotion { get; }

    public PrismUi(Vector2 viewport, int textPercent, bool contrast, bool reduceMotion)
    {
        K = ScaleFor(viewport);
        TextScale = textPercent / 100f;
        Contrast = contrast;
        ReduceMotion = reduceMotion;
    }

    public static float ScaleFor(Vector2 viewport) => Mathf.Clamp(Math.Min(viewport.X / BoardWidth, viewport.Y / BoardHeight), 0.45f, 4);

    public float Px(float value) => value * K;
    public int Pi(float value) => (int)Math.Round(value * K);
    public int Fs(float value) => Math.Max(8, (int)Math.Round(value * K * TextScale));
    /// <summary>The height of something that holds a line of text: it grows with larger text, less than the text itself.</summary>
    public float Ph(float value) => value * K * (1 + (TextScale - 1) * 0.6f);
    /// <summary>The width of the violet panel at the left, in units of the board: wider with larger text.</summary>
    public float SideWidth => 440 * (1 + (TextScale - 1) * 0.55f);
    public Vector2 V(float x, float y) => new(x * K, y * K);

    // ---- Colours ----
    private Color C(string violet, string contrast) => new(Contrast ? contrast : violet);
    public Color Back => C("#13111E", "#000000");
    public Color Text => C("#F2EBFF", "#FFFFFF");
    /// <summary>Captions and headings of a group.</summary>
    public Color Soft => C("#D6C6FC", "#FFFFFF");
    /// <summary>Descriptions.</summary>
    public Color Dim => C("#C9BBEE", "#FFFFFF");
    /// <summary>Hints and secondary icons.</summary>
    public Color Faint => C("#BAA6ED", "#FFFFFF");
    public Color Fainter => C("#A99AD0", "#D8D8D8");
    /// <summary>The lavender of what is chosen, with <see cref="Ink"/> on it.</summary>
    public Color Main => C("#CDBBFA", "#FFFF00");
    public Color Ink => C("#13111E", "#000000");
    public Color Edge => C("#4A3D73", "#FFFFFF");
    public Color EdgeLow => C("#3B3060", "#BFBFBF");
    public Color EdgeStrong => C("#7C62C4", "#FFFFFF");
    public Color Stroke => C("#8E6BE6", "#FFFFFF");
    public Color Card => C("#1D1930", "#000000");
    public Color CardOn => C("#261E45", "#202020");
    public Color Window => C("#16132A", "#000000");
    public Color Badge => C("#4A3789", "#303030");
    public Color Muted => C("#332A52", "#303030");
    /// <summary>The chosen row of a list.</summary>
    public Color Picked => C("#332A57", "#303030");
    public Color PanelTop => C("#3A2C68", "#000000");
    public Color PanelLight => C("#33265C", "#000000");
    public Color PanelMid => C("#2B2150", "#000000");
    public Color PanelDark => C("#221A40", "#000000");
    public Color Error => C("#FFB3C1", "#FFFFFF");
    public Color ErrorEdge => C("#9C4A6A", "#FFFFFF");
    /// <summary>What removes or loses something: its edge, its ink and the hexagon of its warning.</summary>
    public Color Danger => C("#E58AA0", "#FFFFFF");
    public Color DangerInk => C("#FFC2CF", "#FFFFFF");
    public Color DangerFill => C("#5A2438", "#303030");
    public Color Amber => C("#5B3A1E", "#303030");
    public Color AmberInk => C("#FFD9A8", "#FFFFFF");
    /// <summary>A dark well inside a card or a window.</summary>
    public Color Well => C("#0E0B18", "#000000");
    public Color Bar => C("#AA8DF0", "#FFFF00");
    public Color FocusRing => C("#F2EBFF", "#FFFF00");

    // ---- Text ----
    private static readonly Dictionary<(int, int, int, int), FontVariation> Fonts = [];

    /// <summary>
    /// The letter of the canvas at a weight (400, 500 or 700) and a line height, so lines measure what they do there.
    /// The bold is the medium face emboldened, as in the name of the program.
    /// </summary>
    public static Font Face(int weight, int size = 0, int line = 0, int tracking = 0)
    {
        if (Fonts.TryGetValue((weight, size, line, tracking), out var cached))
            return cached;
        var file = weight < 500 ? XmbKit.Regular : XmbKit.Medium;
        var face = new FontVariation { BaseFont = file, VariationEmbolden = weight >= 700 ? 0.55f : 0 };
        if (tracking != 0)
            face.SetSpacing(TextServer.SpacingType.Glyph, tracking);
        if (size > 0 && line > 0)
        {
            int extra = line - (int)Math.Ceiling(file.GetHeight(size));
            int top = (int)Math.Floor(extra / 2f);
            face.SetSpacing(TextServer.SpacingType.Top, top);
            face.SetSpacing(TextServer.SpacingType.Bottom, extra - top);
        }
        return Fonts[(weight, size, line, tracking)] = face;
    }

    public void Style(Control control, float size, int weight = 400, float line = 0)
    {
        int pixels = Fs(size);
        control.AddThemeFontOverride("font", Face(weight, pixels, line > 0 ? (int)Math.Round(line * K * TextScale) : 0));
        control.AddThemeFontSizeOverride("font_size", pixels);
    }

    /// <summary>A line of text; one that may not fit ends in an ellipsis when <paramref name="cut"/>, or wraps.</summary>
    public Label Label(string text, float size, int weight = 400, Color? color = null, float line = 0, bool cut = false, bool wrap = false,
        HorizontalAlignment align = HorizontalAlignment.Left, string? name = null)
    {
        var label = new Label { Text = text, HorizontalAlignment = align, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        if (name is not null)
            label.Name = name;
        Style(label, size, weight, line);
        label.AddThemeConstantOverride("line_spacing", 0);
        label.AddThemeColorOverride("font_color", color ?? Text);
        if (cut)
        {
            label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            label.ClipText = true;
            label.CustomMinimumSize = new Vector2(0, line > 0 ? line * K * TextScale : Fs(size) * 1.45f);
        }
        if (cut || wrap)
            label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        if (wrap)
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    // ---- Boxes ----
    public StyleBoxFlat Box(Color fill, float radius = 0, float border = 0, Color? edge = null, float padX = 0, float padY = 0, float? padLeft = null)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = edge ?? Colors.Transparent, AntiAliasing = true, CornerDetail = 10 };
        box.SetCornerRadiusAll(Pi(radius));
        box.SetBorderWidthAll(border > 0 ? Math.Max(1, Pi(border)) : 0);
        box.ContentMarginLeft = Px((padLeft ?? padX) + border);
        box.ContentMarginRight = Px(padX + border);
        box.ContentMarginTop = box.ContentMarginBottom = Px(padY + border);
        return box;
    }

    /// <summary>The selection of the controller and the keyboard: a light ring just outside the control.</summary>
    public StyleBoxFlat Ring(float radius)
    {
        var ring = Box(Colors.Transparent, radius + 4, 3, FocusRing);
        ring.DrawCenter = false;
        ring.SetExpandMarginAll(Px(4));
        return ring;
    }

    public PanelContainer Panel(Color fill, float radius = 0, float border = 0, Color? edge = null, float padX = 0, float padY = 0)
    {
        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", Box(fill, radius, border, edge, padX, padY));
        return panel;
    }

    public HBoxContainer Row(float gap = 0, string? name = null)
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        if (name is not null)
            row.Name = name;
        row.AddThemeConstantOverride("separation", Pi(gap));
        return row;
    }

    public VBoxContainer Column(float gap = 0, string? name = null)
    {
        var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        if (name is not null)
            column.Name = name;
        column.AddThemeConstantOverride("separation", Pi(gap));
        return column;
    }

    public MarginContainer Inset(Control child, float left, float top, float right, float bottom)
    {
        var inset = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        inset.AddThemeConstantOverride("margin_left", Pi(left));
        inset.AddThemeConstantOverride("margin_top", Pi(top));
        inset.AddThemeConstantOverride("margin_right", Pi(right));
        inset.AddThemeConstantOverride("margin_bottom", Pi(bottom));
        inset.AddChild(child);
        return inset;
    }

    public Control Gap(float height, float width = 0) => new() { CustomMinimumSize = V(width, height), MouseFilter = Control.MouseFilterEnum.Ignore };
    public static Control Spring(bool vertical = false) => new()
    {
        MouseFilter = Control.MouseFilterEnum.Ignore,
        SizeFlagsHorizontal = vertical ? Control.SizeFlags.Fill : Control.SizeFlags.ExpandFill, SizeFlagsVertical = vertical ? Control.SizeFlags.ExpandFill : Control.SizeFlags.Fill
    };

    /// <summary>An icon of the launcher in the colour given, centred.</summary>
    public TextureRect Icon(string icon, float size, Color? color = null) => new()
    {
        Texture = UniversalIcons.Get(icon, Pi(size)), Modulate = color ?? Text, StretchMode = TextureRect.StretchModeEnum.KeepCentered,
        CustomMinimumSize = V(size, size), MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
    };

    /// <summary>A scroll area with the slim violet bar; it follows the selection.</summary>
    public ScrollContainer Scroll(string name, bool horizontal = false, bool bar = true)
    {
        var scroll = new ScrollContainer
        {
            Name = name, FollowFocus = true, FocusMode = Control.FocusModeEnum.None,
            HorizontalScrollMode = !horizontal ? ScrollContainer.ScrollMode.Disabled : bar ? ScrollContainer.ScrollMode.Auto : ScrollContainer.ScrollMode.ShowNever,
            VerticalScrollMode = horizontal ? ScrollContainer.ScrollMode.Disabled : bar ? ScrollContainer.ScrollMode.Auto : ScrollContainer.ScrollMode.ShowNever,
            SizeFlagsVertical = horizontal ? Control.SizeFlags.Fill : Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        scroll.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        foreach (var each in new ScrollBar[] { scroll.GetVScrollBar(), scroll.GetHScrollBar() })
            StyleBar(each);
        return scroll;
    }

    public void StyleBar(ScrollBar bar)
    {
        StyleBoxFlat Thumb(Color color)
        {
            var box = Box(color, 4);
            box.ContentMarginLeft = box.ContentMarginRight = box.ContentMarginTop = box.ContentMarginBottom = Px(4);
            return box;
        }
        bar.AddThemeStyleboxOverride("scroll", Thumb(Colors.Transparent));
        bar.AddThemeStyleboxOverride("grabber", Thumb(EdgeStrong));
        bar.AddThemeStyleboxOverride("grabber_highlight", Thumb(Main));
        bar.AddThemeStyleboxOverride("grabber_pressed", Thumb(Main));
    }

    // ---- Buttons ----
    private static readonly string[] States = ["normal", "hover", "pressed", "hover_pressed", "disabled"];

    private static void Inks(Button button, Color ink, Color disabled)
    {
        foreach (string state in new[] { "", "_hover", "_pressed", "_focus", "_hover_pressed" })
        {
            button.AddThemeColorOverride($"font{state}_color", ink);
            button.AddThemeColorOverride(state.Length == 0 ? "icon_normal_color" : $"icon{state}_color", ink);
        }
        button.AddThemeColorOverride("font_disabled_color", disabled);
        button.AddThemeColorOverride("icon_disabled_color", disabled);
    }

    /// <summary>Paints a button: its fill, its edge and the colour of its text and icon.</summary>
    public void Paint(Button button, Color fill, Color? edge, Color ink, float radius = 14, float border = 2, float padLeft = 24, float padRight = 24)
    {
        foreach (string state in States)
        {
            var color = state is "hover" or "hover_pressed" && !button.Disabled ? fill.A > 0 ? fill.Lightened(0.08f) : new Color(1, 1, 1, 0.07f) : fill;
            var box = Box(color, radius, edge is null ? 0 : border, edge, padRight, 0, padLeft);
            if (state == "disabled")
            {
                box.BgColor = fill with { A = fill.A * 0.4f };
                box.BorderColor = box.BorderColor with { A = 0.5f };
            }
            button.AddThemeStyleboxOverride(state, box);
        }
        button.AddThemeStyleboxOverride("focus", Ring(radius));
        Inks(button, ink, ink with { A = 0.45f });
    }

    public Button Button(string name, string text, string? icon = null, PrismButton kind = PrismButton.Plain, float height = 60, float size = 20, float iconSize = 24,
        bool iconRight = false, float padLeft = 24, float padRight = 24, float radius = 14)
    {
        var button = new Button
        {
            Name = name, Text = text, CustomMinimumSize = new Vector2(text.Length == 0 ? Px(height) : 0, Ph(height)), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand, IconAlignment = text.Length == 0 ? HorizontalAlignment.Center : iconRight ? HorizontalAlignment.Right : HorizontalAlignment.Left
        };
        if (icon is not null)
            button.Icon = UniversalIcons.Get(icon, Pi(iconSize));
        button.AddThemeConstantOverride("h_separation", Pi(12));
        if (text.Length == 0)
            (padLeft, padRight) = (0, 0);
        Dress(button, kind, size, radius, padLeft, padRight);
        return button;
    }

    public void Dress(Button button, PrismButton kind, float size = 20, float radius = 14, float padLeft = 24, float padRight = 24)
    {
        Style(button, size, kind == PrismButton.Main ? 700 : 500);
        switch (kind)
        {
            case PrismButton.Main: Paint(button, Main, null, Ink, radius, 0, padLeft, padRight); break;
            case PrismButton.Ghost: Paint(button, Colors.Transparent, null, Text, radius, 0, padLeft, padRight); break;
            case PrismButton.Danger: Paint(button, Colors.Transparent, Danger, DangerInk, radius, 2, padLeft, padRight); break;
            default: Paint(button, Card, Edge, Text, radius, 2, padLeft, padRight); break;
        }
    }

    /// <summary>A button whose icon stands next to its text, both centred, however wide it is.</summary>
    public PrismCard Centered(string name, string text, string icon, float height, float size, float iconSize, float gap = 12)
    {
        var card = new PrismCard(name, Ph(height)) { AccessibilityName = text };
        Paint(card, Card, Edge, Text);
        var row = Row(gap);
        row.Alignment = BoxContainer.AlignmentMode.Center;
        card.Content.AddChild(row);
        row.AddChild(Icon(icon, iconSize));
        row.AddChild(Label(text, size, 500));
        return card;
    }

    /// <summary>«Volver» and «Atrás»: the plain button at the foot of the screens.</summary>
    public Button Back_(string name, string text) => Button(name, text, "prism-back", PrismButton.Plain, 60, 22, 22, padLeft: 20, padRight: 28);

    /// <summary>A small choice that fills with lavender when it is the one chosen.</summary>
    public Button Chip(string name, string text, bool on, float height = 46, float size = 17, float pad = 16)
    {
        var chip = new Button { Name = name, Text = text, CustomMinimumSize = new Vector2(0, Ph(height)), MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        chip.SetMeta("prism_size", size);
        chip.SetMeta("prism_pad", pad);
        MarkChip(chip, on);
        return chip;
    }

    public void MarkChip(Button chip, bool on)
    {
        float size = chip.HasMeta("prism_size") ? chip.GetMeta("prism_size").AsSingle() : 17, pad = chip.HasMeta("prism_pad") ? chip.GetMeta("prism_pad").AsSingle() : 16;
        Style(chip, size, on ? 700 : 500);
        Paint(chip, on ? Main : Card, on ? Main : Edge, on ? Ink : Text, 12, 2, pad, pad);
        chip.SetMeta("prism_on", on);
    }

    /// <summary>A category of a side panel.</summary>
    public Button SideTab(string name, string text, string? icon, bool on, float height = 58, float size = 20, float padLeft = 20, float padRight = 20, float radius = 14)
    {
        var tab = new Button { Name = name, Text = text, Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(0, Ph(height)),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true };
        if (icon is not null)
            tab.Icon = UniversalIcons.Get(icon, Pi(26));
        tab.AddThemeConstantOverride("h_separation", Pi(16));
        tab.SetMeta("prism_tab", new Vector4(size, padLeft, padRight, radius));
        MarkTab(tab, on);
        return tab;
    }

    public void MarkTab(Button tab, bool on)
    {
        var look = tab.GetMeta("prism_tab").AsVector4();
        Style(tab, look.X, on ? 700 : 500);
        Paint(tab, on ? Main : Colors.Transparent, null, on ? Ink : Text, look.W, 0, look.Y, look.Z);
        tab.SetMeta("prism_on", on);
        // The count at the end of the tab, when it has one.
        foreach (var count in tab.GetChildren().OfType<Label>())
            count.AddThemeColorOverride("font_color", on ? Ink : Text);
    }

    /// <summary>Puts a number at the right end of a side tab.</summary>
    public Label TabCount(Button tab, string text, float size = 18)
    {
        var look = tab.GetMeta("prism_tab").AsVector4();
        var count = Label(text, size, 500, tab.GetMeta("prism_on").AsBool() ? Ink : Text, align: HorizontalAlignment.Right, name: "Count");
        tab.AddChild(count);
        count.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        count.OffsetRight = -Px(look.Z);
        // The name ends before the number.
        foreach (string state in States)
            if (tab.GetThemeStylebox(state) is StyleBoxFlat box)
                box.ContentMarginRight = Px(look.Z + 46);
        return count;
    }

    /// <summary>Marks a card as the one chosen (lavender) or not, with every text and icon inside it.</summary>
    public void MarkCard(PrismCard card, bool on, Color? idle = null, Color? edge = null, float radius = 16, bool border = true)
    {
        Paint(card, on ? Main : idle ?? Card, border ? on ? Main : edge ?? Edge : null, on ? Ink : Text, radius);
        card.SetMeta("prism_on", on);
        foreach (var label in card.FindChildren("*", "Label", owned: false).OfType<Label>())
        {
            if (!label.HasMeta("prism_idle"))
                label.SetMeta("prism_idle", label.GetThemeColor("font_color"));
            label.AddThemeColorOverride("font_color", on ? Ink : label.GetMeta("prism_idle").AsColor());
        }
        foreach (var icon in card.FindChildren("*", "TextureRect", owned: false).OfType<TextureRect>().Where(each => each is not PrismPicture))
            icon.Modulate = on ? Ink : Text;
    }

    /// <summary>A card with a title and one or more lines under it, for a choice explained in a sentence.</summary>
    public PrismCard Choice(string name, string title, string about, bool on, string? icon = null, bool tab = false)
    {
        var card = new PrismCard(name) { AccessibilityName = title, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var texts = Column(4);
        texts.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        if (icon is null)
            card.Content.AddChild(texts);
        else
        {
            var row = Row(16);
            card.Content.AddChild(row);
            var glyph = Icon(icon, 30);
            glyph.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
            row.AddChild(glyph);
            row.AddChild(texts);
        }
        card.Pad(this, 22, tab ? 18 : 16, 22, tab ? 18 : 16);
        texts.AddChild(Label(title, 23, 700, line: tab ? 32 : 30, wrap: tab, cut: !tab));
        texts.AddChild(Label(about, 17, 400, line: tab ? 25 : 24, wrap: true, name: "About"));
        MarkCard(card, on, tab ? Colors.Transparent : null, border: !tab);
        return card;
    }

    /// <summary>An icon in a whole hexagon: the mark of the rows and the cards.</summary>
    public PrismHex Badged(string icon, float width = 46, Color? fill = null, Color? ink = null) => new(this, width, MathF.Round(width * 1.13f))
    {
        Whole = true, Fill = fill ?? Badge, Icon = icon, IconSize = MathF.Round(width * 0.52f), IconColor = ink ?? Text, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
    };

    /// <summary>A name with a line under it.</summary>
    public VBoxContainer Two(string title, string about, float size = 20, string? titleName = null, string? aboutName = null)
    {
        var texts = Column();
        texts.Alignment = BoxContainer.AlignmentMode.Center;
        texts.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        texts.AddChild(Label(title, size, 700, line: MathF.Round(size * 1.36f), cut: true, name: titleName));
        var under = Label(about, 16, 400, Dim, 22, cut: true, name: aboutName);
        under.Visible = about.Length > 0;
        texts.AddChild(under);
        return texts;
    }

    /// <summary>The caption over a group of a page.</summary>
    public Label Caption(string text, string? name = null) => Label(text, 20, 700, Soft, 28, name: name);

    /// <summary>The heading of a section of a page and, beside it, what it is for.</summary>
    public HBoxContainer Heading(string title, string about = "")
    {
        var row = Row(16);
        row.AddChild(Label(title, 26, 700, line: 36));
        row.AddChild(Label(about, 17, 400, Dim, cut: true));
        return row;
    }

    // ---- Groups ----

    /// <summary>A caption over a control.</summary>
    public VBoxContainer Field(string caption, Control content, float gap = 8, string? name = null)
    {
        var field = Column(gap);
        field.AddChild(Label(caption, 20, 700, Soft, 28, name: name));
        field.AddChild(content);
        return field;
    }

    public LineEdit Input(string name, string text = "", string placeholder = "", float height = 56, float size = 20, bool strong = true, float padLeft = 20)
    {
        var field = new LineEdit { Name = name, Text = text, PlaceholderText = placeholder, CustomMinimumSize = new Vector2(0, Ph(height)), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CaretBlink = true };
        Style(field, size, 500);
        field.AddThemeStyleboxOverride("normal", Box(Card, 14, 2, strong ? EdgeStrong : Edge, 20, 0, padLeft));
        field.AddThemeStyleboxOverride("read_only", Box(Card with { A = 0.6f }, 14, 2, EdgeLow, 20, 0, padLeft));
        field.AddThemeStyleboxOverride("focus", Ring(14));
        field.AddThemeColorOverride("font_color", Text);
        field.AddThemeColorOverride("font_uneditable_color", Dim);
        field.AddThemeColorOverride("font_placeholder_color", Fainter);
        field.AddThemeColorOverride("caret_color", Main);
        field.AddThemeColorOverride("selection_color", Badge);
        return field;
    }

    /// <summary>A note with its icon on a soft violet.</summary>
    public PanelContainer Note(string icon, string text, string? name = null)
    {
        var note = Panel(CardOn, 14, padX: 20, padY: 14);
        var row = Row(14);
        note.AddChild(row);
        row.AddChild(Icon(icon, 26, Soft));
        row.AddChild(Label(text, 18, 400, Soft, 26, wrap: true, name: name));
        return note;
    }

    /// <summary>The four steps of the setup: the ones done with a tick, the current one lit.</summary>
    public HBoxContainer Steps(string name, string[] steps, int current)
    {
        var row = Row(14, name);
        Steps(row, steps, current);
        return row;
    }

    public void Steps(HBoxContainer row, string[] steps, int current)
    {
        foreach (var child in row.GetChildren())
        {
            row.RemoveChild(child);
            child.QueueFree();
        }
        for (int index = 0; index < steps.Length; index++)
        {
            if (index > 0)
                row.AddChild(new ColorRect { Color = Edge, CustomMinimumSize = V(16, 2), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore });
            bool done = index < current, now = index == current;
            var step = Row(10);
            row.AddChild(step);
            var hex = new PrismHex(this, 34, 39) { Whole = true, Fill = done || now ? Main : Muted };
            if (done)
                (hex.Icon, hex.IconSize, hex.IconColor) = ("prism-tick", 18, Ink);
            else
                (hex.Letter, hex.LetterSize, hex.IconColor) = ((index + 1).ToString(), 17, now ? Ink : Soft);
            hex.LetterWeight = 700;
            step.AddChild(hex);
            // With large texts only the step in view is named, so the row keeps its width.
            if (now || TextScale <= 1.2f)
                step.AddChild(Label(steps[index], 18, now ? 700 : 500, now ? Text : done ? Soft : Fainter));
        }
    }

    /// <summary>The emblem and the name of the program.</summary>
    public HBoxContainer Brand()
    {
        var brand = Row(14, "PrismBrandRow");
        brand.AddChild(new TextureRect { Texture = PrismBrand.Emblem, CustomMinimumSize = V(52, 52), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore });
        var word = Label("PRISM", 26, 700);
        word.AddThemeFontOverride("font", Face(700, 0, 0, Pi(26 * 0.3f)));
        word.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        brand.AddChild(word);
        return brand;
    }

    /// <summary>Places a control on the board by its corner; a size of zero is its own.</summary>
    public T At<T>(Control parent, T child, float left, float top, float width = 0, float height = 0) where T : Control
    {
        parent.AddChild(child);
        child.Position = V(left, top);
        if (width > 0 || height > 0)
        {
            child.CustomMinimumSize = new Vector2(Math.Max(child.CustomMinimumSize.X, Px(width)), Math.Max(child.CustomMinimumSize.Y, Px(height)));
            child.Size = V(width, height);
        }
        return child;
    }

    /// <summary>Moves a control already on the board.</summary>
    public void Place(Control child, float left, float top) => child.Position = V(left, top);

    /// <summary>Pins a control to the edges of its parent by their distances in the board; null leaves that edge free.</summary>
    public T Pin<T>(Control parent, T child, float? left, float? top, float? right, float? bottom) where T : Control
    {
        parent.AddChild(child);
        (child.AnchorLeft, child.AnchorRight) = (left is null ? 1 : 0, right is null ? 0 : 1);
        (child.AnchorTop, child.AnchorBottom) = (top is null ? 1 : 0, bottom is null ? 0 : 1);
        child.OffsetLeft = left is { } l ? Px(l) : -Px(right ?? 0);
        child.OffsetRight = right is { } r ? -Px(r) : Px(left ?? 0);
        child.OffsetTop = top is { } t ? Px(t) : -Px(bottom ?? 0);
        child.OffsetBottom = bottom is { } b ? -Px(b) : Px(top ?? 0);
        child.GrowHorizontal = left is null ? Control.GrowDirection.Begin : Control.GrowDirection.End;
        child.GrowVertical = top is null ? Control.GrowDirection.Begin : Control.GrowDirection.End;
        return child;
    }

    /// <summary>The look of the windows and lists that open over these screens: the common one with the violets.</summary>
    public Theme Theme(Theme baseTheme)
    {
        var theme = LauncherStyles.UniversalTheme(baseTheme, Contrast);
        if (Contrast)
            return theme;
        theme.SetStylebox("panel", "UniversalPanel", Box(Window, 26, 2, Stroke));
        foreach (string type in new[] { "Button", "OptionButton", "MenuButton" })
        {
            theme.SetStylebox("normal", type, Box(Card, 14, 2, Edge, 18, 8));
            theme.SetStylebox("hover", type, Box(Card.Lightened(0.08f), 14, 2, EdgeStrong, 18, 8));
            theme.SetStylebox("pressed", type, Box(Main, 14, 2, Main, 18, 8));
            theme.SetStylebox("hover_pressed", type, Box(Main.Lightened(0.1f), 14, 2, Main, 18, 8));
            theme.SetStylebox("disabled", type, Box(Card with { A = 0.4f }, 14, 2, EdgeLow with { A = 0.6f }, 18, 8));
            theme.SetStylebox("focus", type, Ring(14));
            foreach (string state in new[] { "font_color", "font_focus_color", "font_hover_color" })
                theme.SetColor(state, type, Text);
            theme.SetColor("font_pressed_color", type, Ink);
            theme.SetColor("font_hover_pressed_color", type, Ink);
            theme.SetColor("font_disabled_color", type, Fainter with { A = 0.6f });
        }
        foreach (string type in new[] { "CheckBox", "CheckButton" })
        {
            foreach (string state in States)
                theme.SetStylebox(state, type, Box(state is "hover" or "hover_pressed" ? new Color(1, 1, 1, 0.05f) : Colors.Transparent, 12, 0, null, 8, 6));
            theme.SetStylebox("focus", type, Ring(10));
        }
        foreach (string type in new[] { "LineEdit", "TextEdit" })
        {
            theme.SetStylebox("normal", type, Box(Card, 14, 2, EdgeStrong, 16, 8));
            theme.SetStylebox("focus", type, Ring(14));
            theme.SetStylebox("read_only", type, Box(Card, 14, 2, EdgeLow, 16, 8));
        }
        theme.SetStylebox("panel", "ItemList", Box(Card, 14, 2, EdgeLow, 6, 6));
        theme.SetStylebox("focus", "ItemList", Ring(14));
        theme.SetStylebox("selected", "ItemList", Box(Badge, 10));
        theme.SetStylebox("selected_focus", "ItemList", Box(Badge, 10, 2, Main));
        theme.SetStylebox("cursor", "ItemList", Box(Colors.Transparent, 10, 2, Main));
        theme.SetStylebox("hovered", "ItemList", Box(new Color(1, 1, 1, 0.05f), 10));
        theme.SetStylebox("panel", "PopupMenu", Box(Window, 14, 2, EdgeStrong, 8, 8));
        theme.SetStylebox("hover", "PopupMenu", Box(Badge, 10));
        theme.SetStylebox("panel", "SelectionIndicator", Box(new Color(Main, 0.14f), 14, 2, Main));
        theme.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = EdgeLow, Thickness = 2 });
        foreach (string bar in new[] { "VScrollBar", "HScrollBar" })
        {
            foreach (string part in new[] { "grabber", "grabber_highlight", "grabber_pressed" })
            {
                var box = Box(part == "grabber" ? EdgeStrong : Main, 4);
                box.SetContentMarginAll(4);
                theme.SetStylebox(part, bar, box);
            }
        }
        foreach (string type in new[] { "Label", "UniversalHeader", "UniversalRow" })
            theme.SetColor("font_color", type, Text);
        theme.SetColor("font_color", "UniversalCaption", Dim);
        theme.SetColor("font_disabled_color", "UniversalRow", Dim);
        return theme;
    }
}

/// <summary>
/// The background and the size of a violet screen. What it holds is built for the window it opens in; when the window
/// changes size, it is scaled as a whole, so the composition never comes apart.
/// </summary>
public sealed partial class PrismStage : Control
{
    private readonly PrismUi _ui;
    public Control Board { get; } = new() { Name = "Board", MouseFilter = MouseFilterEnum.Pass };

    public PrismStage(PrismUi ui, Color? back = null)
    {
        _ui = ui;
        Name = "PrismStage";
        SizeFlagsVertical = SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Pass;
        ClipContents = true;
        AddChild(Board);
        Draw += () => DrawRect(new Rect2(Vector2.Zero, Size), back ?? _ui.Back);
        Resized += Fit;
    }

    public override void _Ready() => Fit();

    private void Fit()
    {
        float scale = PrismUi.ScaleFor(Size) / _ui.K;
        if (Math.Abs(scale - 1) < 0.004f || Size.X < 2)
            scale = 1;
        Board.Scale = new Vector2(scale, scale);
        Board.Size = Size / scale;
        QueueRedraw();
    }
}

/// <summary>Flat facets and edges of the prism behind a screen or a panel, drawn on a board stretched to its size.</summary>
public sealed partial class PrismFacets : Control
{
    private readonly PrismUi _ui;
    private readonly Vector2 _board;
    private readonly List<(Vector2[] Points, Color Color)> _faces = [];
    private readonly List<(Vector2[] Points, Color Color, float Width)> _edges = [];
    /// <summary>The corners of the whole are rounded this much, in units of the board of the screen.</summary>
    public float Radius { get; init; }

    public PrismFacets(PrismUi ui, float width, float height)
    {
        (_ui, _board) = (ui, new Vector2(width, height));
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public PrismFacets Face(Color color, params float[] points)
    {
        _faces.Add((Pairs(points), color));
        return this;
    }

    public PrismFacets Edge(Color color, float width, params float[] points)
    {
        _edges.Add((Pairs(points), color, width));
        return this;
    }

    private static Vector2[] Pairs(float[] points) => [.. Enumerable.Range(0, points.Length / 2).Select(index => new Vector2(points[index * 2], points[index * 2 + 1]))];

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            QueueRedraw();
    }

    public override void _Draw()
    {
        if (Size.X < 1 || Size.Y < 1)
            return;
        var stretch = Size / _board;
        foreach (var (points, color) in _faces)
        {
            Vector2[] placed = [.. points.Select(point => point * stretch)];
            // While the window finds its size a face can be too thin to be drawn.
            float area = 0;
            for (int index = 0; index < placed.Length; index++)
                area += placed[index].Cross(placed[(index + 1) % placed.Length]);
            if (Math.Abs(area) < 2)
                continue;
            DrawColoredPolygon(placed, color);
            // A hair of the same colour keeps the slanted sides smooth.
            for (int index = 0; index < placed.Length; index++)
            {
                var (from, to) = (placed[index], placed[(index + 1) % placed.Length]);
                if (!Mathf.IsEqualApprox(from.X, to.X) && !Mathf.IsEqualApprox(from.Y, to.Y))
                    DrawLine(from, to, color, 1.2f, true);
            }
        }
        foreach (var (points, color, width) in _edges)
            DrawPolyline([.. points.Select(point => point * stretch)], color, _ui.Px(width), true);
    }
}

/// <summary>
/// The hexagon of PRISM: a picture, an icon or a letter inside, with the frame of the emblem around it or without it.
/// Framed, its box is the 280 × 320 of the canvas with the hexagon 10 units inside; <see cref="Whole"/> fills the box.
/// </summary>
public sealed partial class PrismHex : Control
{
    private static readonly Color[] FrameStops = [new("#D6C6FC"), new("#AA8DF0"), new("#8860E2")];
    private readonly PrismUi _ui;

    public bool Whole { get; init; }
    public Color Fill { get; set; }
    /// <summary>The colour at the bottom, for a vertical gradient.</summary>
    public Color? FillEnd { get; set; }
    /// <summary>The fill goes through the three violets of the emblem.</summary>
    public bool FillEmblem { get; set; }
    public Texture2D? Picture { get; set; }
    /// <summary>The side of the square picture over the height of the hexagon.</summary>
    public float PictureScale { get; set; } = 1.08f;
    public string? Icon { get; set; }
    /// <summary>In units of the board; zero takes 46 % of the width.</summary>
    public float IconSize { get; set; }
    /// <summary>The icon over the width of the hexagon, when it has no size of its own.</summary>
    public float IconShare { get; set; } = 0.46f;
    public Color IconColor { get; set; } = Colors.White;
    public string? Letter { get; set; }
    public float LetterSize { get; set; } = 40;
    public int LetterWeight { get; set; } = 500;
    /// <summary>The width of the frame in units of the 280 box; zero has none.</summary>
    public float Frame { get; set; }
    /// <summary>Null draws the gradient of the emblem.</summary>
    public Color? FrameColor { get; set; }
    /// <summary>The three faces of the prism inside, as in the empty downloads.</summary>
    public bool Faceted { get; set; }

    public PrismHex(PrismUi ui, float width, float height)
    {
        _ui = ui;
        CustomMinimumSize = ui.V(width, height);
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsVertical = SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            QueueRedraw();
    }

    private Vector2[] Corners(float grow = 0)
    {
        var box = Whole ? new Rect2(Vector2.Zero, Size) : new Rect2(Size.X * 10 / 280, Size.Y * 10 / 320, Size.X * 260 / 280, Size.Y * 300 / 320);
        box = box.Grow(grow);
        var (x, y, w, h) = (box.Position.X, box.Position.Y, box.Size.X, box.Size.Y);
        return [new(x + w / 2, y), new(x + w, y + h / 4), new(x + w, y + h * 3 / 4), new(x + w / 2, y + h), new(x, y + h * 3 / 4), new(x, y + h / 4)];
    }

    private static Color Stop(float at) => at < 0.5f ? FrameStops[0].Lerp(FrameStops[1], at * 2) : FrameStops[1].Lerp(FrameStops[2], at * 2 - 1);

    public override void _Draw()
    {
        if (Size.X < 2 || Size.Y < 2)
            return;
        var corners = Corners();
        var (top, size) = (new Vector2(corners[5].X, corners[0].Y), new Vector2(corners[1].X - corners[5].X, corners[3].Y - corners[0].Y));
        Vector2[] loop = [.. corners, corners[0]];
        if (FillEmblem)
        {
            // A strip across the diagonal, so the middle violet of the emblem is kept.
            var centre = top + size / 2;
            for (int index = 0; index < 6; index++)
            {
                var (from, to) = (loop[index], loop[index + 1]);
                Color At(Vector2 point) => Stop(Mathf.Clamp(((point - top) / size).Dot(Vector2.One) / 2, 0, 1));
                DrawPolygon(new[] { centre, from, to }, new[] { At(centre), At(from), At(to) });
            }
            Color[] rim = [.. loop.Select(point => Stop(((point - top) / size).Dot(Vector2.One) / 2))];
            DrawPolylineColors(loop, rim, 1.2f, true);
        }
        else if (Fill.A > 0)
        {
            if (FillEnd is { } end)
            {
                Color[] colors = [.. corners.Select(point => Fill.Lerp(end, (point.Y - top.Y) / size.Y))];
                DrawPolygon(corners, colors);
                Color[] rim = [.. colors, colors[0]];
                DrawPolylineColors(loop, rim, 1.2f, true);
            }
            else
            {
                DrawColoredPolygon(corners, Fill);
                DrawPolyline(loop, Fill, 1.2f, true);
            }
        }
        if (Faceted)
        {
            var centre = top + size / 2;
            DrawColoredPolygon([centre, corners[5], corners[0], corners[1]], _ui.PanelTop);
            DrawColoredPolygon([centre, corners[5], corners[4], corners[3]], _ui.PanelMid);
            DrawColoredPolygon([centre, corners[1], corners[2], corners[3]], _ui.PanelDark);
        }
        if (Picture is { } picture && IsInstanceValid(picture))
        {
            float side = size.Y * PictureScale;
            var natural = picture.GetSize();
            // A picture that is not square covers the hexagon all the same.
            var cover = natural.X <= 0 ? new Vector2(side, side) : natural.X >= natural.Y ? new Vector2(side * natural.X / natural.Y, side) : new Vector2(side, side * natural.Y / natural.X);
            var centre = top + size / 2;
            Vector2[] places = [.. corners.Select(point => (point - centre) / cover + new Vector2(0.5f, 0.5f))];
            DrawPolygon(corners, new[] { Colors.White }, places, picture);
        }
        if (Icon is { } icon)
        {
            int pixels = IconSize > 0 ? _ui.Pi(IconSize) : (int)Math.Round(size.X * IconShare);
            var glyph = UniversalIcons.Get(icon, pixels);
            DrawTexture(glyph, (top + size / 2 - glyph.GetSize() / 2).Round(), IconColor);
        }
        if (!string.IsNullOrEmpty(Letter))
        {
            var font = PrismUi.Face(LetterWeight);
            int pixels = Math.Max(8, _ui.Pi(LetterSize));
            float height = font.GetAscent(pixels) + font.GetDescent(pixels);
            float width = font.GetStringSize(Letter, fontSize: pixels).X;
            DrawString(font, top + new Vector2((size.X - width) / 2, (size.Y - height) / 2 + font.GetAscent(pixels)), Letter, fontSize: pixels, modulate: IconColor);
        }
        if (Frame <= 0)
            return;
        float wide = Frame * Size.X / 280;
        if (FrameColor is { } plain)
        {
            DrawPolyline(loop, plain, wide, true);
            return;
        }
        var points = new List<Vector2>();
        var shades = new List<Color>();
        for (int index = 0; index < 6; index++)
            for (int part = 0; part < 6; part++)
            {
                var point = loop[index].Lerp(loop[index + 1], part / 6f);
                points.Add(point);
                shades.Add(_ui.Contrast ? _ui.Main : Stop(((point - top) / size).Dot(Vector2.One) / 2));
            }
        points.Add(points[0]);
        shades.Add(shades[0]);
        DrawPolylineColors(points.ToArray(), shades.ToArray(), wide, true);
    }
}

/// <summary>A picture that covers its box, with rounded corners and an optional edge.</summary>
public sealed partial class PrismPicture : TextureRect
{
    private static Shader? _shader;
    private const string Code = """
        shader_type canvas_item;
        uniform vec2 box = vec2(100.0);
        uniform vec2 picture = vec2(100.0);
        uniform float radius = 0.0;
        uniform float border = 0.0;
        uniform vec4 edge : source_color = vec4(0.0);
        uniform vec4 empty : source_color = vec4(0.0);
        uniform float top = 0.5;
        uniform float fade = 1.0;
        uniform bool fit = false;
        uniform bool flat_foot = false;
        void fragment() {
            vec2 at = UV * box;
            float corner = flat_foot && at.y > box.y * 0.5 ? 0.0 : radius;
            vec2 q = abs(at - box * 0.5) - (box * 0.5 - vec2(corner));
            float away = length(max(q, vec2(0.0))) + min(max(q.x, q.y), 0.0) - corner;
            vec2 ratio = box / picture;
            float cover = fit ? min(ratio.x, ratio.y) : max(ratio.x, ratio.y);
            vec2 shown = picture * cover;
            vec2 uv = (at - (box - shown) * vec2(0.5, top)) / shown;
            vec4 color = texture(TEXTURE, uv);
            if (fit && (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0)) color.a = 0.0;
            color = vec4(mix(empty.rgb, color.rgb, color.a), max(color.a, empty.a));
            color.a *= fade;
            if (border > 0.0) color = mix(color, edge, smoothstep(-border - 0.5, -border + 0.5, away) * edge.a);
            color.a *= 1.0 - smoothstep(-0.5, 0.5, away);
            COLOR = color * vec4(vec3(1.0), 1.0) ;
        }
        """;
    private readonly PrismUi _ui;
    private readonly ShaderMaterial _look;
    private static ImageTexture? _blank;

    public PrismPicture(PrismUi ui, Texture2D? picture, float width, float height, float radius, Color? empty = null)
    {
        _ui = ui;
        _shader ??= new Shader { Code = Code };
        Material = _look = new ShaderMaterial { Shader = _shader };
        ExpandMode = ExpandModeEnum.IgnoreSize;
        StretchMode = StretchModeEnum.Scale;
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = ui.V(width, height);
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        _look.SetShaderParameter("radius", ui.Px(radius));
        _look.SetShaderParameter("empty", empty ?? ui.PanelMid);
        Show(picture);
    }

    /// <summary>Where the picture is cut when it is taller than its box: 0 keeps its top, 0.5 its centre.</summary>
    public float Top { set => _look.SetShaderParameter("top", value); }
    /// <summary>Shows the whole picture instead of covering the box.</summary>
    public bool Fit { set => _look.SetShaderParameter("fit", value); }
    /// <summary>Only the corners at the top are rounded.</summary>
    public bool FlatFoot { set => _look.SetShaderParameter("flat_foot", value); }
    public float Fade { set => _look.SetShaderParameter("fade", value); }

    public void Show(Texture2D? picture)
    {
        if (_blank is null || !IsInstanceValid(_blank))
            _blank = ImageTexture.CreateFromImage(Image.CreateEmpty(2, 2, false, Image.Format.Rgba8));
        Texture = picture ?? _blank;
        var size = Texture.GetSize();
        _look.SetShaderParameter("picture", size.X > 0 && size.Y > 0 ? size : Vector2.One);
    }

    public void Edge(float width, Color color)
    {
        _look.SetShaderParameter("border", _ui.Px(width));
        _look.SetShaderParameter("edge", color);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized && _look is not null)
            _look.SetShaderParameter("box", Size);
    }
}

/// <summary>The picture of a switch; the button that holds it is the one that changes it.</summary>
public sealed partial class PrismSwitch : Control
{
    private readonly PrismUi _ui;
    private bool _on;

    public PrismSwitch(PrismUi ui, bool on)
    {
        (_ui, _on) = (ui, on);
        CustomMinimumSize = ui.V(68, 44);
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    public bool On
    {
        get => _on;
        set
        {
            _on = value;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        DrawStyleBox(_ui.Box(_on ? _ui.Main : Colors.Transparent, 22, 2, _on ? _ui.Main : _ui.EdgeStrong), new Rect2(Vector2.Zero, Size));
        float radius = _ui.Px(14);
        DrawCircle(new Vector2(_on ? Size.X - _ui.Px(8) - radius : _ui.Px(8) + radius, Size.Y / 2), radius, _on ? _ui.Ink : _ui.Faint, true, -1, true);
    }
}

/// <summary>A square box that is ticked or not.</summary>
public sealed partial class PrismTick : Control
{
    private readonly PrismUi _ui;
    private bool _on;

    public PrismTick(PrismUi ui, bool on, float side = 30)
    {
        (_ui, _on) = (ui, on);
        CustomMinimumSize = ui.V(side, side);
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsVertical = SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
    }

    public bool On
    {
        get => _on;
        set
        {
            _on = value;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        DrawStyleBox(_ui.Box(_on ? _ui.Main : Colors.Transparent, 9, 2, _on ? _ui.Main : _ui.EdgeStrong), new Rect2(Vector2.Zero, Size));
        if (!_on)
            return;
        var tick = UniversalIcons.Get("prism-tick", (int)Math.Round(Size.X * 0.6f));
        DrawTexture(tick, ((Size - tick.GetSize()) / 2).Round(), _ui.Ink);
    }
}

/// <summary>A button with its own content inside: a card, a row of a list or an avatar. It measures what it holds.</summary>
public partial class PrismCard : Button
{
    public MarginContainer Content { get; } = new() { Name = "Content", MouseFilter = MouseFilterEnum.Ignore };
    private readonly float _minimumHeight;

    public PrismCard(string name, float minimumHeight = 0)
    {
        Name = name;
        _minimumHeight = minimumHeight;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        AddChild(Content);
        Content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Content.MinimumSizeChanged += Measure;
        CustomMinimumSize = new Vector2(0, minimumHeight);
    }

    public override void _Ready() => Measure();

    private void Measure()
    {
        var needed = Content.GetCombinedMinimumSize();
        // A card that draws its content itself keeps the size it was given.
        if (Content.GetChildCount() == 0)
            return;
        float height = Math.Max(_minimumHeight, needed.Y);
        if (!Mathf.IsEqualApprox(CustomMinimumSize.Y, height) || needed.X > CustomMinimumSize.X)
            CustomMinimumSize = new Vector2(Math.Max(CustomMinimumSize.X, needed.X), height);
    }

    public void Pad(PrismUi ui, float left, float top, float right, float bottom)
    {
        Content.AddThemeConstantOverride("margin_left", ui.Pi(left));
        Content.AddThemeConstantOverride("margin_top", ui.Pi(top));
        Content.AddThemeConstantOverride("margin_right", ui.Pi(right));
        Content.AddThemeConstantOverride("margin_bottom", ui.Pi(bottom));
    }
}

/// <summary>Several values in one box, with the chosen one filled: the pickers whose options are all in view.</summary>
public sealed partial class PrismSegments : PanelContainer
{
    private readonly PrismUi _ui;
    private readonly float _size;
    private readonly bool _even;
    public List<Button> Options { get; } = [];
    public int Selected { get; private set; } = -1;
    public event Action<int>? Picked;

    public PrismSegments(PrismUi ui, string name, IReadOnlyList<string> options, int selected, float height = 56, float size = 18, float pad = 5, float gap = 4, bool even = false)
    {
        (_ui, _size, _even) = (ui, size, even);
        Name = name;
        CustomMinimumSize = new Vector2(0, ui.Ph(height));
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeStyleboxOverride("panel", ui.Box(ui.Card, 14, 2, ui.Edge, pad, pad));
        var row = ui.Row(gap);
        AddChild(row);
        for (int index = 0; index < options.Count; index++)
        {
            int own = index;
            var button = new Button { Name = name + index, Text = options[index], SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseDefaultCursorShape = CursorShape.PointingHand, ToggleMode = true };
            button.Pressed += () =>
            {
                Select(own);
                Picked?.Invoke(own);
            };
            row.AddChild(button);
            Options.Add(button);
        }
        PrismLinks.Line(Options);
        Select(selected);
    }

    public void Select(int index)
    {
        Selected = index;
        for (int at = 0; at < Options.Count; at++)
        {
            bool on = at == index;
            Options[at].SetPressedNoSignal(on);
            _ui.Style(Options[at], _size, on ? 700 : 500);
            _ui.Paint(Options[at], on ? _ui.Main : Colors.Transparent, null, on ? _ui.Ink : _ui.Text, 9, 0, 10, 10);
        }
    }

    public void Enable(bool on)
    {
        Modulate = new Color(1, 1, 1, on ? 1 : 0.5f);
        foreach (var option in Options)
        {
            option.Disabled = !on;
            option.FocusMode = on ? FocusModeEnum.All : FocusModeEnum.None;
        }
    }
}

/// <summary>
/// A value with an arrow at each side: left and right change it, and confirming opens the whole list, so a long one (the
/// consoles) is as quick as a short one.
/// </summary>
public sealed partial class PrismStepper : OptionButton
{
    private readonly PrismUi _ui;
    private static ImageTexture? _none;

    public PrismStepper(PrismUi ui, string name, string caption, float height = 56)
    {
        _ui = ui;
        Name = name;
        AccessibilityName = caption;
        Alignment = HorizontalAlignment.Center;
        CustomMinimumSize = new Vector2(0, ui.Ph(height));
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        FitToLongestItem = false;
        TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        _none ??= ImageTexture.CreateFromImage(Image.CreateEmpty(1, 1, false, Image.Format.Rgba8));
        AddThemeIconOverride("arrow", _none);
        ui.Style(this, 20, 700);
        ui.Paint(this, ui.PanelMid, ui.EdgeStrong, ui.Text, 14, 2, 60, 60);
        // The list opens in the colours of the screen.
        GetPopup().AddThemeFontSizeOverride("font_size", ui.Fs(18));
    }

    public void Step(int by)
    {
        if (ItemCount < 2 || Disabled)
            return;
        Select((Selected + by + ItemCount) % ItemCount);
        EmitSignal(OptionButton.SignalName.ItemSelected, Selected);
    }

    public override void _GuiInput(InputEvent input)
    {
        int by = input.IsActionPressed("ui_left", true) ? -1 : input.IsActionPressed("ui_right", true) ? 1
            : input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click
                ? click.Position.X < _ui.Px(56) ? -1 : click.Position.X > Size.X - _ui.Px(56) ? 1 : 0 : 0;
        if (by == 0)
            return;
        AcceptEvent();
        if (input is InputEventMouseButton)
            GrabFocus();
        Step(by);
    }

    public override void _Draw()
    {
        foreach (var (icon, x) in new[] { ("prism-back", _ui.Px(34)), ("prism-next", Size.X - _ui.Px(34)) })
        {
            var glyph = UniversalIcons.Get(icon, _ui.Pi(22));
            DrawTexture(glyph, (new Vector2(x, Size.Y / 2) - glyph.GetSize() / 2).Round(), ItemCount > 1 ? _ui.Main : _ui.Fainter);
        }
    }
}

/// <summary>A volume from 0 to 100 as ten bars between a minus and a plus; left and right change it.</summary>
public sealed partial class PrismVolume : PrismCard
{
    private readonly PrismUi _ui;
    private readonly List<PanelContainer> _bars = [];
    private readonly Label _number;
    public int Value { get; private set; }
    public event Action<int>? Changed;

    public PrismVolume(PrismUi ui, string name, string caption, int value) : base(name, ui.Ph(60))
    {
        _ui = ui;
        AccessibilityName = caption;
        ui.Paint(this, ui.PanelMid, null, ui.Text, 14, 0);
        Pad(ui, 14, 0, 14, 0);
        var row = ui.Row(12);
        Content.AddChild(row);
        row.AddChild(Arrow("prism-minus", -10));
        var bars = ui.Row(5);
        bars.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(bars);
        for (int index = 0; index < 10; index++)
        {
            var bar = ui.Panel(ui.Edge, 4);
            bar.CustomMinimumSize = ui.V(4, 22);
            bar.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            bar.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            bars.AddChild(bar);
            _bars.Add(bar);
        }
        _number = ui.Label("", 19, 700, align: HorizontalAlignment.Right);
        _number.CustomMinimumSize = new Vector2(ui.Px(62) * ui.TextScale, 0);
        row.AddChild(_number);
        row.AddChild(Arrow("prism-plus", 10));
        Show(value);

        Button Arrow(string icon, int by)
        {
            var arrow = new Button { Icon = UniversalIcons.Get(icon, ui.Pi(22)), IconAlignment = HorizontalAlignment.Center, CustomMinimumSize = ui.V(44, 44), FocusMode = FocusModeEnum.None,
                SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseDefaultCursorShape = CursorShape.PointingHand };
            ui.Paint(arrow, Colors.Transparent, null, ui.Main, 10, 0, 0, 0);
            arrow.Pressed += () => Step(by);
            return arrow;
        }
    }

    private void Show(int value)
    {
        Value = value;
        _number.Text = $"{value} %";
        for (int index = 0; index < _bars.Count; index++)
            _bars[index].AddThemeStyleboxOverride("panel", _ui.Box(index < (value + 5) / 10 ? _ui.Main : _ui.Edge with { A = _ui.Contrast ? 0.35f : 1 }, 4));
    }

    private void Step(int by)
    {
        int next = Math.Clamp(Value + by, 0, 100);
        if (next == Value)
            return;
        Show(next);
        Changed?.Invoke(next);
    }

    public override void _GuiInput(InputEvent input)
    {
        int by = input.IsActionPressed("ui_left", true) ? -10 : input.IsActionPressed("ui_right", true) ? 10 : 0;
        if (by == 0)
            return;
        AcceptEvent();
        Step(by);
    }
}

/// <summary>How far a book goes: a piece per page or pair, the one in view lit; a click goes to it.</summary>
public sealed partial class PrismProgress : Control
{
    private readonly PrismUi _ui;
    private int _count, _current;
    public event Action<int>? Chosen;
    public Func<int, string>? Describe { get; set; }

    public PrismProgress(PrismUi ui)
    {
        _ui = ui;
        CustomMinimumSize = ui.V(0, 16);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        // Something to show, so the name of the pages under the mouse is asked for.
        TooltipText = " ";
        Resized += QueueRedraw;
    }

    public void Set(int count, int current)
    {
        (_count, _current) = (count, current);
        QueueRedraw();
    }

    private int At(Vector2 point) => _count == 0 ? 0 : Math.Clamp((int)(point.X / Math.Max(1, Size.X) * _count), 0, _count - 1);

    public override string _GetTooltip(Vector2 atPosition) => _count == 0 ? "" : Describe?.Invoke(At(atPosition)) ?? "";

    public override void _GuiInput(InputEvent input)
    {
        if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click || _count == 0)
            return;
        AcceptEvent();
        Chosen?.Invoke(At(click.Position));
    }

    public override void _Draw()
    {
        if (_count == 0)
            return;
        float step = Size.X / _count, gap = Math.Min(_ui.Px(6), step * 0.3f);
        float radius = Math.Min(5, (step - gap) / 2 / _ui.K);
        var (past, now, rest) = (_ui.Box(_ui.EdgeStrong, radius), _ui.Box(_ui.Main, radius), _ui.Box(_ui.Contrast ? new Color("#505050") : _ui.EdgeLow, radius));
        for (int index = 0; index < _count; index++)
            DrawStyleBox(index == _current ? now : index < _current ? past : rest, new Rect2(index * step, 0, step - gap, Size.Y));
    }
}

public static class PrismLinks
{
    /// <summary>Left and right go along the controls and stop at the ends.</summary>
    public static void Line(IReadOnlyList<Control> controls)
    {
        for (int index = 0; index < controls.Count; index++)
        {
            controls[index].FocusNeighborLeft = new NodePath("../" + controls[Math.Max(0, index - 1)].Name);
            controls[index].FocusNeighborRight = new NodePath("../" + controls[Math.Min(controls.Count - 1, index + 1)].Name);
        }
    }
}

/// <summary>A row that is switched on or off: its name, an optional line under it and the switch at the end.</summary>
public sealed partial class PrismToggle : PrismCard
{
    private readonly PrismSwitch _switch;
    public Label Title { get; }
    public Label? About { get; }

    public PrismToggle(PrismUi ui, string name, string title, string? about, bool on, float height = 76, float size = 21, float padX = 20, int weight = 700, Color? edge = null,
        string? icon = null)
        : base(name, ui.Px(height))
    {
        ToggleMode = true;
        ButtonPressed = on;
        ui.Paint(this, ui.Card, edge ?? ui.Edge, ui.Text);
        Pad(ui, padX, 8, padX, 8);
        AccessibilityName = title;
        var row = ui.Row(icon is null ? 18 : 16);
        Content.AddChild(row);
        if (icon is not null)
            row.AddChild(ui.Badged(icon));
        var texts = ui.Column();
        texts.Alignment = BoxContainer.AlignmentMode.Center;
        texts.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(texts);
        texts.AddChild(Title = ui.Label(title, size, weight, line: size > 22 ? 0 : 28, cut: true));
        if (about is not null)
            texts.AddChild(About = ui.Label(about, 16, 400, ui.Dim, 22, cut: true));
        row.AddChild(_switch = new PrismSwitch(ui, on));
        Toggled += pressed => _switch.On = pressed;
    }

    public void Set(bool on)
    {
        SetPressedNoSignal(on);
        _switch.On = on;
    }
}

/// <summary>
/// A row of a violet page: a hexagon with its icon, its name with a line under it and, at the end, a value or a control.
/// It is a button; with <see cref="Hold"/> the control at its end takes the selection instead and the row lights up.
/// </summary>
public partial class PrismLine : PrismCard
{
    private readonly PrismUi _ui;
    private readonly Color _edge;
    public HBoxContainer Line { get; }
    public PrismHex? Hex { get; }
    public Label TitleLabel { get; }
    public Label AboutLabel { get; }
    public string Title => TitleLabel.Text;
    public bool Chosen { get; private set; }

    public PrismLine(PrismUi ui, string name, string? icon, string title, string about = "", float height = 74, float size = 20, float hex = 46, Color? fill = null, Color? ink = null)
        : base(name, ui.Px(height))
    {
        (_ui, _edge) = (ui, ui.EdgeLow);
        AccessibilityName = about.Length > 0 ? $"{title}, {about}" : title;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Pad(ui, 18, 8, 18, 8);
        Content.AddChild(Line = ui.Row(16));
        if (icon is not null)
            Line.AddChild(Hex = ui.Badged(icon, hex, fill, ink));
        var texts = ui.Two(title, about, size);
        Line.AddChild(texts);
        (TitleLabel, AboutLabel) = (texts.GetChild<Label>(0), texts.GetChild<Label>(1));
        Mark(false);
    }

    public string About
    {
        get => AboutLabel.Text;
        set => (AboutLabel.Text, AboutLabel.Visible) = (value, value.Length > 0);
    }

    /// <summary>Lights the row: the one chosen, or the one whose control is selected.</summary>
    public void Mark(bool on)
    {
        Chosen = on;
        _ui.Paint(this, on ? _ui.Picked : _ui.Card, on ? _ui.Main : _edge, _ui.Text, 16);
    }

    public PrismLine Hold(params Control[] controls)
    {
        FocusMode = FocusModeEnum.None;
        MouseFilter = MouseFilterEnum.Pass;
        MouseDefaultCursorShape = CursorShape.Arrow;
        foreach (var control in controls)
        {
            Line.AddChild(control);
            control.FocusEntered += () => Mark(true);
            control.FocusExited += () => Mark(false);
        }
        return this;
    }
}

/// <summary>A slider drawn as a bar that fills; the row that holds it shows the selection.</summary>
public sealed partial class PrismSlider : HSlider
{
    public PrismSlider(PrismUi ui, string name, string caption, double value, float height = 12)
    {
        (Name, AccessibilityName) = (name, caption);
        (MinValue, MaxValue, Step, Value) = (0, 100, 1, value);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        CustomMinimumSize = ui.V(200, 44);
        MouseDefaultCursorShape = CursorShape.PointingHand;
        StyleBoxFlat Track(Color color)
        {
            var box = ui.Box(color, height / 2);
            box.ContentMarginTop = box.ContentMarginBottom = ui.Px(height / 2);
            return box;
        }
        AddThemeStyleboxOverride("slider", Track(ui.Picked));
        AddThemeStyleboxOverride("grabber_area", Track(ui.Bar));
        AddThemeStyleboxOverride("grabber_area_highlight", Track(ui.Main));
        var none = ImageTexture.CreateFromImage(Image.CreateEmpty(1, 1, false, Image.Format.Rgba8));
        foreach (string icon in new[] { "grabber", "grabber_highlight", "grabber_disabled" })
            AddThemeIconOverride(icon, none);
    }
}

/// <summary>
/// A choice shown as chips under its caption, with the interface of a list: what has many options shows the first ones
/// (and the one chosen) until «Más» opens the rest.
/// </summary>
public sealed partial class PrismChoice : VBoxContainer
{
    private readonly PrismUi _ui;
    private readonly HFlowContainer _flow;
    private readonly List<(string Text, Variant Data)> _items = [];
    private readonly int _short;
    private bool _open, _pending;

    public event Action<long>? ItemSelected;
    public int Selected { get; private set; } = -1;
    public int ItemCount => _items.Count;
    /// <summary>The words of the chip that opens the rest.</summary>
    public static string MoreText { get; set; } = "Más…";

    public PrismChoice(PrismUi ui, string name, string caption, int @short = 0)
    {
        (_ui, _short, Name, AccessibilityName) = (ui, @short, name, caption);
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", ui.Pi(10));
        AddChild(ui.Label(caption, 20, 700, ui.Soft, 28));
        _flow = new HFlowContainer { Name = "Chips", MouseFilter = MouseFilterEnum.Ignore };
        _flow.AddThemeConstantOverride("h_separation", ui.Pi(8));
        _flow.AddThemeConstantOverride("v_separation", ui.Pi(8));
        AddChild(_flow);
        _flow.SortChildren += () => Callable.From(Wire).CallDeferred();
    }

    public void AddItem(string text)
    {
        _items.Add((text, default));
        if (Selected < 0)
            Selected = 0;
        Rebuild();
    }

    public void Clear()
    {
        _items.Clear();
        Selected = -1;
        Rebuild();
    }

    public string GetItemText(int index) => _items[index].Text;
    public void SetItemMetadata(int index, Variant data) => _items[index] = _items[index] with { Data = data };
    public Variant GetItemMetadata(int index) => _items[index].Data;

    public void Select(int index)
    {
        Selected = index;
        Rebuild();
    }

    /// <summary>The control that takes the focus: the chip chosen.</summary>
    public Control? First
    {
        get
        {
            if (_pending)
                Fill();
            return _flow.GetNodeOrNull<Control>($"{Name}{Selected}") ?? _flow.GetChildren().OfType<Control>().FirstOrDefault();
        }
    }

    // Many changes in a row draw once.
    private void Rebuild()
    {
        if (_pending)
            return;
        _pending = true;
        Callable.From(() =>
        {
            if (_pending && IsInstanceValid(this))
                Fill();
        }).CallDeferred();
    }

    private void Fill()
    {
        _pending = false;
        var owner = IsInsideTree() ? GetViewport().GuiGetFocusOwner() : null;
        string? focused = owner?.GetParent() == _flow ? owner.Name : null;
        foreach (var child in _flow.GetChildren())
        {
            _flow.RemoveChild(child);
            child.QueueFree();
        }
        bool cut = !_open && _short > 0 && _items.Count > _short + 1;
        for (int index = 0; index < _items.Count; index++)
        {
            if (cut && index >= _short && index != Selected)
                continue;
            int at = index;
            var chip = _ui.Chip($"{Name}{index}", _items[index].Text, index == Selected);
            chip.Pressed += () =>
            {
                Selected = at;
                foreach (var other in _flow.GetChildren().OfType<Button>())
                    _ui.MarkChip(other, other == chip);
                ItemSelected?.Invoke(at);
            };
            _flow.AddChild(chip);
        }
        if (cut)
        {
            var more = _ui.Chip($"{Name}More", MoreText, false);
            more.Pressed += () =>
            {
                _open = true;
                Fill();
                _flow.GetNodeOrNull<Control>($"{Name}{_short}")?.GrabFocus();
            };
            _flow.AddChild(more);
        }
        if (focused is not null)
            _flow.GetNodeOrNull<Control>(focused)?.GrabFocus();
        Wire();
    }

    private Control[] _above = [], _below = [];

    /// <summary>What is above and below: the chips take the directions line by line, as they are drawn, between both.</summary>
    public void Between(Control? above, Control? below) => Between(above is null ? [] : [above], below is null ? [] : [below]);

    public void Between(Control[] above, Control[] below)
    {
        (_above, _below) = (above, below);
        if (_pending)
            Fill();
        Wire();
        Callable.From(Wire).CallDeferred();
    }

    /// <summary>The chips by the lines they are drawn in: left and right along one, up and down to the nearest of the next.</summary>
    private void Wire()
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || _above.Length + _below.Length == 0)
            return;
        var lines = _flow.GetChildren().OfType<Control>().GroupBy(chip => Mathf.RoundToInt(chip.Position.Y)).OrderBy(line => line.Key)
            .Select(line => line.OrderBy(chip => chip.Position.X).ToArray()).ToArray();
        if (lines.Length == 0)
            return;
        static float Middle(Control control) => control.GlobalPosition.X + control.Size.X / 2;
        static Control Nearest(Control[] line, Control to) => line.MinBy(chip => Math.Abs(Middle(chip) - Middle(to)))!;
        for (int at = 0; at < lines.Length; at++)
            for (int index = 0; index < lines[at].Length; index++)
            {
                var chip = lines[at][index];
                var up = at > 0 ? lines[at - 1] : _above;
                var down = at < lines.Length - 1 ? lines[at + 1] : _below;
                chip.FocusNeighborLeft = chip.GetPathTo(lines[at][Math.Max(0, index - 1)]);
                chip.FocusNeighborRight = chip.GetPathTo(lines[at][Math.Min(lines[at].Length - 1, index + 1)]);
                chip.FocusNeighborTop = chip.GetPathTo(up.Length > 0 ? Nearest(up, chip) : chip);
                chip.FocusNeighborBottom = chip.GetPathTo(down.Length > 0 ? Nearest(down, chip) : chip);
            }
        var chosen = _flow.GetNodeOrNull<Control>($"{Name}{Selected}") ?? lines[0][0];
        foreach (var control in _above.Where(IsInstanceValid))
            control.FocusNeighborBottom = control.GetPathTo(chosen);
        foreach (var control in _below.Where(IsInstanceValid))
            control.FocusNeighborTop = control.GetPathTo(Nearest(lines[^1], control));
    }
}

/// <summary>A level drawn as bars that grow, lit up to the one given.</summary>
public sealed partial class PrismLevel : Control
{
    private readonly PrismUi _ui;
    private readonly (int Level, int Count) _state;

    public PrismLevel(PrismUi ui, int level, int count)
    {
        (_ui, _state) = (ui, (level, count));
        CustomMinimumSize = ui.V(count * 20 - 6, 54);
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsVertical = SizeFlags.ShrinkBegin;
    }

    public override void _Draw()
    {
        for (int index = 0; index < _state.Count; index++)
        {
            float height = MathF.Round(_ui.Px(54) * (index + 1) / _state.Count);
            DrawStyleBox(_ui.Box(index < _state.Level ? _ui.Main : _ui.Edge, 4), new Rect2(_ui.Px(index * 20), _ui.Px(54) - height, _ui.Px(14), height));
        }
    }
}
