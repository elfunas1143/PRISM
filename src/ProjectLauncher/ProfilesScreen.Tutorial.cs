using Godot;
using ProjectLauncher.Core;

/// <summary>
/// R15: interactive tutorials, one per interface, over the real interface. Each step highlights the selected element,
/// says what to do with the button or key of the device in use (it changes as soon as another device is used) and
/// waits until the user does it: moving, inspecting, the game options, the search and the universal menu (each opens
/// for real; the tutorial waits until it is closed again), and confirming at the end (which only finishes the tutorial:
/// no game starts). Back skips it. Offered on the first use of each interface and again from Settings › Interfaces.
/// Look «Foco» of the canvas approved 2026-12-24: everything but the selection goes dark and the step stands beside it,
/// between a welcome and an end with the buttons learnt.
/// </summary>
public partial class ProfilesScreen
{
    private enum TutorialStepKind { Navigate, Action, Finish }

    private enum TutorialStage { Welcome, Steps, Done }

    private sealed record TutorialStep(TutorialStepKind Kind, ShortcutAction Action, string Title);

    private sealed class TutorialRun(LauncherProfile profile, LauncherInterface type, TutorialStep[] steps, CanvasLayer overlay, PrismUi ui)
    {
        public readonly LauncherProfile Profile = profile;
        public readonly LauncherInterface Type = type;
        public readonly TutorialStep[] Steps = steps;
        public readonly CanvasLayer Overlay = overlay;
        public PrismUi Ui = ui;
        public TutorialStage Stage;
        public int Index;
        public int Moves;
        public bool Waiting;
        public ulong WaitingSince;
        public InputKind Device = (InputKind)(-1);
        /// <summary>The dark with its opening, the step beside it and, before and after the steps, the box in the middle.</summary>
        public Control Highlight = null!, Cover = null!;
        public PanelContainer Card = null!;
        public Label Counter = null!, Heading = null!, Body = null!, Key = null!;
        public HBoxContainer Dots = null!, Moved = null!;
        public Button Skip = null!, Next = null!;
        public bool OnSkip;
        public Rect2? Target;
        public float Radius;
        /// <summary>Which side of the card looks at the selection, and where along it.</summary>
        public (Godot.Side Side, float At)? Tip;
        public TutorialStep Step => Steps[Index];
    }

    private TutorialRun? _tutorial;
    /// <summary>An interface whose tutorial was asked for from Settings, shown even if it was completed.</summary>
    private LauncherInterface? _tutorialRequest;

    private void ScheduleInterfaceTutorial(LauncherProfile active, LauncherInterface type, Control browser, Control opener, string name, string instructions)
    {
        bool requested = _tutorialRequest == type;
        if (_tutorial is { } running && running.Type == type && !requested)
            return;
        if (_store.HasCompletedTutorial(active.Id, type) && !requested)
            return;
        _tutorialRequest = null;
        Callable.From(() =>
        {
            if (_interfaceBrowser == browser)
                StartTutorial(active, type, name);
        }).CallDeferred();
    }

    private void StartTutorial(LauncherProfile active, LauncherInterface type, string name)
    {
        EndTutorial(completed: false);
        TutorialStep[] steps =
        [
            new(TutorialStepKind.Navigate, ShortcutAction.Menu, T("Muévete", "Move around")),
            new(TutorialStepKind.Action, ShortcutAction.Inspect, T("Inspecciona", "Inspect")),
            new(TutorialStepKind.Action, ShortcutAction.ViewOptions, T("Opciones del juego", "Game options")),
            new(TutorialStepKind.Action, ShortcutAction.Search, T("Busca", "Search")),
            new(TutorialStepKind.Action, ShortcutAction.Universal, T("Menú universal", "Universal menu")),
            new(TutorialStepKind.Finish, ShortcutAction.Menu, T("Juega", "Play"))
        ];
        var overlay = new CanvasLayer { Name = name, Layer = 40 };
        AddChild(overlay);
        _tutorial = new TutorialRun(active, type, steps, overlay, NewPrism());
        DrawTutorial(_tutorial);
    }

