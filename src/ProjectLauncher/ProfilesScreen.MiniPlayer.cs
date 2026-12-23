using Godot;

/// <summary>
/// The mini player (instrucción del usuario, 2026-12-12): while something plays, a small player sits in the bottom left
/// corner of the three interfaces with the song, its progress and the controls that the Music page of the universal menu
/// had (previous, play/pause, next, queue and full player). The mouse simply reaches it; the keyboard and the controller
/// enter it with the music shortcut (F5, the stick press), move along it with left and right, and leave it with Back,
/// up, down or the shortcut again, back to the selection of the interface.
/// </summary>
public partial class ProfilesScreen
{
    private PanelContainer? _miniPlayer;
    private TextureRect _miniCover = null!;
    private Label _miniTitle = null!, _miniArtist = null!;
    private ProgressBar _miniProgress = null!;
    private Button _miniToggle = null!;
    private Button[] _miniButtons = [];
    private Control? _miniReturn;
    private long _miniAlbum = -1;
    private double _miniClock;
    private LauncherStyle? _miniStyle;
    private int _miniFont;

    /// <summary>On screen: an interface in front, music loaded and no player of the interface's own over it.</summary>
    private bool MiniPlayerShown => _miniPlayer is { Visible: true };

    private bool MiniPlayerFocused => _miniButtons.Any(button => IsInstanceValid(button) && button.HasFocus());

