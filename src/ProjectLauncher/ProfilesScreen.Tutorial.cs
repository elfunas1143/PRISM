using Godot;
using ProjectLauncher.Core;

/// <summary>
/// R15: interactive tutorials, one per interface, over the real interface. Each step highlights the selected element,
/// says what to do with the button or key of the device in use (it changes as soon as another device is used) and
/// waits until the user does it: moving, inspecting, the game options, the search and the universal menu (each opens
/// for real; the tutorial waits until it is closed again), and confirming at the end (which only finishes the tutorial:
/// no game starts). Back skips it. Offered on the first use of each interface and again from Settings › Interfaces.
/// </summary>
public partial class ProfilesScreen
{
    private enum TutorialStepKind { Navigate, Action, Finish }

    private sealed record TutorialStep(TutorialStepKind Kind, ShortcutAction Action, string Title);

    private sealed class TutorialRun(LauncherProfile profile, LauncherInterface type, TutorialStep[] steps, CanvasLayer overlay)
    {
        public readonly LauncherProfile Profile = profile;
        public readonly LauncherInterface Type = type;
        public readonly TutorialStep[] Steps = steps;
        public readonly CanvasLayer Overlay = overlay;
        public int Index;
        public int Moves;
        public bool Waiting;
        public ulong WaitingSince;
        public InputKind Device = (InputKind)(-1);
        public Control Highlight = null!;
        public PanelContainer Card = null!;
        public Label Counter = null!, Heading = null!, Body = null!, Key = null!;
        public Button Skip = null!, Next = null!;
        public bool OnSkip;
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
        var run = _tutorial = new TutorialRun(active, type, steps, overlay);
        int font = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);

        // The highlight: a soft pulsing ring around the selected element of the interface.
        var highlight = run.Highlight = new Control { Name = "TutorialHighlight", MouseFilter = Control.MouseFilterEnum.Ignore };
        highlight.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        overlay.AddChild(highlight);
        highlight.Draw += () =>
        {
            if (TutorialTarget() is not { } target)
                return;
            var rect = target.Grow(Px(8));
            float pulse = _display.ReduceMotion ? 1 : 0.65f + 0.35f * Mathf.Sin(Time.GetTicksMsec() / 260f);
            var ring = new StyleBoxFlat { DrawCenter = false, BorderColor = new Color(1, 0.86f, 0.35f, pulse), AntiAliasing = true };
            ring.SetBorderWidthAll(Px(4));
            ring.SetCornerRadiusAll(Px(14));
            highlight.DrawStyleBox(ring, rect);
        };