    /// <summary>Builds the tutorial for its stage and the size of the window.</summary>
    private void DrawTutorial(TutorialRun run)
    {
        foreach (var child in run.Overlay.GetChildren())
        {
            run.Overlay.RemoveChild(child);
            child.QueueFree();
        }
        var ui = run.Ui = NewPrism();
        run.Device = (InputKind)(-1);
        (run.Target, run.Tip) = (null, null);
        var highlight = run.Highlight = new Control { Name = "TutorialHighlight", MouseFilter = run.Stage == TutorialStage.Steps ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop };
        run.Overlay.AddChild(highlight);
        highlight.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        highlight.Draw += () => DrawTutorialFocus(run);
        // They never take the focus from the interface: left and right choose between them and Confirm presses the chosen
        // one (2026-12-24); the mouse presses either.
        Button Answer(string name, string text, string? icon, PrismButton kind, float height, Action press)
        {
            var button = ui.Button(name, text, icon, kind, height);
            button.FocusMode = FocusModeEnum.None;
            var ring = new Panel { Name = "Ring", MouseFilter = MouseFilterEnum.Ignore, Visible = false };
            ring.AddThemeStyleboxOverride("panel", ui.Ring(14));
            button.AddChild(ring);
            ring.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            button.Pressed += () =>
            {
                if (_tutorial == run)
                    press();
            };
            return button;
        }
        run.Dots = ui.Row(run.Stage == TutorialStage.Steps ? 7 : 9, "TutorialDots");
        if (run.Stage == TutorialStage.Steps)
            Step();
        else
            Middle(run.Stage == TutorialStage.Done);
        RefreshTutorial(run);

        void Step()
        {
            var card = run.Card = new PanelContainer { Name = "TutorialCard", MouseFilter = MouseFilterEnum.Stop, Theme = ui.Theme(Theme) };
            card.AddThemeStyleboxOverride("panel", ui.Box(ui.Contrast ? ui.Back : new Color("#1B162E"), 24, 2, ui.Stroke, 28, 26));
            card.CustomMinimumSize = ui.V(600, 0);
            run.Overlay.AddChild(card);
            var column = ui.Column(0);
            card.AddChild(column);
            var line = ui.Row(12);
            column.AddChild(line);
            line.AddChild(run.Dots);
            line.AddChild(PrismUi.Spring());
            line.AddChild(run.Counter = ui.Label("", 17, 400, ui.Dim, name: "TutorialCounter"));
            column.AddChild(ui.Gap(18));
            column.AddChild(run.Heading = ui.Label("", 34, 700, line: 44, cut: true, name: "TutorialTitle"));
            column.AddChild(ui.Gap(14));
            var what = ui.Row(18);
            column.AddChild(what);
            what.AddChild(run.Key = ui.Label("", 24, 700, align: HorizontalAlignment.Center, name: "TutorialKey"));
            run.Body = ui.Label("", 21, 400, line: 31, wrap: true, name: "TutorialText");
            run.Body.VerticalAlignment = VerticalAlignment.Center;
            SetWide(run.Body);
            what.AddChild(run.Body);
            run.Moved = ui.Row(10, "TutorialMoves");
            var moved = ui.Inset(run.Moved, 0, 18, 0, 0);
            column.AddChild(moved);
            run.Moved.VisibilityChanged += () => moved.Visible = run.Moved.Visible;
            column.AddChild(ui.Gap(24));
            var buttons = ui.Row(12);
            column.AddChild(buttons);
            buttons.AddChild(run.Skip = Answer("TutorialSkip", T("Omitir tutorial", "Skip tutorial"), null, PrismButton.Plain, 54, () => EndTutorial(completed: true)));
            buttons.AddChild(PrismUi.Spring());
            buttons.AddChild(run.Next = Answer("TutorialNext", T("Siguiente", "Next"), "prism-next", PrismButton.Main, 54, () => AdvanceTutorial(run, waitForClose: false)));
        }

        void Middle(bool done)
        {
            var center = run.Cover = new CenterContainer { Name = "TutorialCover", MouseFilter = MouseFilterEnum.Ignore, Theme = ui.Theme(Theme) };
            run.Overlay.AddChild(center);
            center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            var box = ui.Panel(ui.Contrast ? ui.Back : new Color("#1B162E"), 28, 2, ui.Stroke);
            box.Name = "TutorialBox";
            box.CustomMinimumSize = ui.V(860, 0);
            center.AddChild(box);
            // Inside the border, and cut by the round corners.
            var roof = new Panel { MouseFilter = MouseFilterEnum.Ignore, ClipChildren = CanvasItem.ClipChildrenMode.AndDraw };
            roof.AddThemeStyleboxOverride("panel", ui.Box(ui.Contrast ? ui.Back : new Color("#1B162E"), 26));
            box.AddChild(ui.Inset(roof, 2, 2, 2, 2));
            ui.Pin(roof, new PrismFacets(ui, 860, 230) { CustomMinimumSize = ui.V(100, 230) }.Face(ui.PanelLight, 0, 0, 860, 0, 860, 40, 430, 214, 0, 40), 0, 0, 0, null);
            var column = ui.Column(20);
            box.AddChild(ui.Inset(column, 48, 44, 48, 38));
            var badge = new PrismHex(ui, 104, 118)
            {
                Whole = true, Fill = ui.Main, IconSize = 48, IconColor = ui.Ink, SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
                Icon = done ? "check" : run.Type switch { LauncherInterface.Shelf => "shelf", LauncherInterface.Xmb => "xmb", LauncherInterface.Panel => "panel", LauncherInterface.Wii => "wii", LauncherInterface.Spiral => "spiral", { } console when console.IsConsole() => ConsoleSlug(console), _ => "apps" }
            };
            column.AddChild(badge);
            run.Heading = ui.Label(done ? T("Ya lo tienes", "You have got it") : run.Type switch
            {
                LauncherInterface.Shelf => T("Conoce el Librero", "Meet the Shelf"),
                LauncherInterface.Xmb => T("Conoce la XMB", "Meet the XMB"),
                LauncherInterface.Panel => T("Conoce el Panel X", "Meet the Dashboard X"),
                LauncherInterface.Wii => T("Conoce Canales", "Meet Channels"),
                LauncherInterface.Spiral => T("Conoce Espiral", "Meet Spiral"),
                { } console when console.IsConsole() => T($"Conoce {InterfaceName(console)}", $"Meet {InterfaceName(console)}"),
                _ => T("Conoce la Cuadrícula", "Meet the Grid")
            }, 42, 700, line: 54, wrap: true, align: HorizontalAlignment.Center, name: "TutorialTitle");
            column.AddChild(run.Heading);
            string about = done ? T("Puedes repetirlo cuando quieras en Ajustes › Interfaces.", "You can run it again whenever you like in Settings › Interfaces.")
                : T("Seis pasos cortos, haciéndolo tú mismo.", "Six short steps, doing them yourself.")
                    + (TutorialSamples(run.Profile.Id).Count > 0 ? T(" Los juegos de ejemplo se van al terminar.", " The sample games leave at the end.") : "");
            column.AddChild(ui.Label(about, 22, 400, ui.Soft, 32, wrap: true, align: HorizontalAlignment.Center, name: "TutorialText"));
            if (done)
            {
                run.Moved = ui.Row(12, "TutorialLearnt");
                column.AddChild(run.Moved);
            }
            else
            {
                run.Dots.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
                column.AddChild(run.Dots);
            }
            column.AddChild(ui.Gap(4));
            var buttons = ui.Row(12);
            buttons.Alignment = BoxContainer.AlignmentMode.Center;
            column.AddChild(buttons);
            buttons.AddChild(run.Skip = done ? Answer("TutorialRepeat", T("Repetir", "Repeat"), "refresh", PrismButton.Plain, 60, () => StageTutorial(run, TutorialStage.Steps))
                : Answer("TutorialSkip", T("Omitir", "Skip"), null, PrismButton.Plain, 60, () => EndTutorial(completed: true)));
            buttons.AddChild(run.Next = done ? Answer("TutorialNext", T("Terminar", "Finish"), "check", PrismButton.Main, 60, () => EndTutorial(completed: true))
                : Answer("TutorialNext", T("Empezar", "Start"), "prism-next", PrismButton.Main, 60, () => StageTutorial(run, TutorialStage.Steps)));
        }
    }

