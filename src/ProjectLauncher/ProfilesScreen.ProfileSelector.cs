using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The profile selector of every start after the first, even with one profile (R2, P-PLAN-06). Its look is «Prisma»
/// (canvas approved 2026-12-23): the background goes on with the emblem of the start, the profile chosen stands large
/// in the centre inside the frame of the emblem, and the others slide at its sides. It has no administrative options
/// (they are in the universal menu, under User and settings, where the avatar is changed too).
/// </summary>
public partial class ProfilesScreen
{
    private sealed record SelectorCard(PrismCard Button, PrismHex Hex, Label Name);

    private void ShowProfileSelector()
    {
        var profiles = _store.ListProfiles();
        if (profiles.Count == 0)
        {
            ShowEditor();
            return;
        }
        EndTutorial(completed: false);
        var active = _store.GetActiveProfile() ?? profiles[0];
        _language = active.Settings.Language;
        ApplyAppearance(active.Settings.Display);
        var (ui, board) = BeginPrism("ProfileSelector", null, hintSize: 19, hintBottom: 58);
        _screenHints = () =>
        {
            bool controller = _lastInput == InputKind.Controller;
            return [new("←|→", T("Elegir", "Choose"), null),
                new(controller ? LauncherInput.ButtonLabel(CurrentSymbols(), _controls.Confirm) : "Enter", T("Confirmar", "Confirm"), null)];
        };

        // The faces of the prism meet behind the profile chosen; its edges leave from the corners of the hexagon.
        var facets = new PrismFacets(ui, 1680, 1050);
        if (!ui.Contrast)
            facets.Face(new Color("#211B38"), 840, 560, 0, 75, 0, 0, 1680, 0, 1680, 75)
                .Face(new Color("#191528"), 840, 560, 0, 75, 0, 1050, 840, 1050)
                .Face(new Color("#13111E"), 840, 560, 1680, 75, 1680, 1050, 840, 1050)
                .Edge(ui.Stroke, 3, 0, 75, 840, 560, 1680, 75).Edge(ui.Stroke, 3, 840, 850, 840, 1050);
        board.AddChild(facets);
        facets.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var brand = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        brand.AddChild(ui.Brand());
        ui.Pin(board, brand, 0, 52, 0, null);
        ui.Pin(board, ui.Label(DateTime.Now.ToString("t", PlayCulture()), 26, 500, ui.Faint, 40, name: "ProfileSelectorClock"), null, 52, 72, null);
        ui.Pin(board, ui.Label(T("¿Quién va a jugar?", "Who's playing?"), 50, 700, line: 64, align: HorizontalAlignment.Center, name: "ProfileSelectorTitle"), 0, 146, 0, null);

        var strip = new Control { Name = "ProfileCards", MouseFilter = MouseFilterEnum.Ignore };
        board.AddChild(strip);
        strip.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var cards = new List<SelectorCard>();
        int chosen = 0;
        foreach (var profile in profiles)
        {
            var card = AddSelectorCard(ui, strip, $"ProfileCard{profile.Id}", profile.Name);
            FillAvatar(ui, card.Hex, SavedAvatar(profile.Id), profile.Name, 320);
            card.Button.Pressed += () =>
            {
                if (profile.Id != (_store.GetActiveProfile()?.Id ?? 0))
                {
                    ActivateProfile(profile.Id);
                    return;
                }
                _introDue = true;
                ShowStartupInterface(_store.GetActiveProfile() ?? profile);
            };
            if (profile.Id == active.Id)
                chosen = cards.Count;
            cards.Add(card);
        }
        var add = AddSelectorCard(ui, strip, "ProfileSelectorNew", T("Nuevo perfil", "New profile"));
        (add.Hex.Icon, add.Hex.Fill) = ("user-add", ui.Contrast ? ui.Muted : new Color("#2A2342"));
        add.Hex.IconShare = 0.38f;
        // A new profile asks only for its own data; the general setup of the launcher is kept.
        add.Button.Pressed += () => ShowEditor(back: ShowProfileSelector);
        cards.Add(add);

        var exit = ui.Button("ProfileSelectorExit", T("Salir", "Exit"), "prism-exit", height: 52, padLeft: 18, padRight: 22, radius: 12);
        ui.Pin(board, exit, 72, null, null, 48);
        exit.Pressed += () => ShowConfirm("ProfileSelectorExitConfirm", T("¿Cerrar PRISM?", "Close PRISM?"),
            T("El launcher se cerrará y volverá el escritorio.", "The launcher closes and the desktop comes back."), T("Cerrar", "Close"),
            () => RunPower(PowerAction.CloseLauncher), exit, destructive: false, icon: "power");

        Tween? moving = null;
        void Place(bool animate)
        {
            moving?.Kill();
            moving = null;
            animate &= !_display.ReduceMotion && strip.IsVisibleInTree();
            if (animate)
                moving = strip.CreateTween().SetParallel().SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
            float middle = board.Size.X / 2, line = board.Size.Y * 560 / 1050;
            for (int index = 0; index < cards.Count; index++)
            {
                var (button, hex, name) = cards[index];
                int away = index - chosen;
                bool on = away == 0;
                var size = on ? ui.V(280, 320) : ui.V(182, 208);
                float x = middle + ui.Px(on ? 0 : Math.Sign(away) * (274 + (Math.Abs(away) - 1) * 226));
                ui.Style(name, on ? 38 : 22, on ? 700 : 500, on ? 49.4f : 28.6f);
                name.AddThemeColorOverride("font_color", on ? ui.Text : ui.Faint);
                hex.Frame = on ? 18 : 8;
                hex.FrameColor = on ? null : ui.Contrast ? ui.Edge : new Color("#5D4C92");
                hex.LetterSize = on ? 120 : 78;
                button.ZIndex = on ? 2 : 1;
                float width = ui.Px(on ? 360 : 220);
                void Move(Control control, string property, Vector2 value)
                {
                    if (moving is not null)
                        moving.TweenProperty(control, property, value, 0.22);
                    else
                        control.Set(property, value);
                }
                Move(button, "position", new Vector2(x - width / 2, line - size.Y / 2));
                Move(button, "size", new Vector2(width, size.Y + ui.Px(on ? 22 : 14) + name.GetCombinedMinimumSize().Y));
                Move(hex, "position", new Vector2((width - size.X) / 2, 0));
                Move(hex, "size", size);
                Move(name, "position", new Vector2(0, size.Y + ui.Px(on ? 22 : 14)));
                name.Size = new Vector2(width, name.GetCombinedMinimumSize().Y);
                hex.QueueRedraw();
            }
        }
        void Choose(int index)
        {
            if (index == chosen)
                return;
            chosen = index;
            exit.FocusNeighborTop = exit.GetPathTo(cards[chosen].Button);
            Place(animate: true);
        }
        for (int index = 0; index < cards.Count; index++)
        {
            int at = index;
            var button = cards[index].Button;
            button.FocusEntered += () => Choose(at);
            // The first click on a profile at a side brings it to the centre; on the one in the centre it enters.
            button.GuiInput += input =>
            {
                if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } && at != chosen)
                {
                    button.AcceptEvent();
                    button.GrabFocus();
                }
            };
            button.FocusNeighborBottom = button.GetPathTo(exit);
            button.FocusNeighborTop = button.GetPathTo(button);
        }
        LinkFocus([.. cards.Select(card => card.Button)], vertical: false, around: true);
        exit.FocusNeighborTop = exit.GetPathTo(cards[chosen].Button);
        exit.FocusNeighborLeft = exit.FocusNeighborRight = exit.FocusNeighborBottom = exit.GetPathTo(exit);
        board.Resized += () => Place(animate: false);
        Place(animate: false);
        RefreshInputHints();
        cards[chosen].Button.GrabFocus();
    }

    private static string Initial(string name) => string.IsNullOrWhiteSpace(name) ? "?" : name.Trim()[..1].ToUpperInvariant();

    private static SelectorCard AddSelectorCard(PrismUi ui, Control strip, string name, string text)
    {
        var button = new PrismCard(name) { AccessibilityName = text };
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" })
            button.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        strip.AddChild(button);
        var hex = new PrismHex(ui, 0, 0) { Name = "Avatar" };
        button.AddChild(hex);
        var label = ui.Label(text, 22, 500, align: HorizontalAlignment.Center, cut: true, name: "ProfileName");
        button.AddChild(label);
        return new SelectorCard(button, hex, label);
    }

    private ProfileAvatar SavedAvatar(long profileId)
    {
        try { return _store.GetAvatar(profileId); }
        catch (Exception error) when (error is KeyNotFoundException or Microsoft.Data.Sqlite.SqliteException)
        {
            return ProfileAvatar.Initial;
        }
    }

    /// <summary>A calm colour per name, so each profile is recognised at a glance.</summary>
    private static Color AvatarColor(string name)
    {
        uint hash = 2166136261;
        foreach (char letter in name)
            hash = (hash ^ letter) * 16777619;
        return Color.FromHsv(hash % 360 / 360f, 0.45f, 0.62f);
    }
}
