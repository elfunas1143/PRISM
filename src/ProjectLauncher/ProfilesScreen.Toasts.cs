using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Notifications (R8 started them, R16 completes them; look «Banda» of the canvas approved 2026-12-24): rounded pills
/// centred at the top with an icon or a picture in a hexagon and a text, five seconds each, up to three stacked, never taking the focus or the input, without sound and without a
/// history. None appear while a game runs (<see cref="NotificationQueue"/>): they are dropped, not kept for later.
/// </summary>
public partial class ProfilesScreen
{
    public const double ToastSeconds = NotificationQueue.Seconds;
    private CanvasLayer? _toastLayer;
    private long _toastTrack;

    /// <summary>Shows a notification card; a newer card with the same name replaces the older one. Null when dropped.</summary>
    private PanelContainer? ShowToast(string name, Texture2D? art, string title, string text, string icon = "music")
    {
        if (!_notifications.Post(new LauncherNotification(name, icon, title, text), DateTimeOffset.Now))
            return null;
        // A window is drawn over everything in the screen: with one open, its cards are its own.
        Node over = _windowLayer.Active is { Visible: true } window ? window : this;
        if (_toastLayer is not null && IsInstanceValid(_toastLayer) && _toastLayer.GetParent() != over)
        {
            _toastLayer.QueueFree();
            _toastLayer = null;
        }
        if (_toastLayer is null || !IsInstanceValid(_toastLayer))
        {
            _toastLayer = new CanvasLayer { Name = "ToastLayer", Layer = 90 };
            over.AddChild(_toastLayer);
        }
        foreach (var old in _toastLayer.GetChildren().OfType<Control>().Where(child => child.Name == name))
        {
            old.Name = name + "Old";
            _toastLayer.RemoveChild(old);
            old.QueueFree();
        }
        // The oldest card leaves when a fourth arrives.
        var shown = Toasts();
        while (shown.Count >= NotificationQueue.MaxVisible)
        {
            _toastLayer.RemoveChild(shown[0]);
            shown[0].QueueFree();
            shown.RemoveAt(0);
        }
        var ui = NewPrism();
        var card = ui.Panel(ui.Card, 32, 2, ui.EdgeStrong);
        card.Name = name;
        card.FocusMode = FocusModeEnum.None;
        card.CustomMinimumSize = new Vector2(0, ui.Ph(64));
        var look = (StyleBoxFlat)card.GetThemeStylebox("panel");
        (look.ContentMarginLeft, look.ContentMarginRight) = (ui.Px(12), ui.Px(28));
        (look.ShadowColor, look.ShadowSize, look.ShadowOffset) = (new Color(0, 0, 0, 0.4f), ui.Pi(20), ui.V(0, 8));
        var row = ui.Row(14);
        card.AddChild(row);
        // Something finished has the lavender of a tick; the rest, the violet of its icon.
        bool done = art is null && icon == "check";
        row.AddChild(new PrismHex(ui, 40, 45)
        {
            Name = "ToastArt", Whole = true, Fill = done ? ui.Main : ui.Badge, Picture = art, Icon = art is null ? icon : null, IconSize = 21, IconColor = done ? ui.Ink : ui.Text,
            SizeFlagsVertical = SizeFlags.ShrinkCenter
        });
        row.AddChild(Fitted(ui.Label(title, 19, 700, name: "ToastTitle"), 560));
        var detail = Fitted(ui.Label(text, 19, 400, ui.Dim, name: "ToastText"), 560);
        detail.Visible = text.Length > 0;
        row.AddChild(detail);
        _toastLayer.AddChild(card);
        card.Resized += PlaceToasts;
        Callable.From(PlaceToasts).CallDeferred();
        bool reduce = _display.ReduceMotion;
        card.Modulate = new Color(1, 1, 1, reduce ? 1 : 0);
        var motion = card.CreateTween();
        if (!reduce)
            motion.TweenProperty(card, "modulate:a", 1.0, 0.2);
        motion.TweenInterval(ToastSeconds);
        if (!reduce)
            motion.TweenProperty(card, "modulate:a", 0.0, 0.3);
        motion.TweenCallback(Callable.From(() =>
        {
            card.QueueFree();
            Callable.From(PlaceToasts).CallDeferred();
        }));
        return card;
    }

    /// <summary>A line as wide as its text, up to a width where it ends in an ellipsis.</summary>
    private Label Fitted(Label label, float maximum)
    {
        float limit = NewPrism().Px(maximum);
        if (label.GetThemeFont("font").GetStringSize(label.Text, HorizontalAlignment.Left, -1, label.GetThemeFontSize("font_size")).X > limit)
        {
            label.ClipText = true;
            label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            label.CustomMinimumSize = new Vector2(limit, 0);
        }
        return label;
    }

    private List<PanelContainer> Toasts() => _toastLayer is { } layer && IsInstanceValid(layer)
        ? layer.GetChildren().OfType<PanelContainer>().Where(card => !card.IsQueuedForDeletion()).ToList() : [];

    /// <summary>Stacks the cards at the top, centred, the newest above.</summary>
    private void PlaceToasts()
    {
        var ui = NewPrism();
        float y = ui.Px(32);
        var cards = Toasts();
        for (int index = cards.Count - 1; index >= 0; index--)
        {
            var card = cards[index];
            card.Position = new Vector2(MathF.Round((GetViewportRect().Size.X - card.Size.X) / 2), y);
            y += card.Size.Y + ui.Px(12);
        }
    }

    /// <summary>Removes every card at once (a game started: nothing stays over it).</summary>
    private void ClearToasts()
    {
        _notifications.Clear();
        foreach (var card in Toasts())
            card.QueueFree();
    }

    /// <summary>Announces each new song (R8), except while the full-screen player already shows it.</summary>
    private void AnnounceSong()
    {
        if (_music.Track is not { } track || track.Id == _toastTrack)
        {
            if (_music.Track is null)
                _toastTrack = 0;
            return;
        }
        _toastTrack = track.Id;
        if (_xmbPlayer || FrontInterface()?.Type == LauncherInterface.Panel && _panel?.PageName is nameof(PanelPlayer) or nameof(PanelVisualizer) || FrontInterface()?.Type == LauncherInterface.Wii && _wii?.Page is IMusicPage || FrontInterface()?.Type == LauncherInterface.Spiral && _spiral?.Page is IMusicPage || FrontInterface()?.Type.IsConsole() == true && _consoleDeck?.Page is ConsoleMusic or SpectrumViewer or BubblesLock || AllPopups().Any(panel => panel.Name == "MusicFullPlayer" && panel.Visible))
            return;
        Texture2D? art = _music.Album is { } album && (album.Cover ?? album.Cd) is { } media ? LoadGridMedia(media, reduceMotion: true)?.Frames[0] : null;
        string detail = string.Join(" · ", new[] { track.Artist, _music.Album?.Title ?? "" }.Where(value => value.Length > 0));
        ShowToast("MusicToast", art, track.Title, detail.Length > 0 ? detail : T("Reproduciendo", "Now playing"));
    }
}