    private void StageTutorial(TutorialRun run, TutorialStage stage)
    {
        (run.Stage, run.Index, run.Moves, run.OnSkip, run.Waiting) = (stage, 0, 0, false, false);
        if (stage == TutorialStage.Done)
            _store.CompleteTutorial(run.Profile.Id, run.Type);
        DrawTutorial(run);
    }

    /// <summary>The dark over the interface, open where the selection is, with a violet ring that glows around it.</summary>
    private void DrawTutorialFocus(TutorialRun run)
    {
        var (ui, canvas) = (run.Ui, run.Highlight);
        var dark = new Color(13 / 255f, 9 / 255f, 26 / 255f, ui.Contrast ? 0.88f : run.Stage == TutorialStage.Steps ? 0.74f : 0.76f);
        if (run.Stage != TutorialStage.Steps || run.Target is not { } hole)
        {
            canvas.DrawRect(new Rect2(Vector2.Zero, canvas.Size), dark);
            return;
        }
        // The dark is the border of a frame far larger than the screen: its opening keeps the round corners.
        const int far = 6000;
        int radius = (int)Math.Min(run.Radius, Math.Min(hole.Size.X, hole.Size.Y) / 2);
        var cover = new StyleBoxFlat { DrawCenter = false, BorderColor = dark, AntiAliasing = true, CornerDetail = 20 };
        cover.SetBorderWidthAll(far);
        cover.SetCornerRadiusAll(far + radius);
        canvas.DrawStyleBox(cover, hole.Grow(far));
        float pulse = ui.ReduceMotion ? 1 : 0.75f + 0.25f * Mathf.Sin(Time.GetTicksMsec() / 420f);
        // The glow, ring after ring, each fainter.
        for (int step = 6; step >= 1; step--)
        {
            var glow = new StyleBoxFlat { DrawCenter = false, BorderColor = new Color(170 / 255f, 141 / 255f, 240 / 255f, 0.11f * pulse), AntiAliasing = true };
            int width = ui.Pi(step * 5);
            glow.SetBorderWidthAll(width);
            glow.SetCornerRadiusAll(radius + width);
            canvas.DrawStyleBox(glow, hole.Grow(width));
        }
        var ring = ui.Box(Colors.Transparent, 0, 4, ui.Main);
        ring.DrawCenter = false;
        ring.SetCornerRadiusAll(radius);
        canvas.DrawStyleBox(ring, hole);
        if (run.Tip is not { } tip || !IsInstanceValid(run.Card))
            return;
        var card = new Rect2(run.Card.Position, run.Card.Size);
        float half = ui.Px(18), length = ui.Px(19);
        var (point, along) = tip.Side switch
        {
            Godot.Side.Left => (new Vector2(card.Position.X - length, tip.At), Vector2.Down),
            Godot.Side.Right => (new Vector2(card.End.X + length, tip.At), Vector2.Down),
            Godot.Side.Top => (new Vector2(tip.At, card.Position.Y - length), Vector2.Right),
            _ => (new Vector2(tip.At, card.End.Y + length), Vector2.Right)
        };
        var inward = tip.Side switch { Godot.Side.Left => Vector2.Right, Godot.Side.Right => Vector2.Left, Godot.Side.Top => Vector2.Down, _ => Vector2.Up } * (length + 1);
        canvas.DrawColoredPolygon([point, point + inward + along * half, point + inward - along * half], ui.Stroke);
    }