    private void InitializeMiniPlayer(CanvasLayer layer)
    {
        var panel = new PanelContainer { Name = "MiniPlayer", Visible = false, MouseFilter = MouseFilterEnum.Stop };
        layer.AddChild(panel);
        var row = new HBoxContainer { Name = "MiniPlayerRow" };
        panel.AddChild(row);
        _miniCover = new TextureRect { Name = "MiniPlayerCover", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, Material = RoundedCorners(0.12f), MouseFilter = MouseFilterEnum.Ignore };
        row.AddChild(_miniCover);
        var texts = new VBoxContainer { Name = "MiniPlayerTexts", Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        texts.AddThemeConstantOverride("separation", 2);
        row.AddChild(texts);
        _miniTitle = new Label { Name = "MiniPlayerTitle", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true, MouseFilter = MouseFilterEnum.Ignore };
        _miniArtist = new Label { Name = "MiniPlayerArtist", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true, MouseFilter = MouseFilterEnum.Ignore };
        _miniProgress = new ProgressBar { Name = "MiniPlayerProgress", MinValue = 0, MaxValue = 1, Step = 0.001, ShowPercentage = false, MouseFilter = MouseFilterEnum.Ignore };
        texts.AddChild(_miniTitle);
        texts.AddChild(_miniArtist);
        texts.AddChild(_miniProgress);

        Button Make(string name, string tooltip, Action<Button> pressed)
        {
            // No focus for the mouse: a click acts and the interface keeps its selection; the shortcut gives them focus.
            var button = new Button { Name = name, TooltipText = tooltip, AccessibilityName = tooltip, Flat = true, FocusMode = FocusModeEnum.None,
                ExpandIcon = false, MouseDefaultCursorShape = CursorShape.PointingHand,
                // Square and centred in the row, with the icon in its middle: the selection frames it evenly.
                IconAlignment = HorizontalAlignment.Center, VerticalIconAlignment = VerticalAlignment.Center,
                SizeFlagsVertical = SizeFlags.ShrinkCenter };
            button.Pressed += () => pressed(button);
            button.GuiInput += input => MiniPlayerInput(button, input);
            row.AddChild(button);
            return button;
        }
        var previous = Make("MiniPlayerPrevious", T("Anterior", "Previous"), _ => _music.Previous());
        _miniToggle = Make("MiniPlayerToggle", T("Pausar", "Pause"), _ => _music.Toggle());
        var next = Make("MiniPlayerNext", T("Siguiente", "Next"), _ => _music.Next());
        var queue = Make("MiniPlayerQueue", T("Reproducción actual", "Now playing"), ShowMusicQueue);
        // The interface's own full player when it has one (the XMB's PS3 player), the universal one otherwise.
        var full = Make("MiniPlayerFull", T("Reproductor completo", "Full player"), button =>
        {
            if (FrontInterface()?.FullPlayer is { } own)
            {
                if (MiniPlayerFocused)
                    LeaveMiniPlayer();
                own(button);
            }
            else
                ShowMusicPlayer(button);
        });
        _miniButtons = [previous, _miniToggle, next, queue, full];
        foreach (var button in _miniButtons)
            button.FocusExited += () => Callable.From(AfterMiniPlayerFocus).CallDeferred();
        _miniPlayer = panel;
        _music.Changed += UpdateMiniPlayer;
        GetViewport().SizeChanged += PlaceMiniPlayer;
    }

    /// <summary>The playing album's data or images changed: the player reads it again and the mini player redraws its cover.</summary>
    private void PlayingAlbumChanged(long albumId)
    {
        _miniAlbum = -1;
        _music.ReloadAlbum(albumId);
    }

    /// <summary>Called every frame: the player follows the interface in front, the song and its position.</summary>
    private void PollMiniPlayer(double delta)
    {
        _miniClock += delta;
        if (_miniClock < 0.25)
            return;
        _miniClock = 0;
        UpdateMiniPlayer();
    }

    private void UpdateMiniPlayer()
    {
        if (_miniPlayer is not { } panel || !IsInstanceValid(panel))
            return;
        var context = FrontInterface();
        bool show = context is not null && _music.Active && context.HidesMiniPlayer?.Invoke() != true;
        if (!show && MiniPlayerFocused)
            LeaveMiniPlayer();
        if (panel.Visible != show)
        {
            panel.Visible = show;
            FitHints();
            RefreshInputHints();
        }
        if (!show)
            return;
        StyleMiniPlayer();
        var track = _music.Track!;
        _miniTitle.Text = (_music.Loading ? T("Cargando… ", "Loading… ") : "") + track.Title;
        _miniArtist.Text = string.Join(" · ", new[] { track.Artist, _music.Album?.Title ?? "" }.Where(value => !string.IsNullOrWhiteSpace(value)));
        _miniArtist.Visible = _miniArtist.Text.Length > 0;
        long album = _music.Album?.Id ?? 0;
        if (album != _miniAlbum)
        {
            _miniAlbum = album;
            _miniCover.Texture = _music.Album is { } playing && (playing.Cover ?? playing.Cd) is { } media ? LoadGridMedia(media, reduceMotion: true)?.Frames[0] : null;
            _miniCover.Texture ??= UniversalIcons.Get("music", 64);
        }
        long length = _music.LengthMs;
        _miniProgress.Value = length > 0 ? Math.Clamp(_music.PositionMs / (double)length, 0, 1) : 0;
        int icon = (int)Math.Round(_miniFont * 1.4);
        _miniToggle.Icon = UniversalIcons.Get(_music.Playing ? "pause" : "play", icon);
        _miniToggle.TooltipText = _miniToggle.AccessibilityName = _music.Playing ? T("Pausar", "Pause") : T("Reanudar", "Resume");
    }

    /// <summary>The look of the interface in front (its colours, corners and text size), applied when it changes.</summary>
    private void StyleMiniPlayer()
    {
        int font = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        if (_miniStyle == _style && _miniFont == font || _miniPlayer is not { } panel)
            return;
        _miniStyle = _style;
        _miniFont = font;
        var style = _style;
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);
        var back = style.Scope == StyleScope.Xmb ? new Color(0, 0, 0, 0.32f)
            : style.Text.Luminance < 0.5f ? new Color(1, 1, 1, 0.9f) : new Color(0.04f, 0.04f, 0.05f, 0.72f);
        var box = new StyleBoxFlat { BgColor = back, BorderColor = new Color(style.Text, 0.12f) };
        box.SetBorderWidthAll(1);
        box.SetCornerRadiusAll(style.CornerRadius);
        box.ContentMarginLeft = box.ContentMarginRight = Px(10);
        box.ContentMarginTop = box.ContentMarginBottom = Px(8);
        panel.AddThemeStyleboxOverride("panel", box);
        ((HBoxContainer)_miniCover.GetParent()).AddThemeConstantOverride("separation", Px(8));
        _miniCover.CustomMinimumSize = new Vector2(Px(44), Px(44));
        ((Control)_miniTitle.GetParent()).CustomMinimumSize = new Vector2(Px(190), 0);
        ((Control)_miniTitle.GetParent()).SizeFlagsHorizontal = SizeFlags.Fill;
        _miniTitle.AddThemeFontSizeOverride("font_size", Math.Max(12, font - 1));
        _miniTitle.AddThemeColorOverride("font_color", style.Text);
        _miniArtist.AddThemeFontSizeOverride("font_size", Math.Max(11, font - 4));
        _miniArtist.AddThemeColorOverride("font_color", style.TextDim);
        _miniProgress.CustomMinimumSize = new Vector2(0, Math.Max(3, Px(3)));
        _miniProgress.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color(style.Text, 0.18f) });
        _miniProgress.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = style.Accent });
        if (style.HintShadow)
            foreach (var label in new[] { _miniTitle, _miniArtist })
            {
                label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.7f));
                label.AddThemeConstantOverride("shadow_offset_x", 1);
                label.AddThemeConstantOverride("shadow_offset_y", 1);
            }
        int icon = (int)Math.Round(font * 1.4);
        string[] icons = ["previous", "pause", "next", "queue", "fullscreen"];
        for (int index = 0; index < _miniButtons.Length; index++)
        {
            var button = _miniButtons[index];
            button.Icon = UniversalIcons.Get(icons[index], icon);
            button.CustomMinimumSize = new Vector2(Px(38), Px(38));
            foreach (string color in new[] { "icon_normal_color", "icon_pressed_color", "icon_disabled_color" })
                button.AddThemeColorOverride(color, style.Text);
            button.AddThemeColorOverride("icon_hover_color", style.Text);
            button.AddThemeColorOverride("icon_focus_color", style.Text);
            var hover = new StyleBoxFlat { BgColor = new Color(style.Text, 0.14f) };
            hover.SetCornerRadiusAll(Math.Max(4, style.CornerRadius / 2));
            var focus = new StyleBoxFlat { BgColor = new Color(style.Selection, 0.28f), BorderColor = style.Selection };
            focus.SetBorderWidthAll(2);
            focus.SetCornerRadiusAll(Math.Max(4, style.CornerRadius / 2));
            button.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
            button.AddThemeStyleboxOverride("hover", hover);
            button.AddThemeStyleboxOverride("pressed", hover);
            button.AddThemeStyleboxOverride("focus", focus);
        }
        PlaceMiniPlayer();
    }

    /// <summary>In the bottom left corner, on the line of the control hints, which keep to its right.</summary>
    private void PlaceMiniPlayer()
    {
        if (_miniPlayer is not { } panel || !IsInstanceValid(panel))
            return;
        panel.SetAnchorsPreset(LayoutPreset.BottomLeft);
        var size = panel.GetCombinedMinimumSize();
        panel.OffsetLeft = MiniPlayerLeft;
        panel.OffsetRight = MiniPlayerLeft + size.X;
        panel.OffsetBottom = -14;
        panel.OffsetTop = -14 - size.Y;
    }

    /// <summary>The width the player takes from the line of the hints.</summary>
    private float MiniPlayerWidth => MiniPlayerShown ? _miniPlayer!.GetCombinedMinimumSize().X + MiniPlayerLeft : 0;

    /// <summary>The room the side panel of the Grid takes at the left (layout C); 0 in the others.</summary>
    private float _gridRailInset;
    private float MiniPlayerLeft => _style.Scope == StyleScope.Grid && _gridRailInset > 0 ? _gridRailInset + 10 : 24;

    /// <summary>The music shortcut over an interface: into the player, or out of it back to the selection.</summary>
    private void EnterMiniPlayer()
    {
        if (!MiniPlayerShown)
            return;
        _miniReturn = GetViewport().GuiGetFocusOwner();
        foreach (var button in _miniButtons)
            button.FocusMode = FocusModeEnum.All;
        SetFocusCycle(_miniButtons);
        // Up and down leave the player too: nothing lies above or below it.
        foreach (var button in _miniButtons)
            button.FocusNeighborTop = button.FocusNeighborBottom = button.GetPath();
        _miniToggle.GrabFocus();
        RefreshInputHints();
    }

    private void LeaveMiniPlayer()
    {
        var target = _miniReturn;
        _miniReturn = null;
        foreach (var button in _miniButtons)
            button.FocusMode = FocusModeEnum.None;
        if (GetViewport().GuiGetFocusOwner() is { } owner && _miniButtons.Contains(owner))
            owner.ReleaseFocus();
        RestoreFocus(target);
        RefreshInputHints();
    }

    /// <summary>When the focus left the player some other way (a click, a window), the buttons stop taking it.</summary>
    private void AfterMiniPlayerFocus()
    {
        if (MiniPlayerFocused || _miniButtons.Length == 0 || _miniButtons[0].FocusMode == FocusModeEnum.None)
            return;
        // A window opened from the player (queue, full player) gives the focus back to its button: the player stays.
        if (_windowLayer.Count > 0)
            return;
        foreach (var button in _miniButtons)
            button.FocusMode = FocusModeEnum.None;
        _miniReturn = null;
        RefreshInputHints();
    }

    private void MiniPlayerInput(Button button, InputEvent input)
    {
        if (!button.HasFocus())
            return;
        if (input.IsActionPressed("ui_cancel") || input.IsActionPressed("launcher_music")
            || (input.IsActionPressed("ui_up") || input.IsActionPressed("ui_down")) && !LauncherInput.IsRepeat(input))
        {
            button.AcceptEvent();
            LeaveMiniPlayer();
        }
        else if (input.IsActionPressed("ui_up") || input.IsActionPressed("ui_down"))
            button.AcceptEvent();
    }
}
