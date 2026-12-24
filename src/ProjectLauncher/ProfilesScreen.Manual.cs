using Godot;
using ProjectLauncher.Core;
using ProjectLauncher.Pdf.Windows;

public partial class ProfilesScreen
{
    private const int ManualPageLimit = 2048;

    private enum ManualView { Read, Pages, Magnify }

    /// <summary>How long each half of a page turn takes, in seconds (R4).</summary>
    private const double ManualTurnHalf = 0.17;

    private bool HasManual(GameEntry game) =>
        _database.Resources.List(game.Id).Any(resource => resource.Kind == ResourceKind.Manual && resource.Present);

    /// <summary>
    /// Pages through the game's manual (look «Atril» of the canvas approved 2026-12-23): the pages fill the screen between
    /// two arrows, with a bar that shows how far it goes, a view of all the pages and another one that magnifies. Left and right, the bumpers or Page Up and Page Down turn pages. In a wide
    /// window the manual opens as a booklet (R4): the cover alone on the right, then facing pages (2–3, 4–5…), and the
    /// page turns over the spine; in a narrow window one page is shown at a time.
    /// </summary>
    private void ShowManual(long profileId, GameEntry game, Control? opener)
    {
        GameManual? manual;
        try
        {
            manual = _database.Resources.OpenManual(game.Id, new WindowsPdfRenderer());
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            GD.Print($"Manual unavailable ({error.GetType().Name}).");
            manual = null;
        }
        bool reduceMotion = _display.ReduceMotion;
        var (window, ui, board) = CreatePrismWindow("ManualReader", T($"Manual de {game.Title}", $"{game.Title} manual"), opener);
        var dialog = window.Dialog;
        var host = GetWindow();
        var view = ManualView.Read;
        // The faces of the prism behind the arrows.
        Control[] wings = [.. new[] { false, true }.Select(right =>
        {
            var face = new PrismFacets(ui, 250, 886).Face(ui.Contrast ? ui.Card : new Color("#1E1838"), right ? [250, 0, 0, 144, 0, 886, 250, 886] : [0, 0, 250, 144, 250, 886, 0, 886]);
            board.AddChild(face);
            face.SetAnchorsPreset(right ? LayoutPreset.TopRight : LayoutPreset.TopLeft);
            (face.OffsetLeft, face.OffsetRight, face.OffsetTop, face.OffsetBottom) = (right ? -ui.Px(250) : 0, right ? 0 : ui.Px(250), ui.Px(90), ui.Px(976));
            return (Control)face;
        })];
        var column = ui.Column(14, "ManualColumn");
        var frame = ui.Inset(column, 48, 22, 48, 24);
        board.AddChild(frame);
        frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // ---- Header ----
        var header = ui.Row(16);
        column.AddChild(header);
        header.AddChild(GamePicture(ui, game.Id, 40, 59, 8, 128));
        var names = ui.Column();
        names.Alignment = BoxContainer.AlignmentMode.Center;
        SetWide(names);
        header.AddChild(names);
        names.AddChild(ui.Label(T("Manual", "Manual"), 28, 700, line: 36));
        names.AddChild(ui.Label(game.Title, 18, 400, ui.Soft, 24, cut: true));
        var tools = ui.Row(12);
        header.AddChild(tools);
        Button Tool(string name, string text, string icon, float size, float iconSize, float pad)
        {
            var button = ui.Button(name, text, icon, height: 54, size: size, iconSize: iconSize, padLeft: pad, padRight: pad);
            tools.AddChild(button);
            return button;
        }
        var allPages = Tool("ManualPages", T("Todas las páginas", "All pages"), "prism-pages", 19, 22, 20);
        var magnify = Tool("ManualZoom", T("Ampliar", "Magnify"), "prism-zoom", 19, 22, 20);
        var close = Tool("ManualClose", "", "prism-close", 20, 24, 0);
        close.CustomMinimumSize = new Vector2(ui.Ph(54), ui.Ph(54));
        close.TooltipText = close.AccessibilityName = T("Cerrar", "Close");
        var resume = Tool("ManualResume", T("Seguir leyendo", "Keep reading"), "prism-back", 20, 24, 24);

        // ---- The pages, between the arrows ----
        var middle = ui.Row(24);
        middle.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.AddChild(middle);
        PrismCard Arrow(string name, string text, string icon)
        {
            var arrow = new PrismCard(name) { CustomMinimumSize = ui.V(72, 83), SizeFlagsVertical = SizeFlags.ShrinkCenter, AccessibilityName = text, TooltipText = text };
            ui.Paint(arrow, Colors.Transparent, null, ui.Text, 18, 0, 0, 0);
            var hex = new PrismHex(ui, 72, 83) { Whole = true, Fill = ui.Badge, Icon = icon, IconSize = 30, IconColor = ui.Text };
            arrow.AddChild(hex);
            hex.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            return arrow;
        }
        var previous = Arrow("ManualPrevious", T("Página anterior", "Previous page"), "prism-back");
        var next = Arrow("ManualNext", T("Página siguiente", "Next page"), "prism-next");
        middle.AddChild(previous);
        var canvas = new Panel { Name = "ManualCanvas", ClipContents = true, SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass };
        canvas.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        var canvasRoom = ui.Inset(canvas, 0, 5, 0, 5);
        SetWide(canvasRoom);
        middle.AddChild(canvasRoom);
        middle.AddChild(next);
        TextureRect Sheet(string name) => new()
        {
            Name = name, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore
        };
        // The page in view (in a booklet, the left page of the pair, or the cover) and the page facing it.
        var page = Sheet("ManualPage");
        var facing = Sheet("ManualFacing");
        facing.Visible = false;
        canvas.AddChild(page);
        canvas.AddChild(facing);
        // A soft shadow along the spine makes the pair read as a bound booklet.
        var spine = new TextureRect
        {
            Name = "ManualSpine", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore, Visible = false,
            Texture = new GradientTexture2D
            {
                Width = 64, Height = 4,
                Gradient = new Gradient
                {
                    Offsets = [0, 0.5f, 1],
                    Colors = [new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.32f), new Color(0, 0, 0, 0)]
                }
            }
        };
        canvas.AddChild(spine);
        // ---- All the pages ----
        var sheets = ui.Scroll("ManualSheets", bar: false);
        var sheetsRoom = ScrollRoom(ui, sheets);
        column.AddChild(sheetsRoom);
        var sheetsCenter = new CenterContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        sheets.AddChild(sheetsCenter);
        var sheetGrid = new GridContainer { Columns = 5, MouseFilter = MouseFilterEnum.Ignore };
        sheetGrid.AddThemeConstantOverride("h_separation", ui.Pi(18));
        sheetGrid.AddThemeConstantOverride("v_separation", ui.Pi(18));
        sheetsCenter.AddChild(ui.Inset(sheetGrid, 6, 6, 6, 6));