    /// <summary>Puts the step beside the selection, on the first side with room for it: the XMB's goes under its line.</summary>
    private void PlaceTutorial(TutorialRun run)
    {
        var ui = run.Ui;
        var screen = GetViewportRect().Size;
        var found = TutorialTarget(run.Type);
        run.Target = found?.Rect;
        run.Radius = found?.Radius ?? 0;
        run.Card.Size = Vector2.Zero;
        var size = run.Card.GetCombinedMinimumSize();
        run.Card.Size = size;
        float margin = ui.Px(24), gap = ui.Px(40), corner = ui.Px(44);
        run.Tip = null;
        if (run.Target is not { } target)
        {
            run.Card.Position = (screen - size) / 2;
            return;
        }
        var middle = target.GetCenter();
        float across = Mathf.Clamp(middle.Y - ui.Px(84), margin, Math.Max(margin, screen.Y - size.Y - margin));
        float down = Mathf.Clamp(target.Position.X + ui.Px(18), margin, Math.Max(margin, screen.X - size.X - margin));
        Godot.Side[] order = run.Type == LauncherInterface.Xmb ? [Godot.Side.Top, Godot.Side.Bottom, Godot.Side.Left, Godot.Side.Right] : [Godot.Side.Left, Godot.Side.Right, Godot.Side.Top, Godot.Side.Bottom];
        foreach (var side in order)
        {
            // The side of the card that looks at the selection.
            var place = side switch
            {
                Godot.Side.Left => new Vector2(target.End.X + gap, across),
                Godot.Side.Right => new Vector2(target.Position.X - gap - size.X, across),
                Godot.Side.Top => new Vector2(down, target.End.Y + gap),
                _ => new Vector2(down, target.Position.Y - gap - size.Y)
            };
            if (place.X < margin - 1 || place.Y < margin - 1 || place.X + size.X > screen.X - margin + 1 || place.Y + size.Y > screen.Y - margin + 1)
                continue;
            run.Card.Position = place.Round();
            bool vertical = side is Godot.Side.Left or Godot.Side.Right;
            run.Tip = (side, vertical ? Mathf.Clamp(middle.Y, place.Y + corner, place.Y + size.Y - corner)
                : Mathf.Clamp(Math.Min(middle.X, place.X + ui.Px(88)), place.X + corner, place.X + size.X - corner));
            return;
        }
        // A selection as large as the screen: the card goes at its foot.
        run.Card.Position = new Vector2(Math.Max(0, (screen.X - size.X) / 2), Math.Max(0, screen.Y - size.Y - margin));
    }

