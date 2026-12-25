using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The global search and its keyboard over the Panel X (instrucción del usuario, 2026-12-24): the keyboard screen of the
/// first Xbox. The plate is drawn as the rest of the panel; the search and the keys are the ones of every interface.
/// </summary>
public partial class ProfilesScreen
{
    private sealed partial class PanelPlate : Control
    {
        /// <summary>The plate's pieces are drawn in the coordinates of their capture: this is their group in the canvas.</summary>
        private const float Size_ = 1.7f;
        private static readonly Vector2 Corner = new(-358.4f, -269.5f);
        private readonly PanelTone _tone;

        /// <summary>The black strip where what is searched is written.</summary>
        public MarginContainer Entry { get; } = new() { Name = "PlateEntry" };
        /// <summary>The words at the left, the results at the right, and both together.</summary>
        public MarginContainer Left { get; } = new() { Name = "PlateLeft" };
        public MarginContainer Right { get; } = new() { Name = "PlateRight" };
        public MarginContainer Inner { get; } = new() { Name = "PlateInner" };

        public PanelPlate(ProfilesScreen screen, LauncherProfile profile, string title, PopupPanel dialog)
        {
            Name = "PanelPlate";
            var look = screen._database.Panel.GetPreferences(profile.Id);
            _tone = look.Tone;
            bool still = screen._display.ReduceMotion;
            var mesh = new PanelMesh { Tone = look.Tone, Moving = look.MovingMesh && !still };
            AddChild(mesh);
            mesh.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            mesh.Look(new PanelView(Turn: 5, Bright: 0.55f, Near: "000400", Middle: "000a01", Far: "011203"), instant: true);
            var canvas = new PanelCanvas { Name = "PlateCanvas", Tone = look.Tone, FocusMode = FocusModeEnum.None };
            AddChild(canvas);
            canvas.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            canvas.Paint = _ =>
            {
                foreach (string name in PanelKit.PieceNames("search"))
                    canvas.Piece(name);
                using var group = canvas.Group(Corner.X, Corner.Y, Size_);
                canvas.Title(540, 200, title, 14, "#a6d83a", PanelAlign.Middle, wide: 1.3f);
                screen.PanelButton(canvas, 'B', 276, 567, 10, screen.T("ATRÁS", "BACK"), 240, 590, 18, -0.05f, 0.72f, dialog.Hide);
                screen.PanelButton(canvas, 'A', 743, 566, -10, screen.T("SELECCIONAR", "SELECT"), 780, 585, 18, 0.05f, 0.72f, () => { });
            };
            canvas.GuiInput += input => canvas.Mouse(input);
            // The pieces are drawn off the main thread, and the keys change with the controller in use.
            var watch = new Godot.Timer { WaitTime = 0.05, Autostart = true };
            watch.Timeout += () =>
            {
                if (canvas.Complete)
                    watch.WaitTime = 0.4;
                canvas.QueueRedraw();
            };
            AddChild(watch);
            foreach (var area in new[] { Entry, Left, Right, Inner })
            {
                area.MouseFilter = MouseFilterEnum.Ignore;
                AddChild(area);
            }
            Resized += Arrange;
            var bounds = dialog.GetNode<Control>("Bounds");
            bounds.GetNode<Control>("Panel").Visible = false;
            bounds.AddChild(this);
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }

        public Color Ink(string colour) => PanelKit.Tone(new Color(colour), _tone, false);

        private void Arrange()
        {
            float scale = Math.Min(Size.X / PanelKit.Frame.Size.X, Size.Y / PanelKit.Frame.Size.Y);
            void Put(Control area, float left, float top, float right, float bottom)
            {
                Vector2 At(float x, float y) => Size / 2 + (Corner + new Vector2(x, y) * Size_ - PanelKit.Frame.GetCenter()) * scale;
                (area.Position, area.Size) = (At(left, top), At(right, bottom) - At(left, top));
            }
            Put(Entry, 318, 213, 776, 250);
            Put(Left, 157, 270, 330, 484);
            Put(Right, 340, 270, 872, 484);
            Put(Inner, 157, 270, 872, 484);
        }
    }

    private Color PanelInk(string colour) => PanelKit.Tone(new Color(colour), _panel?.Look.Tone ?? PanelTone.Green, false);

    /// <summary>A key of the plate: its corner cut, black with a green edge, yellow when it is chosen.</summary>
    private void PanelKeyLook(Button key, int font, bool left)
    {
        int cut = Math.Max(6, font * 2 / 3);
        StyleBoxFlat Box(string fill, string edge, int border)
        {
            // Corners of a single segment are cut, not round.
            var box = new StyleBoxFlat { BgColor = PanelInk(fill), BorderColor = PanelInk(edge), CornerDetail = 1, CornerRadiusTopLeft = cut };
            box.SetBorderWidthAll(border);
            box.ContentMarginLeft = box.ContentMarginRight = cut;
            box.ContentMarginTop = box.ContentMarginBottom = 4;
            return box;
        }
        string rest = left ? "#06400c" : "#010c02";
        key.AddThemeStyleboxOverride("normal", Box(rest, "#3f7a1c", 2));
        key.AddThemeStyleboxOverride("disabled", Box(rest, "#3f7a1c", 2));
        key.AddThemeStyleboxOverride("hover", Box("#0a5a14", "#6fae2a", 2));
        key.AddThemeStyleboxOverride("pressed", Box(left ? "#0a5a14" : "#1f5a10", "#a6d83a", 2));
        key.AddThemeStyleboxOverride("hover_pressed", Box("#0a5a14", "#a6d83a", 2));
        key.AddThemeStyleboxOverride("focus", Box("#a0a90a", "#e6ea4a", 2));
        key.AddThemeFontOverride("font", PanelKit.Font);
        key.AddThemeFontSizeOverride("font_size", font);
        foreach (string colour in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "icon_normal_color", "icon_hover_color", "icon_pressed_color" })
            key.AddThemeColorOverride(colour, PanelInk("#a6cf6a"));
        key.AddThemeColorOverride("font_focus_color", PanelInk("#1c3a06"));
        key.AddThemeColorOverride("icon_focus_color", PanelInk("#1c3a06"));
        // The words of a result are labels: they darken with the light behind them.
        key.FocusEntered += () => Words("#1c3a06", "#2f4a06");
        key.FocusExited += () => Words("#e6f0dc", "#8fc83a");
        void Words(string first, string second)
        {
            foreach (var (label, index) in FindChildrenIn<Label>(key).Select((label, index) => (label, index)))
                label.AddThemeColorOverride("font_color", PanelInk(index == 0 ? first : second));
        }
    }

    /// <summary>What is written, in the black strip of the plate.</summary>
    private void PanelFieldLook(LineEdit field, int font)
    {
        foreach (string state in new[] { "normal", "read_only" })
            field.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        field.AddThemeStyleboxOverride("focus", new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = PanelInk("#c6ce1e"), BorderWidthBottom = 3 });
        field.AddThemeFontOverride("font", PanelKit.Font);
        field.AddThemeFontSizeOverride("font_size", font);
        field.AddThemeColorOverride("font_color", PanelInk("#d6e8c0"));
        field.AddThemeColorOverride("caret_color", PanelInk("#d6e8c0"));
        field.AddThemeColorOverride("font_placeholder_color", PanelInk("#5f8a3a"));
        field.CustomMinimumSize = Vector2.Zero;
        field.SizeFlagsVertical = SizeFlags.ExpandFill;
    }
}