        // The card with the step: its number, what to do and the button or key of the device in use.
        var card = run.Card = new PanelContainer { Name = "TutorialCard", MouseFilter = Control.MouseFilterEnum.Stop };
        var panel = new StyleBoxFlat { BgColor = new Color(0.06f, 0.08f, 0.12f, 0.95f), BorderColor = new Color(1, 0.86f, 0.35f, 0.8f), ShadowColor = new Color(0, 0, 0, 0.5f), ShadowSize = Px(18) };
        panel.SetBorderWidthAll(2);
        panel.SetCornerRadiusAll(Px(18));
        panel.SetContentMarginAll(Px(20));
        card.AddThemeStyleboxOverride("panel", panel);
        card.Theme = LauncherStyles.UniversalTheme(Theme!, _display.HighContrast);
        card.AnchorLeft = 0.5f;
        card.AnchorRight = 0.5f;
        card.AnchorTop = 1;
        card.AnchorBottom = 1;
        card.OffsetLeft = -Px(330);
        card.OffsetRight = Px(330);
        card.OffsetTop = -Px(250);
        card.OffsetBottom = -Px(70);
        card.GrowVertical = Control.GrowDirection.Begin;
        overlay.AddChild(card);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", Px(8));
        card.AddChild(column);
        run.Counter = new Label { Name = "TutorialCounter", ThemeTypeVariation = "UniversalCaption" };
        column.AddChild(run.Counter);
        run.Heading = new Label { Name = "TutorialTitle", ThemeTypeVariation = "UniversalHeader" };
        run.Heading.AddThemeFontSizeOverride("font_size", Px(24));
        column.AddChild(run.Heading);
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", Px(12));
        column.AddChild(line);
        run.Key = new Label { Name = "TutorialKey", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, CustomMinimumSize = new Vector2(Px(64), Px(40)) };
        var pill = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.92f) };
        pill.SetCornerRadiusAll(Px(20));
        pill.SetContentMarginAll(Px(6));
        run.Key.AddThemeStyleboxOverride("normal", pill);
        run.Key.AddThemeColorOverride("font_color", new Color("#10131a"));
        run.Key.AddThemeFontSizeOverride("font_size", Px(18));
        line.AddChild(run.Key);
        run.Body = new Label { Name = "TutorialText", AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center };
        run.Body.AddThemeFontSizeOverride("font_size", Px(18));
        line.AddChild(run.Body);
        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        buttons.AddThemeConstantOverride("separation", Px(10));
        column.AddChild(buttons);
        // They never take the focus from the interface: once it has been moved through, left and right choose between them
        // and Confirm presses the chosen one (2026-12-24); the mouse presses either.
        var skip = run.Skip = new Button { Name = "TutorialSkip", Text = T("Omitir tutorial", "Skip tutorial"), FocusMode = Control.FocusModeEnum.None };
        skip.Pressed += () => EndTutorial(completed: true);
        buttons.AddChild(skip);
        var next = run.Next = new Button { Name = "TutorialNext", Text = T("Siguiente", "Next"), FocusMode = Control.FocusModeEnum.None };
        next.Pressed += () =>
        {
            if (_tutorial == run)
                AdvanceTutorial(run, waitForClose: false);
        };
        buttons.AddChild(next);
        RefreshTutorial(run);
    }

    /// <summary>
    /// The element the tutorial points at: the selected tile of the Grid, the title of the selected item of the Shelf and
    /// the XMB (their selection is in a 3D scene), or the focused control when it is a small one.
    /// </summary>
    private Rect2? TutorialTarget()
    {
        var focus = GetViewport().GuiGetFocusOwner();
        if (focus is GridSurface grid && grid.SelectedScreenRect() is { } tile)
            return tile;
        if (_interfaceBrowser is { } browser && IsInstanceValid(browser)
            && (browser.FindChild("ShelfSelectedTitle", true, false) ?? browser.FindChild("XmbSelectedTitle", true, false)) is Label { } title
            && title.IsVisibleInTree() && title.Text.Length > 0)
            return title.GetGlobalRect();
        if (focus is not null && focus.IsVisibleInTree() && focus.GetGlobalRect().Area < GetViewportRect().Area * 0.25f)
            return focus.GetGlobalRect();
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
                if (input.IsActionPressed("ui_accept"))
                {
                    EndTutorial(completed: true);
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
        {
            button.RemoveThemeStyleboxOverride("normal");
            if (!chosen || run.Device == InputKind.Mouse)
                continue;
            var face = button.GetThemeStylebox("normal") is StyleBoxFlat flat ? (StyleBoxFlat)flat.Duplicate() : new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.12f) };
            face.BorderColor = new Color(1, 0.86f, 0.35f);
            face.SetBorderWidthAll(3);
            button.AddThemeStyleboxOverride("normal", face);
        }
    }

    private void AdvanceTutorial(TutorialRun run, bool waitForClose)
    {
        if (run.Index >= run.Steps.Length - 1)
        {
            EndTutorial(completed: true);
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
        if (run.Device != _lastInput)
            RefreshTutorial(run);
        run.Highlight.QueueRedraw();
    }

    private void RefreshTutorial(TutorialRun run)
    {
        run.Device = _lastInput;
        var step = run.Step;
        bool pad = _lastInput == InputKind.Controller;
        bool mouse = _lastInput == InputKind.Mouse;
        var symbols = CurrentSymbols();
        string Shortcut(ShortcutAction action) => pad ? LauncherInput.ButtonName(LauncherInput.Button(action), symbols) : LauncherInput.KeyName(LauncherInput.KeyOf(action));
        string confirm = pad ? LauncherInput.ButtonLabel(symbols, _controls.Confirm) : "Enter";
        string back = pad ? LauncherInput.ButtonLabel(symbols, _controls.Back) : "Esc";
        run.Counter.Text = T($"Tutorial de {InterfaceName(run.Type)} · paso {run.Index + 1} de {run.Steps.Length} · {back}: omitir",
            $"{InterfaceName(run.Type)} tutorial · step {run.Index + 1} of {run.Steps.Length} · {back}: skip");
        run.Heading.Text = step.Title;
        run.Next.Text = step.Kind == TutorialStepKind.Finish ? T("Terminar", "Finish") : T("Siguiente", "Next");
        MarkTutorialButtons(run);
        string where = run.Type switch
        {
            LauncherInterface.Shelf => T("los estantes y sus cajas", "the shelves and their boxes"),
            LauncherInterface.Xmb => T("las categorías y sus elementos", "the categories and their items"),
            _ => T("los juegos", "the games")
        };
        (run.Key.Text, run.Body.Text) = step.Kind switch
        {
            TutorialStepKind.Navigate => (pad ? T("Cruceta", "D-pad") : mouse ? T("Rueda", "Wheel") : T("Flechas", "Arrows"),
                T($"Recorre {where}: muévete dos veces.", $"Browse {where}: move twice.")),
            TutorialStepKind.Finish => (confirm, T($"{confirm} inicia el juego seleccionado. Púlsalo ahora para terminar el tutorial (no se abrirá ningún juego).",
                $"{confirm} starts the selected game. Press it now to finish the tutorial (no game will start).")),
            _ => (Shortcut(step.Action), step.Action switch
            {
                ShortcutAction.Inspect => T($"Inspecciona la caja del juego en 3D. Después ciérrala con {back}.", $"Inspect the game's box in 3D. Then close it with {back}."),
                ShortcutAction.ViewOptions => T($"Abre las opciones del juego: ficha, recursos y ajustes. Ciérralas con {back}.",
                    $"Open the game options: details, resources and settings. Close them with {back}."),
                ShortcutAction.Search => T($"Abre el buscador de juegos, música y aplicaciones. Ciérralo con {back}.",
                    $"Open the search for games, music and applications. Close it with {back}."),
                _ => T($"Abre el menú universal: biblioteca, música, ajustes y cambio de interfaz. Ciérralo con {back}.",
                    $"Open the universal menu: library, music, settings and switching interface. Close it with {back}.")
            })
        };
        if (mouse)
            run.Body.Text += T(" Con el ratón, pulsa «Siguiente».", " With the mouse, press \"Next\".");
    }
}