    /// <summary>
    /// The element the tutorial points at: the selected tile of the Grid, the box taken out of the Shelf, the picture and
    /// the title of the XMB, or the focused control when it is a small one.
    /// </summary>
    private (Rect2 Rect, float Radius)? TutorialTarget(LauncherInterface type)
    {
        if (_interface is { } context && context.Type == type && IsInstanceValid(context.Surface) && context.Surface.HasFocus() && context.SelectionRect?.Invoke() is { } kept
            && kept.Rect.HasArea())
            return (kept.Rect.Grow(4), kept.Radius + 4);
        if (type == LauncherInterface.Xmb && _interfaceBrowser is { } browser && IsInstanceValid(browser)
            && browser.FindChild("XmbSelectedTitle", true, false) is Label { Text.Length: > 0 } title && title.IsVisibleInTree())
        {
            float Wide(Label label) => Math.Min(label.Size.X, label.GetThemeFont("font").GetStringSize(label.Text, HorizontalAlignment.Left, -1, label.GetThemeFontSize("font_size")).X);
            var rect = title.GetGlobalRect() with { Size = new Vector2(Wide(title), title.Size.Y) };
            if (browser.FindChild("XmbSelectedPlatform", true, false) is Label { Text.Length: > 0 } under && under.IsVisibleInTree())
                rect = rect.Merge(under.GetGlobalRect() with { Size = new Vector2(Wide(under), under.Size.Y) });
            float line = title.GetGlobalRect().GetCenter().Y;
            foreach (var icon in browser.FindChildren("XmbGame*", "Button", true, false).OfType<Button>().Where(button => button.IsVisibleInTree())
                .Select(button => button.GetNodeOrNull<Control>("Icon")).OfType<Control>().Where(icon => icon.IsVisibleInTree()).Select(icon => icon.GetGlobalRect()))
                if (icon.HasArea() && icon.Position.Y <= line && icon.End.Y >= line)
                    rect = rect.Merge(icon);
            return (rect.Grow(16), 18);
        }
        if (GetViewport().GuiGetFocusOwner() is { } focus && focus.IsVisibleInTree() && focus.GetGlobalRect().Area < GetViewportRect().Area * 0.25f)
            return (focus.GetGlobalRect().Grow(8), 14);
        return null;
    }