        // ---- Footers: where it is, or how much it is magnified ----
        var footer = ui.Row(28);
        column.AddChild(footer);
        var number = ui.Label("", 20, 700, name: "ManualPageNumber");
        number.CustomMinimumSize = new Vector2(ui.Px(250) * ui.TextScale, 0);
        footer.AddChild(number);
        var progress = new PrismProgress(ui) { Name = "ManualProgress" };
        SetWide(progress);
        footer.AddChild(progress);
        var zoomBox = ui.Panel(ui.PanelMid, 16, 2, ui.EdgeStrong, 10, 0);
        zoomBox.CustomMinimumSize = new Vector2(0, ui.Ph(60));
        footer.AddChild(zoomBox);
        var zoomRow = ui.Row(8);
        zoomBox.AddChild(zoomRow);
        Button ZoomStep(string name, string text, string icon)
        {
            var button = new Button { Name = name, Icon = UniversalIcons.Get(icon, ui.Pi(22)), IconAlignment = HorizontalAlignment.Center, CustomMinimumSize = ui.V(46, 46),
                SizeFlagsVertical = SizeFlags.ShrinkCenter, AccessibilityName = text, TooltipText = text, FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
            ui.Paint(button, Colors.Transparent, null, ui.Main, 10, 0, 0, 0);
            return button;
        }
        var zoomOut = ZoomStep("ManualZoomOut", T("Alejar", "Zoom out"), "prism-minus");
        var zoomIn = ZoomStep("ManualZoomIn", T("Acercar", "Zoom in"), "prism-plus");
        zoomRow.AddChild(zoomOut);
        var zoomText = ui.Label("", 20, 700, align: HorizontalAlignment.Center, name: "ManualZoomText");
        zoomText.CustomMinimumSize = new Vector2(ui.Px(76) * ui.TextScale, 0);
        zoomRow.AddChild(zoomText);
        zoomRow.AddChild(zoomIn);
        var zoomTip = ui.Label(T("Mueve la página con las flechas o el stick.", "Move the page with the arrows or the stick."), 19, 400, ui.Dim, cut: true);
        footer.AddChild(zoomTip);
        var hints = PrismHintRow(ui, "ManualHints");
        footer.AddChild(hints);
        var previousMode = host.Mode;
        bool expanded = false;
        float zoom = 1;
        Vector2 offset = Vector2.Zero;
        int current = 0;
        int count = manual?.PageCount ?? 0;
        bool booklet = false;
        // Pages are rendered away from the main thread, which also feeds the music: the reader first moves to a page
        // (goal) and shows it (current) when it is ready.
        int goal = 0;
        bool goalBooklet = false, goalAnimated = false, showing = true, rendering = false, closed = false;
        var cache = new Dictionary<int, Texture2D?>();
        // The small pictures of all the pages are made after the ones being read.
        var small = new Dictionary<int, Texture2D?>();
        var slots = new Dictionary<int, (TextureRect Picture, Label Number)>();
        var sheetCards = new List<(PrismCard Card, int Start)>();
        bool sheetsBooklet = false;
        var recent = new List<int>();
        Tween? turning = null;
        var leaves = new List<Control>();
        canvas.Resized += () =>
        {
            // Resizing may switch between one page and the booklet.
            if (count > 0 && Booklet() != goalBooklet)
                Show(goal, animate: false);
            else
                LayoutPage();
        };
        previous.Pressed += () => Show(Step(-1));
        next.Pressed += () => Show(Step(1));
        progress.Chosen += index => Show(StartOf(index));
        progress.Describe = index => PageName(StartOf(index));
        allPages.Pressed += () => Go(ManualView.Pages);
        magnify.Pressed += () => SetZoom(1.95f);
        zoomIn.Pressed += () => SetZoom(zoom * 1.25f);
        zoomOut.Pressed += () => SetZoom(zoom / 1.25f);
        resume.Pressed += () => Go(ManualView.Read);
        close.Pressed += dialog.Hide;
        previous.FocusEntered += RefreshInputHints;
        next.FocusEntered += RefreshInputHints;
        _windowBack[dialog.GetInstanceId()] = () =>
        {
            if (view == ManualView.Read)
                return false;
            Go(ManualView.Read);
            return true;
        };
        dialog.WindowInput += HandleInput;
        dialog.VisibilityChanged += () =>
        {
            if (!dialog.Visible)
            {
                if (expanded)
                    host.Mode = previousMode;
                // A page still on its way is remembered too.
                if (!showing && manual is not null)
                    _database.Resources.SaveManualPage(profileId, game.Id, goal);
                closed = true;
                if (!rendering)
                    manual?.Dispose();
            }
        };
        if (count > 0)
            Show(_database.Resources.GetManualPage(profileId, game.Id), animate: false);
        else
        {
            foreach (var control in new Control[] { previous, next, allPages, magnify, progress })
                control.Hide();
            var problem = ui.Label(T("No se pudo abrir el manual. Revisa el archivo en Recursos.", "The manual could not be opened. Check the file in Resources."), 22, 400, ui.Dim, 32,
                wrap: true, align: HorizontalAlignment.Center);
            canvas.AddChild(problem);
            problem.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            problem.VerticalAlignment = VerticalAlignment.Center;
        }
        LinkFocus(new Control[] { allPages, magnify, close }.Where(control => control.Visible).ToArray(), vertical: false);
        LinkFocus([previous, next], vertical: false);
        foreach (var control in new Control[] { allPages, magnify, close })
            control.FocusNeighborBottom = control.GetPathTo(count > 0 ? next : close);
        foreach (var control in new Control[] { previous, next })
        {
            control.FocusNeighborTop = control.GetPathTo(allPages);
            control.FocusNeighborBottom = control.GetPathTo(control);
        }
        PrismWindowHints(dialog, hints, (confirm, back) => view == ManualView.Magnify
            ? [new(_lastInput == InputKind.Controller ? "LT|RT" : "+|−", T("Ampliar", "Magnify"), null), new(back, T("Seguir leyendo", "Keep reading"), () => Go(ManualView.Read))]
            : [new(confirm, previous.HasFocus() ? T("Anterior", "Previous") : T("Siguiente", "Next"), null), new(back, T("Volver", "Back"), dialog.Hide),
                new(_lastInput == InputKind.Controller ? PairKeys("", "") : "← →", T("Pasar página", "Turn the page"), null)]);
        Arrange();
        OpenFullScreenWindow(dialog, count > 1 ? (next.Disabled ? previous : next) : close);

        // Shows the parts of the view chosen.
        void Arrange()
        {
            bool read = view == ManualView.Read, magnified = view == ManualView.Magnify, some = count > 0;
            foreach (var wing in wings)
                wing.Visible = read;
            allPages.Visible = magnify.Visible = previous.Visible = next.Visible = number.Visible = progress.Visible = read && some;
            allPages.Visible = read && count > 1;
            previous.Visible = next.Visible = read && count > 1;
            close.Visible = read;
            resume.Visible = !read;
            middle.Visible = view != ManualView.Pages;
            sheetsRoom.Visible = view == ManualView.Pages;
            footer.Visible = view != ManualView.Pages;
            foreach (string margin in new[] { "margin_top", "margin_bottom" })
                canvasRoom.AddThemeConstantOverride(margin, ui.Pi(magnified ? 5 : 18));
            zoomBox.Visible = zoomTip.Visible = magnified;
            // The magnified page fills the room, with rounded corners.
            canvas.ClipChildren = magnified ? CanvasItem.ClipChildrenMode.AndDraw : CanvasItem.ClipChildrenMode.Disabled;
            canvas.AddThemeStyleboxOverride("panel", magnified ? ui.Box(ui.Back, 14) : new StyleBoxEmpty());
            RefreshInputHints();
        }

        void Go(ManualView to)
        {
            if (view == to || (to == ManualView.Pages && count < 2))
                return;
            view = to;
            if (to != ManualView.Magnify)
            {
                zoom = 1;
                offset = Vector2.Zero;
            }
            if (to == ManualView.Pages)
                BuildSheets();
            Arrange();
            if (to == ManualView.Read)
                (count > 1 ? next.Disabled ? previous : (Control)next : close).GrabFocus();
            else if (to == ManualView.Magnify)
                resume.GrabFocus();
            else
                sheetCards.FirstOrDefault(card => card.Start == goal).Card?.GrabFocus();
            Callable.From(LayoutPage).CallDeferred();
            Render();
        }

        void SetZoom(float value)
        {
            zoom = Mathf.Clamp(value, 1, 4);
            if (zoom < 1.01f)
                zoom = 1;
            Go(zoom > 1 ? ManualView.Magnify : ManualView.Read);
            zoomText.Text = $"{zoom * 100:0} %";
            FinishTurn();
            LayoutPage();
        }

        int Pairs() => !goalBooklet ? count : 1 + count / 2;
        int StartOf(int pair) => !goalBooklet || pair <= 0 ? Math.Max(0, pair) : pair * 2 - 1;
        int PairOf(int start) => !goalBooklet ? start : (start + 1) / 2;
        string PageName(int start) => goalBooklet && start == 0 ? T("Portada", "Cover") : FacingIndex(start) is >= 0 and var other
            ? T($"Páginas {start + 1}–{other + 1}", $"Pages {start + 1}–{other + 1}") : T($"Página {start + 1}", $"Page {start + 1}");

        // All the pages, as the reader shows them: the cover alone and then in pairs.
        void BuildSheets()
        {
            if (sheetCards.Count == 0 || sheetsBooklet != goalBooklet)
            {
                sheetsBooklet = goalBooklet;
                EmptyBox(sheetGrid);
                sheetCards.Clear();
                slots.Clear();
                for (int pair = 0; pair < Pairs(); pair++)
                {
                    int start = StartOf(pair);
                    var card = new PrismCard($"ManualSheet{pair}") { AccessibilityName = PageName(start) };
                    card.Pad(ui, 8, 8, 8, 8);
                    var stack = ui.Column(6);
                    card.Content.AddChild(stack);
                    var place = new Control { CustomMinimumSize = ui.V(270, 213), ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
                    stack.AddChild(place);
                    if (goalBooklet)
                    {
                        if (start > 0)
                            Slot(place, start, 0);
                        if (start == 0 || FacingIndex(start) >= 0)
                            Slot(place, start == 0 ? 0 : start + 1, 135);
                    }
                    else
                        Slot(place, start, 67.5f);
                    stack.AddChild(ui.Label(PageName(start), 16, 500, ui.Dim, 22, align: HorizontalAlignment.Center, name: "SheetName"));
                    card.Pressed += () =>
                    {
                        Show(start, animate: false);
                        Go(ManualView.Read);
                    };
                    sheetGrid.AddChild(card);
                    sheetCards.Add((card, start));
                }
                SetFocusRows(null, [[resume], .. sheetCards.Select(item => (Control)item.Card).Chunk(5)]);
            }
            foreach (var (card, start) in sheetCards)
            {
                bool on = start == goal;
                ui.Paint(card, on ? ui.Badge : Colors.Transparent, on ? ui.Main : Colors.Transparent, ui.Text, 14, 2, 0, 0);
                var name = (Label)card.FindChild("SheetName", true, false);
                ui.Style(name, 16, on ? 700 : 500, 22);
                name.AddThemeColorOverride("font_color", on ? ui.Text : ui.Dim);
            }
        }

        void Slot(Control place, int index, float x)
        {
            var paper = ui.Panel(new Color("#E9E2F7"), 4);
            ui.At(place, paper, x, 0, 135, 213);
            var label = ui.Label((index + 1).ToString(), 18, 700, new Color("#5B43A6"), align: HorizontalAlignment.Center);
            label.VerticalAlignment = VerticalAlignment.Center;
            paper.AddChild(label);
            var picture = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore };
            ui.At(place, picture, x, 0, 135, 213);
            slots[index] = (picture, label);
            if (small.TryGetValue(index, out var known))
                FillSlot(index, known);
        }

        void FillSlot(int index, Texture2D? texture)
        {
            if (!slots.TryGetValue(index, out var slot) || !IsInstanceValid(slot.Picture) || texture is null)
                return;
            // A page of nearly the shape of its place fills it; another one is shown whole.
            float shape = texture.GetSize().X / texture.GetSize().Y / (135f / 213);
            slot.Picture.StretchMode = shape is > 0.8f and < 1.25f ? TextureRect.StretchModeEnum.Scale : TextureRect.StretchModeEnum.KeepAspectCentered;
            slot.Picture.Texture = texture;
            slot.Number.Visible = false;
        }

        // Facing pages need a landscape canvas; a portrait or tiny one shows one page at a time.
        bool Booklet() => count > 1 && (canvas.Size.Y > 0 ? canvas.Size.X >= canvas.Size.Y * 1.1f : host.Size.X >= host.Size.Y);

        // The first page of the pair that shows a page: the cover alone, then 2–3, 4–5…
        int PairStart(int index) => !goalBooklet || index <= 0 ? Math.Max(0, index) : index % 2 == 1 ? index : index - 1;

        int Step(int direction)
        {
            if (!goalBooklet)
                return goal + direction;
            if (direction > 0)
                return goal == 0 ? 1 : goal + 2;
            return goal <= 1 ? 0 : goal - 2;
        }

        int FacingIndex(int start) => goalBooklet && start > 0 && start + 1 < count ? start + 1 : -1;

        // Where the pages go: a single page centred; a pair meets at the spine in the centre, the cover on its right.
        (Rect2? Left, Rect2? Right, Rect2? Single) Places(Texture2D? first, Texture2D? second, int start)
        {
            if (first is null || canvas.Size.X <= 0 || canvas.Size.Y <= 0)
                return (null, null, null);
            var a = first.GetSize();
            if (!booklet)
            {
                var size = a * Mathf.Min(canvas.Size.X / a.X, canvas.Size.Y / a.Y) * zoom;
                Vector2 limit = ((size - canvas.Size) / 2).Max(Vector2.Zero);
                offset = offset.Clamp(-limit, limit);
                return (null, null, new Rect2((canvas.Size - size) / 2 + offset, size));
            }
            var b = second?.GetSize() ?? a;
            float ratio = Math.Max(a.X / a.Y, b.X / b.Y);
            float height = Math.Min(canvas.Size.Y, canvas.Size.X / (2 * ratio)) * zoom;
            var spread = new Vector2(2 * ratio * height, height);
            Vector2 room = ((spread - canvas.Size) / 2).Max(Vector2.Zero);
            offset = offset.Clamp(-room, room);
            var centre = canvas.Size / 2 + offset;
            Rect2 Page(Vector2 original, bool left)
            {
                var size = new Vector2(original.X / original.Y * height, height);
                return new Rect2(new Vector2(left ? centre.X - size.X : centre.X, centre.Y - height / 2), size);
            }
            if (start == 0)
                return (null, Page(a, false), null);
            return (Page(a, true), second is null ? null : Page(b, false), null);
        }

        void LayoutPage()
        {
            var (left, right, single) = Places(page.Texture, facing.Visible ? facing.Texture : null, current);
            if (single is { } alone)
            {
                page.Position = alone.Position;
                page.Size = alone.Size;
                spine.Visible = false;
                return;
            }
            if (left is null && right is null)
                return;
            var mine = current == 0 ? right!.Value : left!.Value;
            page.Position = mine.Position;
            page.Size = mine.Size;
            if (facing.Visible && right is { } other && current > 0)
            {
                facing.Position = other.Position;
                facing.Size = other.Size;
            }
            float x = (left ?? right)!.Value.Position.X + (left is { } l ? l.Size.X : 0);
            float height = mine.Size.Y;
            spine.Visible = true;
            spine.Size = new Vector2(Math.Max(12, height * 0.06f), height);
            spine.Position = new Vector2(x - spine.Size.X / 2, mine.Position.Y);
        }

        // F11: the program takes the whole screen while the manual is open.
        void ToggleFullscreen()
        {
            expanded = !expanded;
            if (expanded)
                previousMode = host.Mode;
            host.Mode = expanded ? Window.ModeEnum.Fullscreen : previousMode;
        }

        void HandleInput(InputEvent input)
        {
            if (count == 0 || (view == ManualView.Pages && input is not InputEventKey { Pressed: true, Keycode: Key.F11 })) return;
            switch (input)
            {
                case InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder }:
                case InputEventKey { Pressed: true, Keycode: Key.Pagedown }:
                    Show(Step(1)); break;
                case InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder }:
                case InputEventKey { Pressed: true, Keycode: Key.Pageup }:
                    Show(Step(-1)); break;
                // Left and right turn the page while the arrows of the screen have the focus.
                case not null when view == ManualView.Read && (previous.HasFocus() || next.HasFocus()) && (input.IsActionPressed("ui_left") || input.IsActionPressed("ui_right")):
                    bool forward = input.IsActionPressed("ui_right");
                    if (!(forward ? next : previous).Disabled)
                        (forward ? next : previous).GrabFocus();
                    Show(Step(forward ? 1 : -1)); break;
                case InputEventKey { Pressed: true, Keycode: Key.F11 }:
                    ToggleFullscreen(); break;
                case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }:
                case InputEventJoypadMotion { Axis: JoyAxis.TriggerRight, AxisValue: > 0.5f }:
                case InputEventKey { Pressed: true, Keycode: Key.Plus or Key.Equal or Key.KpAdd }:
                    SetZoom(zoom * 1.25f); break;
                case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }:
                case InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft, AxisValue: > 0.5f }:
                case InputEventKey { Pressed: true, Keycode: Key.Minus or Key.KpSubtract }:
                    SetZoom(zoom / 1.25f); break;
                case InputEventMouseMotion { ButtonMask: MouseButtonMask.Left } drag when zoom > 1:
                    offset += drag.Relative; break;
                default:
                    if (zoom <= 1) return;
                    if (input.IsActionPressed("ui_left", true)) offset.X += 64;
                    else if (input.IsActionPressed("ui_right", true)) offset.X -= 64;
                    else if (input.IsActionPressed("ui_up", true)) offset.Y += 64;
                    else if (input.IsActionPressed("ui_down", true)) offset.Y -= 64;
                    else return;
                    break;
            }
            dialog.SetInputAsHandled();
            FinishTurn();
            LayoutPage();
        }

        // The next page to render: first the ones the reader waits for, then the following and the previous turn.
        int NextToRender()
        {
            foreach (int start in new[] { goal, Step(1), Step(-1) })
            {
                if (start < 0 || start >= count)
                    continue;
                if (!cache.ContainsKey(start))
                    return start;
                if (FacingIndex(start) is >= 0 and var other && !cache.ContainsKey(other))
                    return other;
            }
            return -1;
        }

        // While all the pages are in view, their small pictures, from the one being read onwards.
        int NextSmall()
        {
            if (view != ManualView.Pages)
                return -1;
            for (int step = 0; step < count; step++)
                if ((Math.Max(0, goal - 5) + step) % count is var index && !small.ContainsKey(index))
                    return index;
            return -1;
        }

        void Render()
        {
            if (rendering || closed || manual is null || (NextToRender() is var wanted && wanted < 0 && NextSmall() < 0))
                return;
            int index = wanted >= 0 ? wanted : NextSmall();
            bool reading = wanted >= 0;
            rendering = true;
            _ = Task.Run(() =>
            {
                Image? image = null;
                try { image = ReadManualImage(manual, index, reading ? ManualPageLimit : 320); }
                catch (Exception error) { GD.Print($"Manual page unavailable ({error.GetType().Name})."); }
                Callable.From(() => Rendered(index, image, reading)).CallDeferred();
            });
        }

        void Rendered(int index, Image? image, bool reading)
        {
            rendering = false;
            using (image)
            {
                if (closed || !IsInstanceValid(dialog))
                {
                    manual?.Dispose();
                    return;
                }
                var texture = image is null ? null : ImageTexture.CreateFromImage(image);
                if (!reading)
                {
                    small[index] = texture;
                    FillSlot(index, texture);
                    Render();
                    return;
                }
                cache[index] = texture;
            }
            // Rendered pages are kept for the last few pairs, so turning back and forth does not render again.
            recent.Add(index);
            while (recent.Count > 8)
            {
                int oldest = recent.FindIndex(page => page != goal && page != FacingIndex(goal) && page != index);
                cache.Remove(recent[oldest]);
                recent.RemoveAt(oldest);
            }
            Display();
            Render();
        }

        // Moves the reader to a page. The number and the buttons answer at once; the page follows when it is ready.
        void Show(int index, bool animate = true)
        {
            if (manual is null || count == 0)
                return;
            goalBooklet = Booklet();
            int target = PairStart(Math.Clamp(index, 0, count - 1));
            // Turning past the last pair or before the cover changes nothing.
            if (animate && target == goal)
                return;
            goal = target;
            goalAnimated = animate;
            showing = false;
            Describe();
            Display();
            Render();
        }

        void Describe()
        {
            string pages = goalBooklet && goal == 0 ? PageName(0) : T($"{PageName(goal)} de {count}", $"{PageName(goal)} of {count}");
            bool broken = cache.TryGetValue(goal, out var known) && known is null;
            number.Text = (broken ? T("No se puede mostrar. ", "It cannot be shown. ") : "") + pages;
            progress.Set(Pairs(), PairOf(goal));
            previous.Disabled = goal == 0;
            next.Disabled = Step(1) >= count;
            foreach (var arrow in new[] { previous, next })
                arrow.Modulate = new Color(1, 1, 1, arrow.Disabled ? 0.35f : 1);
        }

        void Display()
        {
            int other = FacingIndex(goal);
            if (showing || !cache.TryGetValue(goal, out var texture) || (other >= 0 && !cache.ContainsKey(other)))
                return;
            showing = true;
            bool animate = goalAnimated && page.Texture is not null && booklet == goalBooklet && goal != current;
            int before = current;
            Texture2D? beforeLeft = before == 0 ? null : page.Texture, beforeRight = before == 0 ? page.Texture : facing.Visible ? facing.Texture : null;
            var beforePlaces = Places(page.Texture, facing.Visible ? facing.Texture : null, before);
            FinishTurn();
            booklet = goalBooklet;
            current = goal;
            offset = Vector2.Zero;
            page.Texture = texture;
            facing.Texture = other >= 0 ? cache[other] : null;
            facing.Visible = facing.Texture is not null;
            LayoutPage();
            if (texture is not null)
                _database.Resources.SaveManualPage(profileId, game.Id, current);
            Describe();
            if (animate && !reduceMotion && IsInsideTree())
            {
                if (booklet)
                    TurnLeaf(current > before, beforeLeft, beforeRight, beforePlaces.Left, beforePlaces.Right);
                else
                    Slide(current > before);
            }
        }

        // One page at a time: the new page slides in a little from the side it comes from.
        void Slide(bool forward)
        {
            var home = page.Position;
            page.Position = home + new Vector2(forward ? 36 : -36, 0);
            page.Modulate = new Color(1, 1, 1, 0);
            turning = page.CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            turning.TweenProperty(page, "position", home, UniversalMotion.PageChange);
            turning.TweenProperty(page, "modulate:a", 1.0f, UniversalMotion.PageChange);
        }

        // A booklet: the page lifts from one side, folds over the spine and lands on the other. While it turns, the
        // side it lands on keeps the page it will cover.
        void TurnLeaf(bool forward, Texture2D? oldLeft, Texture2D? oldRight, Rect2? oldLeftPlace, Rect2? oldRightPlace)
        {
            var now = Places(page.Texture, facing.Visible ? facing.Texture : null, current);
            Texture2D? lifted = forward ? oldRight : oldLeft;
            Rect2? liftedPlace = forward ? oldRightPlace : oldLeftPlace;
            Texture2D? landing = forward ? (current == 0 ? null : page.Texture) : (current == 0 ? page.Texture : facing.Visible ? facing.Texture : null);
            Rect2? landingPlace = forward ? now.Left : now.Right;
            Texture2D? kept = forward ? oldLeft : oldRight;
            Rect2? keptPlace = forward ? oldLeftPlace : oldRightPlace;
            TextureRect Leaf(Texture2D texture, Rect2 place)
            {
                var leaf = Sheet("ManualLeaf");
                leaf.Texture = texture;
                leaf.Position = place.Position;
                leaf.Size = place.Size;
                canvas.AddChild(leaf);
                leaves.Add(leaf);
                return leaf;
            }
            if (kept is not null && keptPlace is { } keep)
                Leaf(kept, keep);
            canvas.MoveChild(spine, -1);
            turning = canvas.CreateTween();
            if (lifted is not null && liftedPlace is { } from)
            {
                var leaf = Leaf(lifted, from);
                // The fold is at the spine: the left edge of a right page, the right edge of a left page.
                leaf.PivotOffset = new Vector2(forward ? 0 : from.Size.X, from.Size.Y / 2);
                turning.TweenProperty(leaf, "scale:x", 0.0f, ManualTurnHalf).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
                turning.Parallel().TweenProperty(leaf, "modulate", new Color(0.72f, 0.72f, 0.72f), ManualTurnHalf);
                turning.TweenCallback(Callable.From(() => leaf.Visible = false));
            }
            if (landing is not null && landingPlace is { } to)
            {
                var leaf = Leaf(landing, to);
                leaf.PivotOffset = new Vector2(forward ? to.Size.X : 0, to.Size.Y / 2);
                leaf.Scale = new Vector2(0, 1);
                leaf.Modulate = new Color(0.72f, 0.72f, 0.72f);
                turning.TweenProperty(leaf, "scale:x", 1.0f, ManualTurnHalf).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
                turning.Parallel().TweenProperty(leaf, "modulate", Colors.White, ManualTurnHalf);
            }
            turning.TweenCallback(Callable.From(FinishTurn));
        }

        void FinishTurn()
        {
            if (turning is { } running && running.IsValid())
                running.Kill();
            turning = null;
            foreach (var leaf in leaves)
            {
                if (IsInstanceValid(leaf))
                    leaf.QueueFree();
            }
            leaves.Clear();
            page.Modulate = Colors.White;
        }
    }

    /// <summary>A manual page at reading size. Slow (a PDF page takes over 100 ms): never on the main thread.</summary>
    private static Image? ReadManualImage(GameManual manual, int index, int limit = ManualPageLimit)
    {
        if (manual.ReadPage(index) is not { } stored || DecodePresentationImage(stored) is not { } image)
            return null;
        int longest = Math.Max(image.GetWidth(), image.GetHeight());
        if (longest > limit)
            image.Resize(Math.Max(1, image.GetWidth() * limit / longest), Math.Max(1, image.GetHeight() * limit / longest),
                Image.Interpolation.Bilinear);
        return image;
    }
}
