using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The root page of the universal menu, redesigned from the mockup the user approved (2026-12-18): the profile on top
/// (its photo opens User and settings, «Cambiar de usuario» beside it), the quick settings (UniversalMenuQuick.cs), the music that
/// plays with its controls, the sections in groups, and Desktop and Exit and power fixed at the bottom.
/// </summary>
public partial class ProfilesScreen
{
    private int MenuPx(float value) => (int)Math.Round(value * Math.Max(16, Theme?.DefaultFontSize ?? 16) / 16f);

    /// <summary>The look of the menu being built: the interface's own, or null for the universal one.</summary>
    private EditSkin? _menuSkin;
    private bool _menuGrid => _menuSkin is EditSkin.Grid or EditSkin.Wii or EditSkin.Spiral or EditSkin.Console;

    /// <summary>A pill of the menu (Cambiar de usuario, Escritorio, Salir): in the Grid, white with dark text.</summary>
    private Button MenuPill(string name, string label, string icon)
    {
        var button = LibraryPill(name, label, icon);
        if (_menuSkin is null)
            return button;
        int pad = MenuPx(9);
        if (!_menuGrid)
        {
            bool shelf = _menuSkin == EditSkin.Shelf;
            StyleBox Face(float fill, float edge)
            {
                if (shelf)
                    return EditKit.Box(new Color(1, 0.9f, 0.75f, fill), 7, 1, new Color(EditKit.ShelfBrass, edge), pad);
                var line = EditKit.XmbLine(fill);
                line.ContentMarginLeft = line.ContentMarginRight = pad * 1.5f;
                line.ContentMarginTop = line.ContentMarginBottom = pad;
                return line;
            }
            button.AddThemeStyleboxOverride("normal", Face(0.05f, 0.5f));
            button.AddThemeStyleboxOverride("hover", Face(0.1f, 0.8f));
            button.AddThemeStyleboxOverride("pressed", Face(0.18f, 1));
            button.AddThemeStyleboxOverride("hover_pressed", Face(0.18f, 1));
            button.AddThemeStyleboxOverride("focus", shelf ? EditKit.Box(new Color(EditKit.ShelfAmber, 0.17f), 7, 2, EditKit.ShelfAmber, pad) : EditKit.XmbLight(pad));
            foreach (string state in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color", "font_hover_pressed_color" })
                button.AddThemeColorOverride(state, shelf ? EditKit.ShelfCream : Colors.White);
            foreach (string state in new[] { "icon_normal_color", "icon_hover_color", "icon_focus_color", "icon_pressed_color", "icon_hover_pressed_color" })
                button.AddThemeColorOverride(state, shelf ? EditKit.ShelfAmber : Colors.White);
            button.AddThemeFontOverride("font", shelf ? EditKit.ShelfSerif : XmbKit.Regular);
            return button;
        }
        button.AddThemeStyleboxOverride("normal", GridKit.Box(GridKit.Card, MenuPx(999), 1, GridKit.Line, pad, 2));
        button.AddThemeStyleboxOverride("hover", GridKit.Box(GridKit.Hover, MenuPx(999), 1, GridKit.Line, pad, 2));
        button.AddThemeStyleboxOverride("pressed", GridKit.Box(GridKit.Pressed, MenuPx(999), 1, GridKit.Glow, pad, 2));
        button.AddThemeStyleboxOverride("hover_pressed", GridKit.Box(GridKit.Pressed, MenuPx(999), 1, GridKit.Glow, pad, 2));
        button.AddThemeStyleboxOverride("focus", GridKit.Focus(MenuPx(999), pad));
        foreach (string state in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color", "font_hover_pressed_color" })
            button.AddThemeColorOverride(state, GridKit.Ink);
        foreach (string state in new[] { "icon_normal_color", "icon_hover_color", "icon_focus_color", "icon_pressed_color", "icon_hover_pressed_color" })
            button.AddThemeColorOverride(state, GridKit.IconTint(icon));
        button.AddThemeFontOverride("font", GridFont(800));
        return button;
    }

    /// <summary>The controls above the sections, added to the top of the list; returns them as rows of the focus route.</summary>
    private List<List<Control>> BuildMenuHome(UniversalMenu menu, MenuPage page)
    {
        var profile = menu.Profile;
        var lines = new List<List<Control>>();
        var style = LauncherStyles.For(StyleScope.Universal, _display.HighContrast);
        void Wire(Control control, MenuEntry entry)
        {
            if (control is BaseButton button)
                button.Pressed += () => RunMenuEntry(menu, page, entry, control);
        }

        bool wii = _menuSkin == EditSkin.Wii;
        // ---- The profile: photo, name and «Cambiar de usuario» ----
        var top = new HBoxContainer { Name = "UniversalMenuProfileLine" };
        top.AddThemeConstantOverride("separation", MenuPx(10));
        menu.Rows.AddChild(top);
        var user = MenuTile("UniversalUser", T("Usuario y configuración", "User and settings"), flat: true);
        user.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        user.CustomMinimumSize = new Vector2(0, MenuPx(84));
        top.AddChild(user);
        var userLine = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        userLine.AddThemeConstantOverride("separation", MenuPx(14));
        MenuTileContent(user).AddChild(userLine);
        userLine.AddChild(MenuAvatar(profile, MenuPx(64)));
        var names = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        names.AddThemeConstantOverride("separation", 0);
        userLine.AddChild(names);
        var name = new Label
        {
            Name = "UniversalMenuProfileName", Text = profile.Name, ThemeTypeVariation = "UniversalHeader", ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = Control.MouseFilterEnum.Ignore
        };
        name.AddThemeFontSizeOverride("font_size", MenuPx(24));
        if (wii)
            name.AddThemeColorOverride("font_color", Colors.White);
        names.AddChild(name);
        var type = MenuInterface();
        names.AddChild(new Label
        {
            Name = "UniversalMenuProfileCaption", ThemeTypeVariation = "UniversalCaption", MouseFilter = Control.MouseFilterEnum.Ignore, ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            Text = T("Usuario y configuración", "User and settings") + (type is { } shown ? " · " + InterfaceName(shown) : "")
        });
        // White words on the grey of the HOME menu.
        if (wii)
            names.GetChild<Label>(1).AddThemeColorOverride("font_color", new Color("e1e4e8"));
        Wire(user, new MenuEntry("UniversalUser", "settings", T("Usuario y configuración", "User and settings"), MenuStep.Screen, _ => OpenSettingsFromMenu(profile)));
        var swap = MenuPill("UniversalSwitchUser", T("Cambiar de usuario", "Switch user"), "user");
        swap.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        // In the list the selection glides behind it, as behind every option.
        if (!_menuGrid)
            swap.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        top.AddChild(swap);
        Wire(swap, Sub("UniversalSwitchUser", "user", T("Cambiar de usuario", "Switch user"), "profiles"));
        lines.Add([user, swap]);

        BuildMenuQuick(menu, page, lines);

        // ---- What plays, with its controls ----
        if (_music.Track is { } track)
        {
            var card = new PanelContainer { Name = "UniversalMenuNowPlaying" };
            var tint = _display.HighContrast ? new Color(1, 1, 1, 0.06f) : style.Accent with { A = 0.16f };
            card.AddThemeStyleboxOverride("panel", _menuSkin switch
            {
                EditSkin.Shelf => MusicBox(new Color(EditKit.ShelfAmber, 0.1f), 7, new Color(EditKit.ShelfBrass, 0.45f), 1, MenuPx(6)),
                EditSkin.Panel => MusicBox(new Color(EditKit.PanelLime, 0.07f), 2, new Color(EditKit.PanelLime, 0.4f), 1, MenuPx(6)),
                EditSkin.Xmb => MusicBox(new Color(1, 1, 1, 0.05f), 0, new Color(1, 1, 1, 0.12f), 0, MenuPx(6)),
                EditSkin.Wii => MusicBox(GridKit.Card, MenuPx(18), GridKit.Glow, 2, MenuPx(6)),
                EditSkin.Grid or EditSkin.Spiral or EditSkin.Console when GridKit.Palette.Own => MusicBox(new Color(GridKit.Accent, 0.14f), MenuPx(14), GridKit.Line, 1, MenuPx(6)),
                _ => MusicBox(tint, MenuPx(14), new Color(1, 1, 1, 0.07f), 1, MenuPx(6))
            });
            menu.Rows.AddChild(card);
            var line = new HBoxContainer();
            line.AddThemeConstantOverride("separation", MenuPx(6));
            card.AddChild(line);
            var open = MenuTile("UniversalMusicNow", T($"Ahora suena: {track.Title}", $"Now playing: {track.Title}"), flat: true);
            open.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            open.CustomMinimumSize = new Vector2(0, MenuPx(60));
            line.AddChild(open);
            var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", MenuPx(12));
            MenuTileContent(open, MenuPx(6)).AddChild(row);
            var cover = new TextureRect
            {
                Name = "UniversalMusicCover", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                Material = RoundedCorners(0.14f), MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(MenuPx(48), MenuPx(48)),
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                Texture = (_music.Album is { } album && (album.Cover ?? album.Cd) is { } media ? LoadGridMedia(media, reduceMotion: true)?.Frames[0] : null)
                    ?? UniversalIcons.Get("music", MenuPx(48))
            };
            row.AddChild(cover);
            var texts = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
            texts.AddThemeConstantOverride("separation", 0);
            row.AddChild(texts);
            var song = new Label
            {
                Name = "UniversalMusicTitle", Text = track.Title, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            song.AddThemeFontSizeOverride("font_size", MenuPx(15));
            texts.AddChild(song);
            texts.AddChild(new Label
            {
                Name = "UniversalMusicState", ThemeTypeVariation = "UniversalCaption", ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Text = (_music.Playing ? T("Sonando", "Playing") : T("En pausa", "Paused")) + (_music.Album is { } playing ? " · " + playing.Title : "")
            });
            Wire(open, new MenuEntry("UniversalMusicNow", "music", T("Música", "Music"), MenuStep.Screen, _ => ShowMusic(profile, ReturnFromMenu(profile))));
            var controls = new List<Control> { open };
            foreach (var (key, icon, label, run) in new (string, string, string, Action)[]
            {
                ("UniversalMusicPrevious", "previous", T("Anterior", "Previous"), _music.Previous),
                ("UniversalMusicToggle", _music.Playing ? "pause" : "play", _music.Playing ? T("Pausar", "Pause") : T("Reproducir", "Play"), _music.Toggle),
                ("UniversalMusicNext", "next", T("Siguiente", "Next"), _music.Next)
            })
            {
                var button = MenuTile(key, label, round: true);
                button.CustomMinimumSize = new Vector2(MenuPx(44), MenuPx(44));
                button.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                button.Icon = UniversalIcons.Get(icon, MenuPx(18));
                button.IconAlignment = HorizontalAlignment.Center;
                button.TooltipText = label;
                line.AddChild(button);
                // The page is drawn again at once, so the button shows Play or Pause as the player now is.
                Wire(button, new MenuEntry(key, icon, label, MenuStep.Stay, _ => run()));
                controls.Add(button);
            }
            lines.Add(controls);
        }
        return lines;
    }

    /// <summary>Desktop and Exit and power, fixed under the list on the root page.</summary>
    private List<Control> BuildMenuFooter(UniversalMenu menu, MenuPage page)
    {
        foreach (Node child in menu.Footer.GetChildren())
        {
            menu.Footer.RemoveChild(child);
            child.QueueFree();
        }
        var desktop = MenuPill("UniversalDesktop", T("Escritorio", "Desktop"), "desktop");
        var exit = MenuPill("UniversalExit", T("Salir y energía", "Exit and power"), "power");
        menu.Footer.AddChild(desktop);
        menu.Footer.AddChild(exit);
        var desktopEntry = new MenuEntry("UniversalDesktop", "desktop", T("Mostrar escritorio", "Show desktop"), MenuStep.Close, _ => ShowDesktop());
        var exitEntry = Sub("UniversalExit", "power", T("Salir y energía", "Exit and power"), "power");
        desktop.Pressed += () => RunMenuEntry(menu, page, desktopEntry, desktop);
        exit.Pressed += () => RunMenuEntry(menu, page, exitEntry, exit);
        return [desktop, exit];
    }

    /// <summary>The profiles, each with its photo: choosing another one switches to it (its music stops).</summary>
    private MenuPage ProfilesPage(LauncherProfile profile)
    {
        long active = _store.GetActiveProfile()?.Id ?? profile.Id;
        var entries = _store.ListProfiles().Select(item => new MenuEntry($"UniversalProfile{item.Id}", "user", item.Name, MenuStep.Close, _ =>
            {
                if (item.Id != (_store.GetActiveProfile()?.Id ?? 0))
                    ActivateProfile(item.Id);
            }, item.Id == active ? T("Perfil activo", "Active profile") : null)
            { Current = item.Id == active, Picture = ProfileAvatarTexture(item.Id, MenuPx(48)) }).ToList();
        entries.Add(new MenuEntry("UniversalProfileNew", "user-add", T("Nuevo perfil", "New profile"), MenuStep.Screen,
            _ => ShowEditor(back: ReturnFromMenu(profile)), T("Crea otro perfil con su propia biblioteca de música y ajustes", "Creates another profile with its own music and settings")));
        return new MenuPage("profiles", T("Cambiar de usuario", "Switch user"), entries, T("La música se detiene al cambiar de usuario.", "The music stops when you switch users."));
    }

    /// <summary>A button of the menu's root page: glass when <paramref name="flat"/> is false, and the gliding selection as its focus.</summary>
    private Button MenuTile(string name, string accessible, bool flat = false, bool round = false)
    {
        var button = new Button { Name = name, FocusMode = Control.FocusModeEnum.All, AccessibilityName = accessible, ClipContents = false };
        int radius = round ? MenuPx(999) : MenuPx(14);
        if (_menuGrid)
        {
            // The Grid's white cards; the gliding selection still draws the outline.
            var card = flat ? Colors.Transparent : GridKit.Card;
            var edge = flat ? Colors.Transparent : GridKit.Line;
            // The HOME menu frames its buttons in blue; what lies on the grey keeps its white words when pointed at.
            if (_menuSkin == EditSkin.Wii && !flat)
                edge = GridKit.Glow;
            button.AddThemeStyleboxOverride("normal", GridKit.Box(card, radius, flat ? 0 : 1, edge, 0, flat ? 0 : 2));
            button.AddThemeStyleboxOverride("hover", GridKit.Box(_menuSkin == EditSkin.Wii && flat ? new Color(1, 1, 1, 0.12f) : GridKit.Hover, radius, flat ? 0 : 1, edge, 0, flat ? 0 : 2));
            button.AddThemeStyleboxOverride("pressed", GridKit.Box(GridKit.Pressed, radius, 1, GridKit.Glow, 0, 2));
            button.AddThemeStyleboxOverride("hover_pressed", GridKit.Box(GridKit.Pressed, radius, 1, GridKit.Glow, 0, 2));
            button.AddThemeStyleboxOverride("focus", GridKit.Box(Colors.Transparent, radius, 3, GridKit.Glow, 0));
            foreach (string state in new[] { "icon_normal_color", "icon_hover_color", "icon_focus_color", "icon_pressed_color" })
                button.AddThemeColorOverride(state, GridKit.Ink);
            button.MouseEntered += () => button.GrabFocus();
            return button;
        }
        if (_menuSkin is { } skin)
        {
            // The Shelf's cards are bound in brass; the XMB's are lines. The selection shines through both.
            StyleBox Face(float wash, float edge) => skin == EditSkin.Shelf
                ? round ? EditKit.Box(new Color(1, 0.9f, 0.75f, wash), radius, 1, new Color(EditKit.ShelfBrass, edge), 0)
                    : flat ? EditKit.Box(new Color(1, 0.9f, 0.75f, wash), 7, 0, null, 0) : EditKit.Box(new Color(1, 0.9f, 0.75f, wash), 7, 1, new Color(EditKit.ShelfBrass, edge), 0)
                : round ? EditKit.Box(new Color(1, 1, 1, wash), radius, 0, null, 0) : EditKit.XmbLine(wash, rule: !flat);
            button.AddThemeStyleboxOverride("normal", Face(flat || skin is EditSkin.Xmb or EditSkin.Panel ? 0 : 0.05f, 0.45f));
            button.AddThemeStyleboxOverride("hover", Face(0.07f, 0.7f));
            button.AddThemeStyleboxOverride("pressed", Face(0.16f, 1));
            button.AddThemeStyleboxOverride("hover_pressed", Face(0.16f, 1));
            button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            if (skin == EditSkin.Shelf)
                foreach (string state in new[] { "icon_normal_color", "icon_hover_color", "icon_focus_color", "icon_pressed_color", "icon_hover_pressed_color" })
                    button.AddThemeColorOverride(state, EditKit.ShelfAmber);
            button.MouseEntered += () => button.GrabFocus();
            return button;
        }
        var fill = flat ? new Color(1, 1, 1, 0) : new Color(1, 1, 1, 0.06f);
        var border = flat ? new Color(1, 1, 1, 0) : new Color(1, 1, 1, 0.08f);
        button.AddThemeStyleboxOverride("normal", MusicBox(fill, radius, border, flat ? 0 : 1));
        button.AddThemeStyleboxOverride("hover", MusicBox(new Color(1, 1, 1, flat ? 0.06f : 0.11f), radius, border, flat ? 0 : 1));
        button.AddThemeStyleboxOverride("pressed", MusicBox(new Color(1, 1, 1, 0.16f), radius, border, flat ? 0 : 1));
        button.AddThemeStyleboxOverride("hover_pressed", MusicBox(new Color(1, 1, 1, 0.16f), radius, border, flat ? 0 : 1));
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        button.MouseEntered += () => button.GrabFocus();
        return button;
    }

    /// <summary>The padded area inside a tile, where its icon and text go (they never take the clicks).</summary>
    private Container MenuTileContent(Button tile, int? padding = null)
    {
        var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        int pad = padding ?? MenuPx(12);
        foreach (string edge in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{edge}", pad);
        tile.AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return margin;
    }

    /// <summary>The profile's photo in a circle, or its initial on its colour; a small gear says it opens the settings.</summary>
    private Control MenuAvatar(LauncherProfile profile, int size)
    {
        var holder = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(size, size), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var picture = ProfileAvatarTexture(profile.Id, size * 2);
        var circle = new Panel { Name = "UniversalMenuAvatar", MouseFilter = Control.MouseFilterEnum.Ignore };
        var round = new StyleBoxFlat { BgColor = picture is null ? AvatarColor(profile.Name) : new Color(1, 1, 1, 0.08f), AntiAliasing = true };
        round.SetCornerRadiusAll(size / 2);
        round.BorderColor = _display.HighContrast ? Colors.Yellow : _menuSkin switch { EditSkin.Shelf => EditKit.ShelfBrass, EditSkin.Xmb => new Color(1, 1, 1, 0.85f), EditSkin.Panel => EditKit.PanelLime, EditSkin.Grid or EditSkin.Wii or EditSkin.Spiral or EditSkin.Console => GridKit.Tone(LibraryAccent), _ => LibraryAccent };
        round.SetBorderWidthAll(Math.Max(2, size / 24));
        round.SetExpandMarginAll(Math.Max(3, size / 16));
        circle.AddThemeStyleboxOverride("panel", round);
        holder.AddChild(circle);
        circle.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        if (picture is not null)
        {
            var image = new TextureRect
            {
                Texture = picture, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            circle.AddChild(image);
            image.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        }
        else
        {
            var letter = new Label
            {
                Text = Initial(profile.Name), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            letter.AddThemeFontSizeOverride("font_size", size * 2 / 5);
            circle.AddChild(letter);
            letter.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        }
        int badge = Math.Max(18, size * 3 / 8);
        var gear = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Size = new Vector2(badge, badge), Position = new Vector2(size - badge * 3 / 4, size - badge * 3 / 4) };
        var dot = new StyleBoxFlat { BgColor = _menuSkin == EditSkin.Shelf ? EditKit.ShelfWalnut : new Color("#1b2130"), BorderColor = _menuSkin == EditSkin.Shelf ? EditKit.ShelfBrass : new Color("#0e1118"), AntiAliasing = true };
        dot.SetCornerRadiusAll(badge / 2);
        dot.SetBorderWidthAll(2);
        gear.AddThemeStyleboxOverride("panel", dot);
        gear.AddChild(new TextureRect
        {
            Texture = UniversalIcons.Get("settings", badge * 3 / 5), StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = Control.MouseFilterEnum.Ignore
        });
        holder.AddChild(gear);
        return holder;
    }
}