    /// <summary>The input seen by the tutorial first. True when it is consumed (nothing else gets it).</summary>
    private bool TutorialInput(InputEvent input)
    {
        if (_tutorial is not { } run || !run.Overlay.Visible || run.Waiting)
            return false;
        if (input.IsActionPressed("ui_cancel"))
        {
            EndTutorial(completed: true);
            return true;
        }
        // Before and after the steps there is only the box in the middle: nothing reaches the interface behind.
        if (run.Stage != TutorialStage.Steps)
        {
            if (input.IsActionPressed("ui_left") || input.IsActionPressed("ui_right"))
            {
                run.OnSkip = input.IsActionPressed("ui_left");
                MarkTutorialButtons(run);
            }
            else if (input.IsActionPressed("ui_accept"))
                (run.OnSkip ? run.Skip : run.Next).EmitSignal(BaseButton.SignalName.Pressed);
            return input is InputEventKey or InputEventJoypadButton or InputEventJoypadMotion;
        }
        if (run.Step.Kind != TutorialStepKind.Navigate && (input.IsActionPressed("ui_left") || input.IsActionPressed("ui_right")))
        {
            run.OnSkip = input.IsActionPressed("ui_left");
            MarkTutorialButtons(run);
            return true;
        }
        switch (run.Step.Kind)
        {
            case TutorialStepKind.Navigate:
                if (input.IsActionPressed("ui_left") || input.IsActionPressed("ui_right") || input.IsActionPressed("ui_up") || input.IsActionPressed("ui_down"))
                {
                    if (++run.Moves >= 2)
                        AdvanceTutorial(run, waitForClose: false);
                    else
                        RefreshTutorial(run);
                    return false;
                }
                break;
            case TutorialStepKind.Action:
                if (input.IsActionPressed(LauncherInput.ActionName(run.Step.Action)))
                {
                    // The real window opens; the tutorial waits until it is closed.
                    AdvanceTutorial(run, waitForClose: true);
                    return false;
                }
                break;
            case TutorialStepKind.Finish:
                if (input.IsActionPressed("ui_accept") && !run.OnSkip)
                {
                    StageTutorial(run, TutorialStage.Done);
                    return true;
                }
                break;
        }
        // Confirming would start a game in the middle of the tutorial: it presses the chosen button instead.
        if (!input.IsActionPressed("ui_accept"))
            return false;
        if (run.OnSkip)
            EndTutorial(completed: true);
        else
            AdvanceTutorial(run, waitForClose: false);
        return true;
    }

    private void MarkTutorialButtons(TutorialRun run)
    {
        foreach (var (button, chosen) in new[] { (run.Skip, run.OnSkip), (run.Next, !run.OnSkip) })
            button.GetNode<Control>("Ring").Visible = chosen && run.Device != InputKind.Mouse;
    }

    private void AdvanceTutorial(TutorialRun run, bool waitForClose)
    {
        if (run.Index >= run.Steps.Length - 1)
        {
            StageTutorial(run, TutorialStage.Done);
            return;
        }
        run.Index++;
        run.Moves = 0;
        run.OnSkip = false;
        run.Waiting = waitForClose;
        run.WaitingSince = Time.GetTicksMsec();
        RefreshTutorial(run);
    }

    private void EndTutorial(bool completed)
    {
        if (_tutorial is not { } run)
            return;
        _tutorial = null;
        if (completed)
            _store.CompleteTutorial(run.Profile.Id, run.Type);
        if (IsInstanceValid(run.Overlay))
            run.Overlay.QueueFree();
        // The sample games leave with it, and the interface shows the library as it is.
        if (completed && RemoveTutorialSamples(run.Profile.Id))
            Callable.From(() =>
            {
                if (_interface?.Type == run.Type && _interfaceBrowser is not null && _windowLayer.Count == 0 && _menu is null)
                    ShowInterfaceAt(run.Profile, run.Type, 0);
            }).CallDeferred();
    }

    /// <summary>Every frame: hidden while a window, the menu or the inspection is in front or another view is shown.</summary>
    private void UpdateTutorial()
    {
        if (_tutorial is not { } run || !IsInstanceValid(run.Overlay))
            return;
        // The music panel and the Grid's videos cover the interface too, though they are not windows: their buttons are theirs.
        bool covered = _windowLayer.Count > 0 || _gridMusicClose is not null || HasNode("GridCinemaLayer") || _menu is not null || _inspection is not null || FrontInterface()?.Type != run.Type;
        if (run.Waiting && !covered && Time.GetTicksMsec() - run.WaitingSince > 250)
            run.Waiting = false;
        run.Overlay.Visible = !covered && !run.Waiting;
        if (!run.Overlay.Visible)
            return;
        // Another size of window: the pieces are measured again.
        if (Math.Abs(PrismUi.ScaleFor(GetViewportRect().Size) - run.Ui.K) > 0.004f)
            DrawTutorial(run);
        if (run.Device != _lastInput)
            RefreshTutorial(run);
        if (run.Stage == TutorialStage.Steps)
            PlaceTutorial(run);
        run.Highlight.QueueRedraw();
    }

