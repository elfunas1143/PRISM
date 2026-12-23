using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Notifications (R8 started them, R16 completes them): small cards at the top right with an icon or a picture and a
/// text, five seconds each, up to three stacked, never taking the focus or the input, without sound and without a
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
        if (_toastLayer is null || !IsInstanceValid(_toastLayer))
        {
            _toastLayer = new CanvasLayer { Name = "ToastLayer", Layer = 90 };
            AddChild(_toastLayer);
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
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        var card = new PanelContainer { Name = name, MouseFilter = Control.MouseFilterEnum.Ignore, FocusMode = FocusModeEnum.None };
        var box = new StyleBoxFlat { BgColor = new Color(0.1f, 0.1f, 0.12f, 0.94f), BorderColor = new Color(1, 1, 1, 0.1f),
            ContentMarginLeft = 12, ContentMarginRight = 18, ContentMarginTop = 12, ContentMarginBottom = 12, ShadowColor = new Color(0, 0, 0, 0.35f), ShadowSize = 10 };
        box.SetBorderWidthAll(1);
        box.SetCornerRadiusAll(16);
        card.AddThemeStyleboxOverride("panel", box);
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 12);
        card.AddChild(row);
        int side = font * 3;
        row.AddChild(art is not null
            ? new TextureRect
            {
                Name = "ToastArt", Texture = art, CustomMinimumSize = new Vector2(side, side), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = Control.MouseFilterEnum.Ignore, Material = RoundedCorners(0.12f)
            }
            : new TextureRect
            {
                Name = "ToastArt", Texture = UniversalIcons.Get(icon, side * 6 / 10), CustomMinimumSize = new Vector2(side, side),
                StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = Control.MouseFilterEnum.Ignore
            });
        var texts = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(font * 16, 0), Alignment = BoxContainer.AlignmentMode.Center };
        texts.AddThemeConstantOverride("separation", 0);
        row.AddChild(texts);
        var caption = new Label { Name = "ToastTitle", Text = title, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true,
            MouseFilter = Control.MouseFilterEnum.Ignore };
        texts.AddChild(caption);
        var detail = new Label { Name = "ToastText", Text = text, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true,
            Modulate = new Color(1, 1, 1, 0.65f), MouseFilter = Control.MouseFilterEnum.Ignore, Visible = text.Length > 0 };
        texts.AddChild(detail);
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

    private List<PanelContainer> Toasts() => _toastLayer is { } layer && IsInstanceValid(layer)
        ? layer.GetChildren().OfType<PanelContainer>().Where(card => !card.IsQueuedForDeletion()).ToList() : [];

    /// <summary>Stacks the cards at the top right, the newest at the top.</summary>
    private void PlaceToasts()
    {
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        float y = font * 1.5f;
        var cards = Toasts();
        for (int index = cards.Count - 1; index >= 0; index--)
        {
            var card = cards[index];
            card.Position = new Vector2(GetViewportRect().Size.X - card.Size.X - font * 1.5f, y);
            y += card.Size.Y + font * 0.6f;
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
        if (_xmbPlayer || AllPopups().Any(panel => panel.Name == "MusicFullPlayer" && panel.Visible))
            return;
        Texture2D? art = _music.Album is { } album && (album.Cover ?? album.Cd) is { } media ? LoadGridMedia(media, reduceMotion: true)?.Frames[0] : null;
        string detail = string.Join(" · ", new[] { track.Artist, _music.Album?.Title ?? "" }.Where(value => value.Length > 0));
        ShowToast("MusicToast", art, track.Title, detail.Length > 0 ? detail : T("Reproduciendo", "Now playing"));
    }
}
