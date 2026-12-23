using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The XMB's options (R6): the PS3-style side menu that Triangle opens, with its levels. The theme, the
/// background, the presentation, the category logos and the collections are in its «Editar interfaz» panel
/// (2026-12-16, ProfilesScreen.XmbEditPanel.cs).
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>One value of an option, unfolded beside the band.</summary>
    private sealed record XmbValue(string Text, bool Chosen, Action Choose);

    /// <summary>A line of the options: it runs something, opens another level, switches in place or unfolds its values.</summary>
    private sealed record XmbEntry(string Name, string Icon, string Text)
    {
        public string? Description { get; init; }
        /// <summary>The name used when the level stays behind, dimmed.</summary>
        public string? Short { get; init; }
        /// <summary>Runs with the menu already closed.</summary>
        public Action? Run { get; init; }
        /// <summary>Opens a window over the menu, which stays; it returns to this line.</summary>
        public Action<Button>? Window { get; init; }
        public Func<XmbPage>? Page { get; init; }
        public Func<bool>? Switch { get; init; }
        public Action? Toggle { get; init; }
        public Func<IReadOnlyList<XmbValue>>? Values { get; init; }
        public bool Danger { get; init; }
        public bool Disabled { get; init; }
    }

    /// <summary>A level of the options. The first one shows the picture and the name of what was chosen.</summary>
    private sealed record XmbPage(string Caption, string Title, IReadOnlyList<XmbEntry> Entries)
    {
        public Texture2D? Picture { get; init; }
        public bool First { get; init; }
        public bool Wide { get; init; }
    }

    /// <summary>
    /// The options at the right edge (Triangle; canvas approved 2026-12-23): a dark band with icons whose levels open in
    /// the same place, the previous one staying dimmed at its left, and values that unfold beside it.
    /// </summary>
    private sealed class XmbOptionsView
    {
        private readonly ProfilesScreen _owner;
        private readonly XmbSounds? _sounds;
        private readonly bool _still;
        private readonly Action _close;
        private readonly Control _root;
        private readonly List<(XmbPage Page, int Selected)> _levels = [];
        private readonly float _u, _scale;
        private Control _content = null!;
        private VBoxContainer? _values;
        private Button? _valuesRow;
        private List<Button> _rows = [];

        public Control Root => _root;
        public int Depth => _levels.Count;
        public bool Choosing => _values is not null;

        public XmbOptionsView(ProfilesScreen owner, Control surface, XmbPage page, XmbSounds? sounds, bool still, Action close)
        {
            (_owner, _sounds, _still, _close) = (owner, sounds, still, close);
            _scale = Math.Max(1f, owner.Theme.DefaultFontSize / 16f);
            _u = Math.Min(surface.Size.Y / 698f, surface.Size.X / 1240f);
            _root = new Control { Name = "XmbOptionsMenu", MouseFilter = MouseFilterEnum.Stop };
            _root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            surface.AddChild(_root);
            _root.Size = surface.Size;
            _root.GuiInput += input =>
            {
                // A click beside the band goes back, like Back.
                if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                {
                    _root.AcceptEvent();
                    Back();
                }
            };
            _levels.Add((page, 0));
            Build(slide: true);
        }

        private int Font(float points) => Math.Max(10, (int)Math.Round(points * _u * _scale));

        private Label Text(string name, string text, float points, bool medium = false, float alpha = 1)
        {
            var label = XmbKit.Text(name, Font(points), medium);
            label.Text = text;
            label.Modulate = new Color(1, 1, 1, alpha);
            label.VerticalAlignment = VerticalAlignment.Center;
            return label;
        }

        /// <summary>Back: the unfolded values, then the level, then the menu.</summary>
        public void Back()
        {
            _sounds?.Play(XmbSoundCue.Back);
            if (_values is not null)
                CloseValues();
            else if (_levels.Count > 1)
            {
                _levels.RemoveAt(_levels.Count - 1);
                Build();
            }
            else
                _close();
        }

        private void Build(bool slide = false)
        {
            if (IsInstanceValid(_content))
            {
                _root.RemoveChild(_content);
                _content.QueueFree();
            }
            _values = null;
            _valuesRow = null;
            _rows = [];
            var (page, selected) = _levels[^1];
            float height = _root.Size.Y, width = Math.Min(_root.Size.X, (page.Wide ? 470 : 430) * _u * Math.Min(_scale, 1.35f)), left = _root.Size.X - width;
            _content = new Control { Name = "XmbOptionsLevel", MouseFilter = MouseFilterEnum.Ignore };
            _content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _root.AddChild(_content);
            _content.Size = _root.Size;
            if (_levels.Count == 2)
                Trail(left);
            bool contrast = _owner._display.HighContrast;
            var band = new ColorRect { Name = "XmbOptionsBand", MouseFilter = MouseFilterEnum.Stop, Color = Colors.Black };
            if (!contrast)
                band.Material = XmbParts.Material(XmbParts.BandShader);
            XmbParts.Put(_content, band, left, 0, width, height);
            var edge = new ColorRect { Color = new Color(1, 1, 1, contrast ? 1 : 0.14f), MouseFilter = MouseFilterEnum.Ignore };
            XmbParts.Put(band, edge, 0, 0, Math.Max(1, _u), height);
            float pad = 56 * _u, room = width - pad - 30 * _u;
            if (page.First)
            {
                float words = pad;
                if (page.Picture is { } picture)
                {
                    XmbParts.Put(band, new TextureRect { Name = "XmbOptionsPicture", Texture = picture, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = Covers(picture) ? TextureRect.StretchModeEnum.KeepAspectCovered : TextureRect.StretchModeEnum.KeepAspectCentered,
                        MouseFilter = MouseFilterEnum.Ignore }, pad, 110 * _u, 64 * _u, 36 * _u);
                    words += 78 * _u;
                }
                XmbParts.Put(band, Text("XmbOptionsTitle", page.Title, 15, medium: true), words, 106 * _u, width - words - 30 * _u, Font(15) * 1.5f);
                XmbParts.Put(band, Text("XmbOptionsCaption", page.Caption, 12, alpha: 0.7f), words, 106 * _u + Font(15) * 1.42f, width - words - 30 * _u, Font(12) * 1.5f);
            }
            else
            {
                XmbParts.Put(band, Text("XmbOptionsCaption", page.Caption.ToUpper(System.Globalization.CultureInfo.CurrentCulture), 13, alpha: 0.7f), pad, 107 * _u, room, Font(13) * 1.5f);
                XmbParts.Put(band, Text("XmbOptionsTitle", page.Title, 18, medium: true), pad, 109 * _u + Font(13) * 1.45f, room, Font(18) * 1.5f);
            }
            float top = 190 * _u, bottom = 56 * _u;
            var scroll = new ScrollContainer { Name = "XmbOptionsScroll", FollowFocus = true, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever };
            var list = new VBoxContainer { Name = "XmbOptionsList", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
            list.AddThemeConstantOverride("separation", (int)Math.Round(2 * _u));
            scroll.AddChild(list);
            foreach (var entry in page.Entries)
                Row(list, entry, width);
            // The first level sits in the middle of the band; the deeper ones start under their heading.
            float needed = page.Entries.Count * (50 * _scale + 2) * _u + 14 * _u;
            if (page.First && (height - needed) / 2 > 160 * _u)
                top = (height - needed) / 2;
            XmbParts.Put(band, scroll, 0, top, width, height - top - bottom);
            var enabled = _rows.Where(row => !row.Disabled).ToList();
            if (enabled.Count > 0)
            {
                SetFocusCycle(enabled);
                var first = _rows[Math.Clamp(selected, 0, _rows.Count - 1)];
                (first.Disabled ? enabled[0] : first).GrabFocus();
            }
            if (_still)
                return;
            _content.Modulate = new Color(1, 1, 1, 0);
            var show = _content.CreateTween().SetParallel();
            show.TweenProperty(_content, "modulate:a", 1f, 0.16);
            if (slide)
                show.TweenProperty(band, "position:x", left, 0.18).From(left + width * 0.4f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }

        // The level it came from, dimmed at the left of the band.
        private void Trail(float left)
        {
            var (page, selected) = _levels[^2];
            var lines = page.Entries.Where(entry => entry.Name != "XmbOptionSearch").ToList();
            float width = 220 * _u;
            var trail = XmbParts.Shade("XmbOptionsTrail", false, (0, new Color(0, 0, 0, 0)), (0.4f, new Color(0, 0, 0, 0.55f)), (1, new Color(0, 0, 0, 0.55f)));
            XmbParts.Put(_content, trail, left - width, 0, width, _root.Size.Y);
            float line = Font(15) * 1.36f, step = line + 12 * _u, y = (_root.Size.Y - lines.Count * step + 12 * _u) / 2;
            for (int index = 0; index < lines.Count; index++)
            {
                bool here = index == selected;
                var label = Text($"XmbOptionsTrail{index}", here ? lines[index].Text.TrimEnd('…') + " ›" : lines[index].Short ?? lines[index].Text, 15, medium: here, alpha: here ? 0.85f : 0.6f);
                label.HorizontalAlignment = HorizontalAlignment.Right;
                XmbParts.Put(trail, label, 0, y + index * step, width - 22 * _u, line);
            }
        }

        private void Row(VBoxContainer list, XmbEntry entry, float width)
        {
            float pad = 56 * _u, plain = 50 * _u * _scale;
            var row = new Button { Name = entry.Name, FocusMode = entry.Disabled ? FocusModeEnum.None : FocusModeEnum.All, Disabled = entry.Disabled,
                CustomMinimumSize = new Vector2(width, plain), AccessibilityName = entry.Text, Modulate = new Color(1, 1, 1, entry.Disabled ? 0.4f : 1) };
            foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus", "disabled" })
                row.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
            var light = XmbParts.Shade("Light", false, (0, new Color(1, 1, 1, 0.2f)), (1, new Color(1, 1, 1, 0.06f)));
            light.Visible = false;
            row.AddChild(light);
            var edge = new ColorRect { Color = _owner._display.HighContrast ? Colors.Yellow : Colors.White, MouseFilter = MouseFilterEnum.Ignore };
            light.AddChild(edge);
            var ink = entry.Danger ? new Color("ff8a8a") : Colors.White;
            var icon = new TextureRect { Texture = UniversalIcons.Get(entry.Icon, (int)Math.Round(20 * _u * _scale)), Modulate = new Color(ink, 0.9f), MouseFilter = MouseFilterEnum.Ignore,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
            row.AddChild(icon);
            var title = Text("Title", entry.Text, 18);
            if (entry.Danger)
                title.AddThemeColorOverride("font_color", new Color("ffb0b0"));
            row.AddChild(title);
            var note = Text("Note", "", 12.5f, alpha: 0.75f);
            row.AddChild(note);
            XmbSwitch? knob = null;
            Label? chevron = null;
            if (entry.Switch is not null)
                row.AddChild(knob = new XmbSwitch { Name = "Switch", MouseFilter = MouseFilterEnum.Ignore });
            else if (entry.Page is not null || entry.Text.EndsWith('…'))
            {
                chevron = Text("Chevron", "›", 18, alpha: 0.6f);
                chevron.HorizontalAlignment = HorizontalAlignment.Right;
                row.AddChild(chevron);
            }
            void Arrange(bool lit)
            {
                note.Text = (entry.Values is { } values ? values().FirstOrDefault(value => value.Chosen)?.Text : null) ?? entry.Description ?? "";
                if (entry.Switch is { } state)
                {
                    knob!.On = state();
                    row.AccessibilityName = entry.Text + ": " + (knob.On ? _owner.T("sí", "on") : _owner.T("no", "off"));
                }
                bool described = lit && note.Text.Length > 0;
                float height = described ? 64 * _u * _scale : plain;
                row.CustomMinimumSize = new Vector2(width, height);
                (light.Position, light.Size, light.Visible) = (Vector2.Zero, new Vector2(width, height), lit);
                edge.Size = new Vector2(3 * _u, height);
                float side = 18 * _u * _scale, slot = 24 * _u * _scale, words = pad + slot + 16 * _u, tail = knob is null && chevron is null ? 30 * _u : 78 * _u;
                (icon.Position, icon.Size) = (new Vector2(pad + (slot - side) / 2, (height - side) / 2), new Vector2(side, side));
                int font = Font(lit ? 20 : 18);
                XmbKit.FontSize(title, font);
                title.AddThemeFontOverride("font", lit ? XmbKit.Medium : XmbKit.Regular);
                float line = font * 1.36f, second = Font(12.5f) * 1.36f, start = (height - line - (described ? second + _u : 0)) / 2;
                (title.Position, title.Size) = (new Vector2(words, start), new Vector2(width - words - tail, line));
                note.Visible = described;
                (note.Position, note.Size) = (new Vector2(words, start + line + _u), new Vector2(width - words - tail, second));
                if (knob is not null)
                    (knob.Position, knob.Size) = (new Vector2(width - 68 * _u, height / 2 - 10 * _u), new Vector2(38, 20) * _u);
                if (chevron is not null)
                    (chevron.Position, chevron.Size) = (new Vector2(width - 60 * _u, 0), new Vector2(30 * _u, height));
            }
            Arrange(false);
            row.FocusEntered += () =>
            {
                Arrange(true);
                _levels[^1] = (_levels[^1].Page, _rows.IndexOf(row));
                if (_values is null)
                    _sounds?.Play(XmbSoundCue.Cursor);
            };
            row.FocusExited += () =>
            {
                // Its values unfold beside it: the line stays lit.
                if (_valuesRow != row)
                    Arrange(false);
            };
            row.Pressed += () =>
            {
                _sounds?.Play(XmbSoundCue.Confirm);
                if (entry.Toggle is { } toggle)
                {
                    toggle();
                    Arrange(true);
                }
                else if (entry.Page is { } page)
                {
                    _levels.Add((page(), 0));
                    Build();
                }
                else if (entry.Values is { } values)
                    OpenValues(row, values());
                else if (entry.Window is { } window)
                    window(row);
                else if (entry.Run is { } run)
                {
                    // The menu closes before the option runs, so a window it opens returns to the XMB itself.
                    _close();
                    run();
                }
            };
            list.AddChild(row);
            _rows.Add(row);
        }

        private void OpenValues(Button row, IReadOnlyList<XmbValue> values)
        {
            _valuesRow = row;
            float gap = 6 * _u, line = Font(15) * 1.36f + 12 * _u, bandLeft = row.GetGlobalRect().Position.X - _root.GetGlobalRect().Position.X;
            float middle = row.GetGlobalRect().Position.Y - _root.GetGlobalRect().Position.Y, limit = _root.Size.Y - 120 * _u;
            float needed = Math.Min(values.Count * (line + gap) - gap, limit), top = Math.Clamp(middle, 60 * _u, Math.Max(60 * _u, _root.Size.Y - 60 * _u - needed));
            var scroll = new ScrollContainer { Name = "XmbOptionsValuesScroll", FollowFocus = true, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever };
            _values = new VBoxContainer { Name = "XmbOptionsValues", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _values.AddThemeConstantOverride("separation", (int)Math.Round(gap));
            scroll.AddChild(_values);
            float width = Math.Min(360 * _u * _scale, bandLeft - 30 * _u);
            XmbParts.Put(_content, scroll, bandLeft - 30 * _u - width, top, width, needed);
            var buttons = new List<Button>();
            foreach (var value in values)
            {
                var button = new Button { Name = $"XmbOptionsValue{buttons.Count}", Text = (value.Chosen ? "✓ " : "") + value.Text, AccessibilityName = value.Text, FocusMode = FocusModeEnum.All,
                    SizeFlagsHorizontal = SizeFlags.ShrinkEnd, CustomMinimumSize = new Vector2(0, line) };
                button.AddThemeFontOverride("font", value.Chosen ? XmbKit.Medium : XmbKit.Regular);
                button.AddThemeFontSizeOverride("font_size", Font(15));
                foreach (string color in new[] { "font_color", "font_focus_color", "font_hover_color", "font_pressed_color" })
                    button.AddThemeColorOverride(color, new Color(1, 1, 1, value.Chosen || color == "font_focus_color" ? 1 : 0.7f));
                foreach (string state in new[] { "normal", "hover", "pressed" })
                    button.AddThemeStyleboxOverride(state, XmbParts.Box(new Color(0, 0, 0, 0.18f), 16 * _u, 16 * _u, 6 * _u));
                button.AddThemeStyleboxOverride("focus", XmbParts.Box(new Color(1, 1, 1, _owner._display.HighContrast ? 0.5f : 0.22f), 16 * _u, 16 * _u, 6 * _u));
                button.FocusEntered += () => _sounds?.Play(XmbSoundCue.Cursor);
                button.Pressed += () =>
                {
                    _sounds?.Play(XmbSoundCue.Confirm);
                    value.Choose();
                    CloseValues();
                };
                _values.AddChild(button);
                buttons.Add(button);
            }
            SetFocusCycle(buttons);
            buttons[Math.Max(0, values.ToList().FindIndex(value => value.Chosen))].GrabFocus();
        }

        private void CloseValues()
        {
            var row = _valuesRow;
            if (_values?.GetParent() is { } scroll)
            {
                _content.RemoveChild(scroll);
                scroll.QueueFree();
            }
            _values = null;
            _valuesRow = null;
            row?.GrabFocus();
        }

        public void Dispose()
        {
            _root.Name = "XmbOptionsMenuClosing";
            _root.MouseFilter = MouseFilterEnum.Ignore;
            foreach (var button in FindChildrenIn<Button>(_root))
                button.FocusMode = FocusModeEnum.None;
            if (_still)
            {
                _root.QueueFree();
                return;
            }
            var fade = _root.CreateTween();
            fade.TweenProperty(_root, "modulate:a", 0f, 0.12);
            fade.TweenCallback(Callable.From(_root.QueueFree));
        }
    }

    /// <summary>A wide picture fills its frame; a logo, a glyph or a square icon shows whole inside it.</summary>
    private static bool Covers(Texture2D picture) => picture.GetWidth() is > 0 and var width && picture.GetHeight() is > 0 and var height
        && width / (float)height is > 1.25f and < 3f;

    private string[] XmbRepresentationNames() =>
    [
        T("Caja o formato físico", "Case or physical format"), T("Folleto digital", "Digital booklet"), T("Solo fondo y música", "Background and music only")
    ];
}