    private void RefreshTutorial(TutorialRun run)
    {
        run.Device = _lastInput;
        var ui = run.Ui;
        bool pad = _lastInput == InputKind.Controller;
        bool mouse = _lastInput == InputKind.Mouse;
        var symbols = CurrentSymbols();
        string Shortcut(ShortcutAction action) => pad ? action == ShortcutAction.Universal && LauncherInput.Button(action) == JoyButton.Start && symbols != ControllerSymbols.Nintendo ? "≡"
            : LauncherInput.ButtonName(LauncherInput.Button(action), symbols) : LauncherInput.KeyName(LauncherInput.KeyOf(action));
        string confirm = pad ? LauncherInput.ButtonLabel(symbols, _controls.Confirm) : "Enter";
        MarkTutorialButtons(run);
        Clear(run.Dots);
        for (int index = 0; index < run.Steps.Length; index++)
        {
            float wide = run.Stage == TutorialStage.Steps ? 18 : 24;
            run.Dots.AddChild(new PrismHex(ui, wide, MathF.Round(wide * 1.13f)) { Whole = true, Fill = index > run.Index ? ui.Edge : ui.Main with { A = index == run.Index ? 1 : 0.75f } });
        }
        if (run.Stage == TutorialStage.Done)
        {
            Clear(run.Moved);
            foreach (var (key, text) in new[] { (Shortcut(ShortcutAction.Inspect), T("Inspeccionar", "Inspect")), (Shortcut(ShortcutAction.ViewOptions), T("Opciones", "Options")),
                (Shortcut(ShortcutAction.Universal), T("Menú", "Menu")), (confirm, T("Jugar", "Play")) })
            {
                var tile = ui.Panel(ui.Card, 16, 2, ui.EdgeLow, 12, 16);
                SetWide(tile);
                var stack = ui.Column(10);
                tile.AddChild(stack);
                var mark = ui.Label(key, 24, 700, align: HorizontalAlignment.Center);
                PaintKey(mark);
                mark.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
                stack.AddChild(mark);
                stack.AddChild(ui.Label(text, 17, 400, line: 23, cut: true, align: HorizontalAlignment.Center));
                run.Moved.AddChild(tile);
            }
            return;
        }
        if (run.Stage == TutorialStage.Welcome)
            return;
        var step = run.Step;
        run.Counter.Text = T($"Paso {run.Index + 1} de {run.Steps.Length}", $"Step {run.Index + 1} of {run.Steps.Length}");
        run.Heading.Text = step.Title;
        (run.Key.Text, run.Body.Text) = step.Kind switch
        {
            TutorialStepKind.Navigate => (pad ? T("Cruceta", "D-pad") : mouse ? T("Rueda", "Wheel") : "← ↑ ↓ →", run.Type switch
            {
                LauncherInterface.Shelf => T("Recorre los estantes y sus cajas. Prueba a moverte dos veces.", "Go along the shelves and their boxes. Try moving twice."),
                LauncherInterface.Panel => T("Cada círculo es un juego y cada grupo, una plataforma. Prueba a moverte dos veces.", "Each circle is a game and each group a platform. Try moving twice."),
                LauncherInterface.Wii => T("Cada cuadro es un canal: los cuatro primeros son de PRISM y los demás, tus juegos. Prueba a moverte dos veces.", "Each square is a channel: the first four are PRISM's and the rest are your games. Try moving twice."),
                LauncherInterface.Spiral => T("Tus juegos, con el disco del elegido girando al lado. Prueba a moverte dos veces.", "Your games, with the disc of the chosen one spinning beside them. Try moving twice."),
                { } console when console.IsConsole() => T("Tus juegos, como los enseñaba la consola. Prueba a moverte dos veces.", "Your games, as the console showed them. Try moving twice."),
                LauncherInterface.Xmb => T("Recorre las categorías y lo que tienen. Prueba a moverte dos veces.", "Go along the categories and what they hold. Try moving twice."),
                _ => T("Recorre los juegos. Prueba a moverte dos veces.", "Go along the games. Try moving twice.")
            }),
            TutorialStepKind.Finish when run.Type == LauncherInterface.Panel => (confirm, T("Abre el juego seleccionado, con JUGAR el primero. Púlsalo para terminar: ahora no se abrirá ninguno.", "Opens the selected game, with PLAY first. Press it to finish: none will open now.")),
            TutorialStepKind.Finish when run.Type == LauncherInterface.Wii => (confirm, T("Abre el canal del juego, con Comenzar listo para pulsar. Púlsalo para terminar: ahora no se abrirá ninguno.", "Opens the channel of the game, with Start ready to press. Press it to finish: none will open now.")),
            TutorialStepKind.Finish when run.Type == LauncherInterface.Bubbles => (confirm, T("Abre la ventana del juego, con Iniciar listo para pulsar. Púlsalo para terminar: ahora no se abrirá ninguno.", "Opens the window of the game, with Start ready to press. Press it to finish: none will open now.")),
            TutorialStepKind.Finish => (confirm, T("Inicia el juego seleccionado. Púlsalo para terminar: ahora no se abrirá ninguno.", "Starts the selected game. Press it to finish: none will open now.")),
            _ => (Shortcut(step.Action), step.Action switch
            {
                ShortcutAction.Inspect => run.Type == LauncherInterface.Shelf ? T("Saca la caja del estante y mírala por todos los lados.", "Take the box off the shelf and look at it from every side.")
                    : T("Toma la caja del juego y mírala por todos los lados.", "Take the box of the game and look at it from every side."),
                ShortcutAction.ViewOptions => T("La ficha, los vídeos, la música y los ajustes del juego.", "The details, the videos, the music and the settings of the game."),
                ShortcutAction.Search => T("Encuentra juegos, música y aplicaciones desde aquí.", "Find games, music and applications from here."),
                _ => T("Perfil, ajustes, descargas y energía, desde cualquier sitio.", "Profile, settings, downloads and power, from anywhere.")
            })
        };
        PaintKey(run.Key);
        if (mouse)
            run.Body.Text += T(" Con el ratón, pulsa «Siguiente».", " With the mouse, press \"Next\".");
        Clear(run.Moved);
        run.Moved.Visible = step.Kind == TutorialStepKind.Navigate;
        run.Moved.GetParent<Control>().Visible = run.Moved.Visible;
        if (run.Moved.Visible)
            for (int index = 0; index < 2; index++)
            {
                var chip = ui.Panel(ui.PanelMid, 12, 0, null, 16);
                chip.CustomMinimumSize = new Vector2(0, ui.Ph(44));
                var row = ui.Row(10);
                chip.AddChild(row);
                if (run.Moves > index)
                    row.AddChild(ui.Icon("check", 20, ui.Contrast ? ui.Main : new Color("#8BE0B0")));
                row.AddChild(ui.Label(index == 0 ? T("Un movimiento", "One move") : T("Uno más", "One more"), 18));
                run.Moved.AddChild(chip);
            }

        // The buttons of the face are discs of their colour; every other button and the keys, an outline.
        void PaintKey(Label key)
        {
            var tint = ButtonTint(key.Text);
            bool face = tint != Colors.White;
            float side = ui.Ph(58);
            var shape = ui.Box(face ? tint : Colors.Transparent, face ? 0 : 14, face ? 0 : 2, ui.Text, face ? 0 : 16);
            if (face)
                shape.SetCornerRadiusAll((int)(side / 2));
            ui.Style(key, face ? 28 : 24, 700);
            key.AddThemeColorOverride("font_color", face ? new Color("#13111E") : ui.Text);
            key.AddThemeStyleboxOverride("normal", shape);
            key.CustomMinimumSize = new Vector2(side, side);
            key.VerticalAlignment = VerticalAlignment.Center;
            key.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        }

        static void Clear(Node host)
        {
            foreach (var child in host.GetChildren())
            {
                host.RemoveChild(child);
                child.QueueFree();
            }
        }
    }
}
