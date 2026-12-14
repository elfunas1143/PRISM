using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Videos of a game, shared by every interface: the list of a game's trailers, advertisements, interviews,
/// documentaries and developer diaries, the YouTube search that leaves gameplay out, manual links and local files,
/// offline copies, and the player. The player opens in a window or full screen (Grid), inside the layout or full
/// screen (XMB), or on the Shelf television, and always pauses the music until it closes.
/// </summary>
public partial class ProfilesScreen
{
    private LauncherVideo _video = null!;
    public const string XmbVideosKey = "video:games";

    /// <summary>Where the player shows the picture.</summary>
    private enum VideoSurface
    {
        /// <summary>A window over the interface (the Grid's default).</summary>
        Window,
        FullScreen,
        /// <summary>Inside a region of the interface (the XMB stage).</summary>
        Embedded,
        /// <summary>On the Shelf television; only the controls float over the room, beside it.</summary>
        Television,
        /// <summary>As the XMB's background, behind its menu (R11); only the controls show, in the XMB's style.</summary>
        Background
    }

    /// <summary>Seconds without input before the player's controls fade away over the television, the XMB or full screen.</summary>
    private const double VideoControlsHideSeconds = 3;
    /// <summary>Seconds without input before the Shelf's turntable hides its cards and hints (2026-12-14).</summary>
    private const double ShelfIdleSeconds = 5;
    /// <summary>When the user last pressed or moved anything, for the player's controls.</summary>
    private ulong _lastInputMs;

    private void InitializeVideos()
    {
        _video = new LauncherVideo { Name = "LauncherVideo" };
        AddChild(_video);
        _video.Started += () => _music.SuspendForVideo();
        _video.Stopped += () => _music.ResumeAfterVideo();
        _video.Resolve = (id, height, token) => YouTube.Backend.ResolveVideoAsync(id, height, token);
    }

    private string VideoKindName(VideoKind kind) => kind switch
    {
        VideoKind.Trailer => T("Tráiler", "Trailer"),
        VideoKind.Advertisement => T("Anuncio", "Advertisement"),
        VideoKind.Interview => T("Entrevista", "Interview"),
        VideoKind.Documentary => T("Documental", "Documentary"),
        VideoKind.DevDiary => T("Diario de desarrollo", "Developer diary"),
        _ => T("Otro", "Other")
    };

    private string VideoWhere(GameVideo video) => !video.IsYouTube ? T("archivo local", "local file")
        : video.Downloaded ? T("YouTube · descargado", "YouTube · downloaded") : "YouTube";

    private string VideoLine(GameVideo video)
    {
        var parts = new List<string> { video.Title, VideoKindName(video.Kind) };
        if (video.DurationMs > 0)
            parts.Add(MusicTime(video.DurationMs));
        if (video.Channel.Length > 0)
            parts.Add(video.Channel);
        parts.Add(VideoWhere(video));
        return string.Join(" · ", parts);
    }

    /// <summary>
    /// The game's videos to play at once, plus their management; used by every interface (R11: each with its thumbnail,
    /// title, kind, duration and where it plays from). Nothing plays until the user chooses.
    /// </summary>
    private void ShowVideoPicker(LauncherProfile active, GameEntry game, Control opener, Action<GameVideo> play, Action manage)
    {
        var videos = _database.Videos.List(game.Id);
        var window = CreateUniversalWindow("VideoPicker", T($"Vídeos · {game.Title}", $"Videos · {game.Title}"), opener);
        window.Apply.Hide();
        window.Cancel.Text = T("Cerrar", "Close");
        var indicator = AddSelection(window);
        var rows = new List<Control>();
        void Add(UniversalRow row, Action run)
        {
            row.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.Pressed += () =>
            {
                window.Dialog.Hide();
                run();
            };
            window.Body.AddChild(row);
            rows.Add(row);
        }
        for (int index = 0; index < videos.Count; index++)
        {
            var video = videos[index];
            var details = new List<string> { VideoKindName(video.Kind) };
            if (video.DurationMs > 0)
                details.Add(MusicTime(video.DurationMs));
            details.Add(VideoWhere(video));
            Add(new UniversalRow($"VideoPickerItem{index}", "video", video.Title, string.Join(" · ", details)) { Picture = VideoThumbnail(video.Thumbnail) },
                () => play(video));
        }
        Add(new UniversalRow("VideoPickerManage", videos.Count == 0 ? "search" : "edit",
            videos.Count == 0 ? T("Buscar y añadir vídeos…", "Find and add videos…") : T("Gestionar vídeos…", "Manage videos…"), null, RowTrail.Submenu), manage);
        indicator.Scope = window.Scroll;
        rows.Add(window.Cancel);
        SetFocusCycle(rows);
        OpenPreferencesDialog(window.Dialog, new Vector2I(620, 560), rows[0]);
    }

    // ---- Management ----------------------------------------------------------------------------------------------

    private void ShowGameVideos(LauncherProfile active, GameEntry game, Action returnTo, long select = 0)
    {
        var page = BeginUniversalPage("GameVideos", "video", T("Vídeos", "Videos"), GameCaption(game));
        CancellationTokenSource? downloading = null;
        _back = () =>
        {
            downloading?.Cancel();
            returnTo();
        };
        // Adding videos is the toolbar over the list; what is done with the chosen one, the bar at the bottom.
        var row = new HFlowContainer();
        row.AddThemeConstantOverride("h_separation", page.Px(10));
        row.AddThemeConstantOverride("v_separation", page.Px(10));
        page.Main.AddChild(row);
        var list = PageList(page, page.Main, "VideoList", T("Vídeos del juego", "Game videos"), new Vector2I(page.Px(112), page.Px(63)));
        // Without videos the list gives way to a message in the middle of the page.
        var empty = new VBoxContainer { Name = "VideoListEmpty", SizeFlagsVertical = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, Visible = false };
        empty.AddThemeConstantOverride("separation", page.Px(12));
        page.Main.AddChild(empty);
        empty.AddChild(new TextureRect { Texture = UniversalIcons.Get("video", page.Px(72)), StretchMode = TextureRect.StretchModeEnum.KeepCentered,
            CustomMinimumSize = new Vector2(0, page.Px(80)), Modulate = new Color(1, 1, 1, 0.5f) });
        var emptyTitle = PageSection(page, empty, T("Todavía no hay vídeos", "No videos yet"));
        emptyTitle.HorizontalAlignment = HorizontalAlignment.Center;
        var status = PageNote(page.Main, "VideoListStatus");
        var videos = new List<GameVideo>();
        // The card: the chosen video's thumbnail and details, with what can be done with it.
        var picture = PagePicture(page, page.Side, "VideoListPicture");
        var name = PageSection(page, page.Side, "");
        name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        name.CustomMinimumSize = new Vector2(page.Px(220), 0);
        var about = PageNote(page.Side, "VideoListDetail");
        about.SizeFlagsVertical = SizeFlags.ExpandFill;
        var cardActions = page.Actions;
        Button Action(Container parent, string name, string icon, string text, Action pressed, bool primary = false) =>
            PageButton(page, parent, name, icon, text, pressed, primary);
        Button play = null!, download = null!, kind = null!, rename = null!, remove = null!, cancel = null!, link = null!, settings = null!;
        play = Action(cardActions, "VideoPlay", "play", T("Reproducir", "Play"), () =>
        {
            if (Current() is { } video)
                PlayVideo(active, video, _database.GetVideoPreferences(active.Id).GridFullScreen ? VideoSurface.FullScreen : VideoSurface.Window, play,
                    closed: () => Refresh(video.Id));
        }, primary: true);
        download = Action(cardActions, "VideoDownload", "download", T("Descargar", "Download"), () => Download());
        cancel = Action(cardActions, "VideoDownloadCancel", "error", T("Cancelar descarga", "Cancel download"), () => downloading?.Cancel());
        kind = Action(cardActions, "VideoKind", "layers", T("Cambiar tipo…", "Change kind…"), () => ChangeKind());
        rename = Action(cardActions, "VideoRename", "text", T("Renombrar…", "Rename…"), () => Rename());
        remove = Action(cardActions, "VideoRemove", "trash", T("Quitar", "Remove"), () =>
        {
            if (Current() is not { } video)
                return;
            ConfirmMusic(remove, "VideoRemoveConfirm", video.IsYouTube
                ? T($"¿Quitar «{video.Title}» de este juego? Su copia descargada se borra si ningún otro juego la usa.",
                    $"Remove \"{video.Title}\" from this game? Its downloaded copy is deleted if no other game uses it.")
                : T($"¿Quitar «{video.Title}» de este juego? El archivo no se borra.", $"Remove \"{video.Title}\" from this game? The file is not deleted."), () =>
            {
                DeleteVideoFiles(_database.Videos.Remove(video.Id));
                Refresh();
            });
        });
        var search = Action(row, "VideoSearchOpen", "search", T("Buscar vídeos…", "Find videos…"), () => ShowVideoSearch(active, game, () => ShowGameVideos(active, game, returnTo)));
        link = Action(row, "VideoAddLink", "plus", T("Añadir enlace de YouTube…", "Add YouTube link…"), () => ShowAddVideoLink(active, game, link, id => Refresh(id)));
        var file = Action(row, "VideoAddFile", "folder", T("Añadir archivo…", "Add file…"), () => AddVideoFile());
        settings = Action(page.Actions, "VideoSettings", "settings", T("Preferencias de vídeo…", "Video preferences…"), () => ShowVideoPreferences(active, settings, () => { }));
        var back = Action(page.Actions, "VideoBack", "back", T("Volver", "Back"), () => _back!());
        cancel.Disabled = true;
        // The list, then its actions in reading order.
        SetFocusRows(play, row.GetChildren().OfType<Control>(), [list], page.Actions.GetChildren().OfType<Control>());
        list.ItemActivated += _ => play.EmitSignal(BaseButton.SignalName.Pressed);
        list.ItemSelected += _ => Update();
        list.TreeExiting += () => downloading?.Cancel();
        Refresh(select);
        (videos.Count > 0 ? (Control)list : search).GrabFocus();
        _ = link;
        _ = file;
        _ = settings;
        _ = back;
        return;

        GameVideo? Current() => list.GetSelectedItems() is { Length: > 0 } selected && selected[0] < videos.Count ? videos[selected[0]] : null;

        void Refresh(long chosen = 0)
        {
            if (!IsInstanceValid(list))
                return;
            videos.Clear();
            videos.AddRange(_database.Videos.List(game.Id));
            list.Clear();
            foreach (var video in videos)
            {
                list.AddItem(VideoLine(video));
                if (VideoThumbnail(video.Thumbnail) is { } icon)
                    list.SetItemIcon(list.ItemCount - 1, icon);
            }
            if (videos.Count > 0)
                list.Select(Math.Max(0, videos.FindIndex(video => video.Id == chosen)));
            list.Visible = videos.Count > 0;
            empty.Visible = videos.Count == 0;
            status.HorizontalAlignment = videos.Count == 0 ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            if (videos.Count == 0 && status.GetParent() != empty)
                status.Reparent(empty);
            else if (videos.Count > 0 && status.GetParent() == empty)
            {
                status.Reparent(page.Main);
                page.Main.MoveChild(status, list.GetIndex() + 1);
            }
            if (downloading is null)
                status.Text = videos.Count == 0
                    ? T("Este juego aún no tiene vídeos. Búscalos en YouTube (sin gameplays), añade un enlace o un archivo local.",
                        "This game has no videos yet. Find them on YouTube (no gameplay), add a link or a local file.")
                    : T($"{videos.Count} vídeo(s). Nada se reproduce hasta que lo pidas.", $"{videos.Count} video(s). Nothing plays until you ask.");
            Update();
        }

        void Update()
        {
            var video = Current();
            play.Disabled = kind.Disabled = rename.Disabled = remove.Disabled = video is null;
            download.Disabled = video is not { IsYouTube: true } || downloading is not null;
            download.Text = video is { Downloaded: true } ? T("Quitar descarga", "Remove download") : T("Descargar", "Download");
            page.Side.GetParent<Control>().Visible = video is not null;
            int index = list.GetSelectedItems() is { Length: > 0 } chosenItems ? chosenItems[0] : -1;
            picture.Texture = index >= 0 && index < list.ItemCount ? list.GetItemIcon(index) : null;
            picture.Visible = picture.Texture is not null;
            name.Text = video?.Title ?? "";
            if (video is null)
                return;
            var parts = new List<string> { VideoKindName(video.Kind) };
            if (video.DurationMs > 0)
                parts.Add(MusicTime(video.DurationMs));
            if (video.Channel.Length > 0)
                parts.Add(video.Channel);
            parts.Add(VideoWhere(video));
            about.Text = string.Join(" · ", parts);
        }

        void AddVideoFile()
        {
            var path = new LineEdit { Visible = false };
            row.AddChild(path);
            path.TextChanged += text =>
            {
                path.QueueFree();
                try
                {
                    long id = _database.Videos.AddLocal(game.Id, text);
                    Refresh(id);
                }
                catch (Exception error) when (error is ArgumentException or FileNotFoundException or IOException or Microsoft.Data.Sqlite.SqliteException)
                {
                    status.Text = T("Ese archivo no es un vídeo que el launcher reproduzca.", "That file is not a video the launcher plays.");
                }
            };
            SelectPath(path, GameSource.Rom, folder: false, string.Join(",", GameVideoStore.Extensions.Select(extension => "*" + extension)), T("Vídeos", "Videos"));
        }

        async void Download()
        {
            if (Current() is not { IsYouTube: true } video || video.YouTubeId is not { } id)
                return;
            if (video.Downloaded)
            {
                DeleteVideoFiles(_database.Videos.RemoveDownload(video.Source));
                status.Text = T($"Se quitó la copia de «{video.Title}»; volverá a reproducirse por streaming.", $"The copy of \"{video.Title}\" was removed; it streams again.");
                Refresh(video.Id);
                return;
            }
            if (!YouTube.Backend.Available)
            {
                status.Text = T("Hace falta yt-dlp: instálalo en Música › Importar… › Desde YouTube…", "yt-dlp is needed: install it in Music › Import… › From YouTube…");
                return;
            }
            downloading = new CancellationTokenSource();
            var token = downloading.Token;
            cancel.Disabled = false;
            Update();
            var preferences = _database.GetVideoPreferences(active.Id);
            int height = preferences.Quality > 0 ? preferences.Quality : 1080;
            string folder = Path.Combine(_dataDirectory, "video-downloads");
            // R14: also listed (and cancellable) in Downloads.
            var activity = _downloadActivity.Start("video", video.Title, "", downloading);
            void Report(string text)
            {
                if (IsInstanceValid(status))
                    status.Text = text;
            }
            try
            {
                Directory.CreateDirectory(folder);
                Report(T($"Descargando «{video.Title}»…", $"Downloading \"{video.Title}\"…"));
                var files = await YouTube.Backend.DownloadVideoAsync(id, Path.Combine(folder, YouTubeMusic.SafeName(video.Title) + " [" + id + "]"), height,
                    // Progress arrives later than the end; once the download is over it must not replace the result.
                    new Progress<double>(value =>
                    {
                        if (downloading?.Token == token)
                        {
                            activity.Report(value);
                            Report(T($"Descargando «{video.Title}»: {value:P0}", $"Downloading \"{video.Title}\": {value:P0}"));
                        }
                    }), token);
                // A file outside the downloads folder is never recorded (yt-dlp output is not trusted blindly).
                string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
                if (!Path.GetFullPath(files.Video).StartsWith(root, StringComparison.OrdinalIgnoreCase)
                    || (files.Audio is { } audio && !Path.GetFullPath(audio).StartsWith(root, StringComparison.OrdinalIgnoreCase)))
                    throw new YouTubeException("The download was saved outside the launcher's folder.");
                _database.Videos.SetDownload(video.Source, files.Video, files.Audio);
                activity.Complete();
                GD.Print($"Video download finished: {video.Title}");
                // A discreet notice, wherever the user is by then.
                ShowToast("VideoDownloadToast", VideoThumbnail(video.Thumbnail), T("Descarga completada", "Download finished"), video.Title, "download");
                Report(T($"«{video.Title}» se guardó ({VideoQuality.Describe(files.Height)}) y ya se ve sin conexión.",
                    $"\"{video.Title}\" was saved ({VideoQuality.Describe(files.Height)}) and now plays offline."));
            }
            catch (OperationCanceledException)
            {
                activity.Fail("", cancelled: true);
                Report(T("Descarga cancelada.", "Download cancelled."));
            }
            catch (Exception error) when (error is YouTubeException or IOException or UnauthorizedAccessException or InvalidOperationException
                or System.ComponentModel.Win32Exception or Microsoft.Data.Sqlite.SqliteException)
            {
                GD.Print($"Video download failed: {error.Message}");
                activity.Fail(error.Message);
                Report(T($"La descarga falló: {error.Message}", $"The download failed: {error.Message}"));
            }
            finally
            {
                downloading = null;
                if (IsInstanceValid(cancel))
                {
                    cancel.Disabled = true;
                    string text = status.Text;
                    Refresh(video.Id);
                    status.Text = text;
                }
            }
        }

        void ChangeKind()
        {
            if (Current() is not { } video)
                return;
            var kinds = Enum.GetValues<VideoKind>();
            ShowShelfActionList(kind, [.. kinds.Select(item => ((item == video.Kind ? "✓ " : "") + VideoKindName(item), (Action)(() =>
            {
                _database.Videos.SetKind(video.Id, item);
                Refresh(video.Id);
                list.GrabFocus();
            })))], "VideoKindChoice", T("Tipo de vídeo", "Video kind"));
        }

        void Rename()
        {
            if (Current() is not { } video)
                return;
            var (dialog, body, apply, cancelDialog) = CreatePreferencesDialog("VideoRenameDialog", T("Renombrar vídeo", "Rename video"), rename);
            var field = AddTextField(T("Título", "Title"), video.Title, GameVideoStore.TitleLimit, body);
            field.Name = "VideoRenameField";
            apply.Pressed += () =>
            {
                _database.Videos.Rename(video.Id, field.Text);
                dialog.Hide();
                Refresh(video.Id);
                list.GrabFocus();
            };
            SetPreferencesFocus(apply, cancelDialog);
            OpenPreferencesDialog(dialog, new Vector2I(560, 220), field);
        }
    }

    private void DeleteVideoFiles(IEnumerable<string> files)
    {
        string root = Path.GetFullPath(Path.Combine(_dataDirectory, "video-downloads")) + Path.DirectorySeparatorChar;
        foreach (string file in files)
        {
            // Only copies the launcher downloaded are deleted.
            if (!Path.GetFullPath(file).StartsWith(root, StringComparison.OrdinalIgnoreCase))
                continue;
            try { File.Delete(file); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { GD.Print($"A video copy could not be deleted: {error.Message}"); }
        }
    }

    private static Texture2D? VideoThumbnail(byte[]? bytes)
    {
        if (bytes is not { Length: > 0 })
            return null;
        var image = new Image();
        var loaded = YouTubeMusic.ImageExtension(bytes) switch
        {
            ".jpg" => image.LoadJpgFromBuffer(bytes),
            ".png" => image.LoadPngFromBuffer(bytes),
            ".webp" => image.LoadWebpFromBuffer(bytes),
            _ => Error.FileUnrecognized
        };
        if (loaded != Error.Ok)
            return null;
        image.Resize(128, Math.Max(1, image.GetHeight() * 128 / Math.Max(1, image.GetWidth())), Image.Interpolation.Bilinear);
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>Reads a YouTube video link and adds it to the game, warning before adding what looks like gameplay.</summary>
    private void ShowAddVideoLink(LauncherProfile active, GameEntry game, Control opener, Action<long> added)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("VideoLinkDialog", T("Añadir enlace de YouTube", "Add YouTube link"), opener);
        apply.Text = T("Añadir", "Add");
        var link = AddTextField(T("Enlace del vídeo", "Video link"), "", 500, body);
        link.Name = "VideoLinkField";
        var status = new Label { Name = "VideoLinkStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(480, 0) };
        body.AddChild(status);
        bool confirmGameplay = false;
        apply.Pressed += async () =>
        {
            const string Watch = "https://www.youtube.com/watch?v=";
            if (!YouTubeLinks.TryNormalize(link.Text, out string url) || !url.StartsWith(Watch, StringComparison.Ordinal))
            {
                status.Text = T("Escribe el enlace de un vídeo de YouTube (no de una lista).", "Type the link of a YouTube video (not a playlist).");
                return;
            }
            string id = url[Watch.Length..];
            if (!YouTube.Backend.Available)
            {
                status.Text = T("Hace falta yt-dlp: instálalo en Música › Importar… › Desde YouTube…", "yt-dlp is needed: install it in Music › Import… › From YouTube…");
                return;
            }
            apply.Disabled = true;
            status.Text = T("Leyendo el vídeo…", "Reading the video…");
            try
            {
                string json = await YouTube.Backend.ReadAsync(url, CancellationToken.None);
                using var document = System.Text.Json.JsonDocument.Parse(json);
                var root = document.RootElement;
                string Text(string name) => root.TryGetProperty(name, out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String ? value.GetString() ?? "" : "";
                long duration = root.TryGetProperty("duration", out var seconds) && seconds.ValueKind == System.Text.Json.JsonValueKind.Number ? (long)(seconds.GetDouble() * 1000) : 0;
                string title = Text("title").Length > 0 ? Text("title") : id;
                if (!IsInstanceValid(dialog))
                    return;
                if (VideoClassifier.IsGameplay(title, duration) && !confirmGameplay)
                {
                    confirmGameplay = true;
                    status.Text = T($"«{title}» parece un gameplay, que el launcher deja fuera de las búsquedas. Pulsa Añadir otra vez para añadirlo igualmente.",
                        $"\"{title}\" looks like gameplay, which the launcher leaves out of searches. Press Add again to add it anyway.");
                    return;
                }
                byte[]? thumbnail = await YouTube.Backend.ImageAsync($"https://i.ytimg.com/vi/{id}/hqdefault.jpg", CancellationToken.None);
                long video = _database.Videos.Add(game.Id, title, VideoClassifier.Kind(title), YouTubeLinks.TrackPath(id), Text("channel").Length > 0 ? Text("channel") : Text("uploader"),
                    duration, thumbnail);
                if (IsInstanceValid(dialog))
                    dialog.Hide();
                added(video);
            }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception
                or System.Text.Json.JsonException or ArgumentException or Microsoft.Data.Sqlite.SqliteException)
            {
                GD.Print($"Video link could not be read: {error.Message}");
                if (IsInstanceValid(status))
                    status.Text = T($"No se pudo leer el vídeo: {error.Message}", $"The video could not be read: {error.Message}");
            }
            finally
            {
                if (IsInstanceValid(apply))
                    apply.Disabled = false;
            }
        };
        link.TextChanged += _ => confirmGameplay = false;
        SetPreferencesFocus(apply, cancel);
        OpenPreferencesDialog(dialog, new Vector2I(600, 300), link);
    }

    private void ShowVideoPreferences(LauncherProfile active, Control opener, Action saved)
    {
        var preferences = _database.GetVideoPreferences(active.Id);
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("VideoPreferences", T("Preferencias de vídeo", "Video preferences"), opener);
        var quality = ShelfChoice(body, "VideoQualityChoice", T("Calidad", "Quality"), Math.Max(0, Array.IndexOf(VideoQuality.Heights, preferences.Quality) + 1),
            [T($"Automática según la conexión (ahora {VideoQuality.Describe(preferences.Height)})", $"Automatic from the connection (now {VideoQuality.Describe(preferences.Height)})"),
             .. VideoQuality.Heights.Select(VideoQuality.Describe)]);
        quality.TooltipText = T("La automática usa la velocidad medida en el último vídeo por streaming.", "Automatic uses the speed measured during the last streamed video.");
        var volume = new HSlider { Name = "VideoVolume", MinValue = 0, MaxValue = 100, Step = 5, Value = preferences.Volume, CustomMinimumSize = new Vector2(240, 0),
            AccessibilityName = T("Volumen de los vídeos", "Video volume") };
        body.AddChild(new Label { Text = T("Volumen de los vídeos", "Video volume") });
        body.AddChild(volume);
        var grid = new CheckBox { Name = "VideoGridFullScreen", Text = T("Cuadrícula: abrir a pantalla completa", "Grid: open full screen"), ButtonPressed = preferences.GridFullScreen };
        var xmb = new CheckBox { Name = "VideoXmbFullScreen", Text = T("XMB: abrir a pantalla completa", "XMB: open full screen"), ButtonPressed = preferences.XmbFullScreen };
        body.AddChild(grid);
        body.AddChild(xmb);
        apply.Pressed += () =>
        {
            int chosen = quality.Selected;
            _database.SaveVideoPreferences(active.Id, _database.GetVideoPreferences(active.Id) with
            {
                Quality = chosen <= 0 ? 0 : VideoQuality.Heights[chosen - 1],
                Volume = (int)volume.Value,
                GridFullScreen = grid.ButtonPressed,
                XmbFullScreen = xmb.ButtonPressed
            });
            dialog.Hide();
            saved();
        };
        SetPreferencesFocus(apply, cancel, quality, grid, xmb);
        OpenPreferencesDialog(dialog, new Vector2I(560, 400), quality);
    }

    // ---- Search --------------------------------------------------------------------------------------------------

    /// <summary>
    /// The Shelf television's "Add a trailer": chooses the game of the library (filtered as the user types, the game
    /// selected in the bookcase first) and opens its YouTube search. Back, here or after adding, runs <paramref name="returnTo"/>.
    /// </summary>
    private void ShowTrailerGamePicker(LauncherProfile active, GameEntry? selected, Action returnTo)
    {
        var page = BeginUniversalPage("TrailerGamePicker", "video", T("Añadir un tráiler", "Add a trailer"),
            T("Elige el juego: se buscarán sus tráilers en YouTube para que elijas cuáles añadir.",
                "Choose the game: its trailers are searched on YouTube so you can choose which to add."));
        _back = returnTo;
        var query = PageField(page, page.Main, "TrailerGameQuery", T("Filtrar por nombre o consola", "Filter by name or console"));
        var status = PageNote(page.Main, "TrailerGameStatus");
        var list = PageList(page, page.Main, "TrailerGames", T("Juegos", "Games"));
        var shown = new List<GameEntry>();
        var card = PageGameCard(page, active);
        Button choose = PageButton(page, page.Actions, "TrailerGameChoose", "search", T("Buscar sus tráilers", "Find its trailers"), () => Choose(), primary: true);
        Button back = PageButton(page, page.Actions, "TrailerGameBack", "back", T("Volver", "Back"), () => _back!());
        SetFocusRows(null, [query, query.GetParent().GetChild<Control>(1)], [list], [choose, back]);
        var counts = _database.Videos.Counts();
        list.ItemSelected += index => ShowGame((int)index);
        var games = _library.ListAll(active.Id).OrderBy(game => game.Title, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(game => game.Platform, StringComparer.CurrentCultureIgnoreCase).ToList();
        if (selected is not null && games.FindIndex(game => game.Id == selected.Id) is int at and > 0)
        {
            var first = games[at];
            games.RemoveAt(at);
            games.Insert(0, first);
        }
        query.TextChanged += _ => Filter();
        query.TextSubmitted += _ =>
        {
            if (list.ItemCount == 0)
                return;
            list.Select(0);
            list.GrabFocus();
        };
        list.ItemActivated += _ => Choose();
        Filter();
        if (list.ItemCount > 0)
            list.GrabFocus();
        else
            query.GrabFocus();
        return;

        void ShowGame(int index)
        {
            var game = index >= 0 && index < shown.Count ? shown[index] : null;
            card(game?.Id ?? 0, game?.Title, game?.Platform.Trim() ?? "", game is null ? "" : counts.TryGetValue(game.Id, out int count)
                ? T($"Ya tiene {count} vídeo(s).", $"It already has {count} video(s).") : T("Todavía no tiene vídeos.", "It has no videos yet."));
        }

        void Filter()
        {
            string text = SoundtrackQueries.Normalize(query.Text);
            shown.Clear();
            shown.AddRange(text.Length == 0 ? games : games.Where(game =>
                SoundtrackQueries.Normalize(game.Title + " " + game.Platform).Contains(text, StringComparison.Ordinal)));
            list.Clear();
            foreach (var game in shown)
            {
                string line = game.Title + (game.Platform.Trim().Length > 0 ? " · " + game.Platform.Trim() : "");
                if (counts.TryGetValue(game.Id, out int count))
                    line += T($" · {count} vídeo(s)", $" · {count} video(s)");
                list.AddItem(line);
            }
            if (list.ItemCount > 0)
                list.Select(0);
            ShowGame(list.ItemCount > 0 ? 0 : -1);
            status.Text = games.Count == 0 ? T("Tu biblioteca no tiene juegos todavía.", "Your library has no games yet.")
                : shown.Count == 0 ? T("Ningún juego coincide.", "No game matches.")
                : T($"{shown.Count} juego(s).", $"{shown.Count} game(s).");
            choose.Disabled = shown.Count == 0;
        }

        void Choose()
        {
            int[] picked = list.GetSelectedItems();
            if (picked.Length == 0 || picked[0] >= shown.Count)
                return;
            ShowVideoSearch(active, shown[picked[0]], returnTo);
        }
    }

    private void ShowVideoSearch(LauncherProfile active, GameEntry game, Action returnTo)
    {
        var page = BeginUniversalPage("VideoSearch", "video", T("Buscar vídeos", "Find videos"), GameCaption(game));
        CancellationTokenSource? running = null;
        _back = () =>
        {
            running?.Cancel();
            returnTo();
        };
        var queries = VideoQueries.For(game, _database.Metadata.GetDetails(game.Id), _language);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", page.Px(10));
        page.Main.AddChild(row);
        var query = PageField(page, row, "VideoQuery", T("Términos de búsqueda", "Search terms"), queries[0]);
        query.GetParent<Control>().SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var suggestions = new OptionButton { Name = "VideoSuggestions", AccessibilityName = T("Búsquedas sugeridas", "Suggested searches"),
            TooltipText = T("Tráileres, anuncios, entrevistas, documentales y diarios de desarrollo", "Trailers, advertisements, interviews, documentaries and developer diaries"),
            CustomMinimumSize = new Vector2(page.Px(260), page.Px(42)), TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, FitToLongestItem = false };
        foreach (string text in queries)
            suggestions.AddItem(text);
        row.AddChild(suggestions);
        Button Action(Container parent, string name, string icon, string text, Action pressed, bool primary = false) =>
            PageButton(page, parent, name, icon, text, pressed, primary);
        var status = PageNote(page.Main, "VideoSearchStatus");
        var results = PageList(page, page.Main, "VideoResults", T("Resultados", "Results"), new Vector2I(page.Px(112), page.Px(63)));
        // The card: the chosen result's thumbnail, its details and what can be done with it.
        var picture = PagePicture(page, page.Side, "VideoSearchPicture");
        var detail = new Label { Name = "VideoDetail", AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(page.Px(220), 0) };
        page.Side.AddChild(detail);
        Button cancel = null!, choose = null!, preview = null!, add = null!;
        var candidates = new List<VideoCandidate>();
        var chosen = new HashSet<string>(StringComparer.Ordinal);
        var existing = _database.Videos.List(game.Id).Select(video => video.Source).ToHashSet(StringComparer.Ordinal);
        int generation = 0, excluded = 0;

        var searchButton = Action(row, "VideoSearchButton", "search", T("Buscar", "Search"), () => Search([query.Text]));
        add = Action(page.Actions, "VideoAddChosen", "plus", T("Añadir elegidos…", "Add chosen…"), () => ConfirmAdd(), primary: true);
        choose = Action(page.Actions, "VideoChoose", "check", T("Elegir", "Choose"), () => Toggle());
        preview = Action(page.Actions, "VideoPreview", "play", T("Vista previa", "Preview"), () => Preview());
        Action(page.Actions, "VideoSearchAll", "layers", T("Buscar todos los tipos", "Search every kind"), () => Search(queries));
        cancel = Action(page.Actions, "VideoSearchCancel", "error", T("Cancelar", "Cancel"), () =>
        {
            running?.Cancel();
            status.Text = T("Búsqueda cancelada.", "Search cancelled.");
        });
        Action(page.Actions, "VideoSearchBack", "back", T("Volver", "Back"), () => _back!());
        SetFocusRows(null, [query, query.GetParent().GetChild<Control>(1), suggestions, searchButton], [results], page.Actions.GetChildren().OfType<Control>());
        cancel.Disabled = true;
        suggestions.ItemSelected += index => query.Text = suggestions.GetItemText((int)index);
        query.TextSubmitted += _ => Search([query.Text]);
        results.ItemSelected += _ => ShowCandidate();
        results.ItemActivated += _ => Toggle();
        results.TreeExiting += () => running?.Cancel();
        UpdateButtons();
        Search(queries.Take(2).ToArray());
        query.GrabFocus();
        return;

        VideoCandidate? Current() => results.GetSelectedItems() is { Length: > 0 } selected && selected[0] < candidates.Count ? candidates[selected[0]] : null;

        async void Search(IReadOnlyList<string> texts)
        {
            texts = [.. texts.Select(text => text.Trim()).Where(text => text.Length > 0)];
            if (texts.Count == 0)
            {
                status.Text = T("Escribe qué buscar.", "Type what to look for.");
                return;
            }
            if (!YouTube.Backend.Available)
            {
                status.Text = T("Hace falta yt-dlp: instálalo en Música › Importar… › Desde YouTube…", "yt-dlp is needed: install it in Music › Import… › From YouTube…");
                return;
            }
            running?.Cancel();
            running = new CancellationTokenSource();
            var token = running.Token;
            int search = ++generation;
            cancel.Disabled = false;
            candidates.Clear();
            chosen.Clear();
            results.Clear();
            detail.Text = "";
            ShowPicture();
            excluded = 0;
            try
            {
                var found = new List<VideoSearchResult>();
                for (int index = 0; index < texts.Count; index++)
                {
                    status.Text = T($"Buscando en YouTube «{texts[index]}» ({index + 1}/{texts.Count})…", $"Searching YouTube for \"{texts[index]}\" ({index + 1}/{texts.Count})…");
                    found.Add(await new VideoSearch(YouTube.Backend).SearchAsync(texts[index], _language, 15, token));
                    if (!IsInstanceValid(results) || search != generation)
                        return;
                }
                var merged = VideoSearch.Merge(found);
                excluded = merged.ExcludedGameplay;
                candidates.AddRange(merged.Candidates);
                for (int index = 0; index < candidates.Count; index++)
                {
                    results.AddItem(Line(candidates[index]));
                    LoadThumbnail(index, search);
                }
                string left = excluded > 0 ? T($" Se dejaron fuera {excluded} gameplay(s).", $" {excluded} gameplay video(s) were left out.") : "";
                status.Text = candidates.Count == 0
                    ? T("No se encontraron vídeos. Prueba otros términos o una búsqueda sugerida.", "No videos were found. Try other words or a suggested search.") + left
                    : T($"{candidates.Count} resultado(s). Elige uno o varios; nada se añade sin tu confirmación.", $"{candidates.Count} result(s). Choose one or more; nothing is added without your confirmation.") + left;
                if (candidates.Count > 0)
                {
                    results.Select(0);
                    ShowCandidate();
                    results.GrabFocus();
                }
            }
            catch (OperationCanceledException)
            {
                if (IsInstanceValid(status))
                    status.Text = T("Búsqueda cancelada.", "Search cancelled.");
            }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception
                or ArgumentException or HttpRequestException or System.Text.Json.JsonException)
            {
                GD.Print($"Video search failed: {error.Message}");
                if (IsInstanceValid(status))
                    status.Text = T($"La búsqueda falló: {error.Message}", $"The search failed: {error.Message}");
            }
            finally
            {
                if (IsInstanceValid(cancel) && search == generation)
                {
                    cancel.Disabled = true;
                    running = null;
                    UpdateButtons();
                }
            }
        }

        string Line(VideoCandidate candidate)
        {
            var parts = new List<string> { (chosen.Contains(candidate.Id) ? "✓ " : "") + candidate.Title, VideoKindName(candidate.Kind) };
            if (candidate.DurationMs is > 0)
                parts.Add(MusicTime(candidate.DurationMs.Value));
            if (candidate.Channel.Length > 0)
                parts.Add(candidate.Channel);
            if (existing.Contains(candidate.Source))
                parts.Add(T("ya añadido", "already added"));
            return string.Join(" · ", parts);
        }

        async void LoadThumbnail(int index, int search)
        {
            if (candidates[index].Thumbnail is not { } url)
                return;
            byte[]? bytes;
            try { bytes = await YouTube.Backend.ImageAsync(url, CancellationToken.None); }
            catch (Exception error) when (error is IOException or HttpRequestException or TaskCanceledException) { return; }
            if (!IsInstanceValid(results) || search != generation || index >= results.ItemCount || VideoThumbnail(bytes) is not { } icon)
                return;
            results.SetItemIcon(index, icon);
            ShowPicture();
        }

        void ShowPicture()
        {
            var selected = results.GetSelectedItems();
            picture.Texture = selected.Length > 0 && selected[0] < results.ItemCount ? results.GetItemIcon(selected[0]) : null;
            picture.Visible = picture.Texture is not null;
        }

        void ShowCandidate()
        {
            UpdateButtons();
            ShowPicture();
            if (Current() is not { } candidate)
            {
                detail.Text = "";
                return;
            }
            var lines = new List<string> { candidate.Title, T($"Tipo: {VideoKindName(candidate.Kind)}", $"Kind: {VideoKindName(candidate.Kind)}") };
            if (candidate.Channel.Length > 0)
                lines.Add(T($"Canal: {candidate.Channel}", $"Channel: {candidate.Channel}"));
            if (candidate.DurationMs is > 0)
                lines.Add(T($"Duración: {MusicTime(candidate.DurationMs.Value)}", $"Length: {MusicTime(candidate.DurationMs.Value)}"));
            lines.Add(T($"Búsqueda: {candidate.Query}", $"Search: {candidate.Query}"));
            lines.Add(candidate.Url);
            detail.Text = string.Join("\n", lines);
        }

        void UpdateButtons()
        {
            var candidate = Current();
            choose.Disabled = preview.Disabled = candidate is null;
            choose.Text = candidate is not null && chosen.Contains(candidate.Id) ? T("Quitar de elegidos", "Unchoose") : T("Elegir", "Choose");
            add.Disabled = chosen.Count == 0;
        }

        void Toggle()
        {
            if (Current() is not { } candidate)
                return;
            if (!chosen.Remove(candidate.Id))
                chosen.Add(candidate.Id);
            int index = candidates.IndexOf(candidate);
            results.SetItemText(index, Line(candidate));
            UpdateButtons();
        }

        void Preview()
        {
            if (Current() is not { } candidate)
                return;
            var video = new GameVideo(0, game.Id, candidate.Title, candidate.Kind, candidate.Source, candidate.Channel, candidate.DurationMs ?? 0, null, null, null, 0);
            PlayVideo(active, video, VideoSurface.Window, preview, closed: () =>
            {
                if (IsInstanceValid(results))
                    results.GrabFocus();
            });
        }

        void ConfirmAdd()
        {
            var picked = candidates.Where(candidate => chosen.Contains(candidate.Id)).ToArray();
            var fresh = picked.Where(candidate => !existing.Contains(candidate.Source)).ToArray();
            if (picked.Length == 0)
                return;
            string question = fresh.Length == 0
                ? T("Los vídeos elegidos ya están en este juego.", "The chosen videos are already in this game.")
                : T($"¿Añadir {fresh.Length} vídeo(s) a «{game.Title}»?{(picked.Length > fresh.Length ? $" {picked.Length - fresh.Length} ya estaba(n) y no se duplican." : "")} Se reproducirán por streaming hasta que los descargues.",
                    $"Add {fresh.Length} video(s) to \"{game.Title}\"?{(picked.Length > fresh.Length ? $" {picked.Length - fresh.Length} were already there and are not duplicated." : "")} They stream until you download them.");
            ConfirmMusic(add, "VideoAddConfirm", question, async () =>
            {
                long last = 0;
                foreach (var candidate in fresh)
                {
                    byte[]? thumbnail = null;
                    if (candidate.Thumbnail is { } url)
                        try { thumbnail = await YouTube.Backend.ImageAsync(url, CancellationToken.None); }
                        catch (Exception error) when (error is IOException or HttpRequestException or TaskCanceledException) { }
                    last = _database.Videos.Add(game.Id, candidate.Title, candidate.Kind, candidate.Source, candidate.Channel, candidate.DurationMs ?? 0, thumbnail);
                    existing.Add(candidate.Source);
                }
                GD.Print($"Videos added: {fresh.Length}");
                ShowGameVideos(active, game, returnTo, last);
            });
        }
    }

    // ---- Player --------------------------------------------------------------------------------------------------

    /// <summary>
    /// Plays a video. Back stops it; at its end the player closes and the interface returns to the selected game.
    /// <paramref name="region"/> gives the XMB stage for the embedded surface, and <paramref name="television"/> receives
    /// the picture for the Shelf television (null when the player closes).
    /// </summary>
    private void PlayVideo(LauncherProfile active, GameVideo video, VideoSurface surface, Control? opener, Func<Rect2>? region = null,
        Action<Texture2D?>? television = null, Action? closed = null, bool rememberGrid = false)
    {
        var preferences = _database.GetVideoPreferences(active.Id);
        var previousBack = _back;
        var previousInspect = _inspect;
        var previousOptions = _viewOptions;
        bool previousShortcut = _interfaceShortcut;
        var focus = GetViewport().GuiGetFocusOwner() ?? opener;
        var original = surface;
        bool open = true;
        var layer = new CanvasLayer { Name = "VideoPlayerLayer", Layer = 40 };
        AddChild(layer);
        var root = new Control { Name = "VideoPlayer", MouseFilter = MouseFilterEnum.Ignore };
        layer.AddChild(root);
        var backdrop = new ColorRect { Name = "VideoBackdrop", Color = new Color(0, 0, 0, 0.78f) };
        root.AddChild(backdrop);
        var frame = new PanelContainer { Name = "VideoFrame" };
        var frameStyle = new StyleBoxFlat { BgColor = new Color(0.03f, 0.03f, 0.04f, 0.92f), ContentMarginLeft = 10, ContentMarginRight = 10,
            ContentMarginTop = 8, ContentMarginBottom = 8 };
        frameStyle.SetCornerRadiusAll(8);
        frame.AddThemeStyleboxOverride("panel", frameStyle);
        root.AddChild(frame);
        var column = new VBoxContainer();
        frame.AddChild(column);
        var heading = new Label { Name = "VideoTitle", Text = video.Title, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true };
        column.AddChild(heading);
        var picture = new TextureRect
        {
            Name = "VideoPicture", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(160, 90), MouseFilter = MouseFilterEnum.Stop
        };
        column.AddChild(picture);
        var status = new Label { Name = "VideoStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        column.AddChild(status);
        var progress = new HSlider { Name = "VideoProgress", MinValue = 0, MaxValue = 1, Step = 0.001, FocusMode = FocusModeEnum.None,
            AccessibilityName = T("Posición", "Position") };
        column.AddChild(progress);
        // The controls wrap onto a second line in a narrow panel, such as the one beside the Shelf's television.
        var controls = new HFlowContainer { Name = "VideoControls" };
        column.AddChild(controls);
        Button Control(string name, string text, string tip, Action pressed)
        {
            var button = new Button { Name = name, Text = text, TooltipText = tip, AccessibilityName = tip };
            button.Pressed += pressed;
            controls.AddChild(button);
            return button;
        }
        Button full = null!;
        Label time = null!;
        bool dragging = false, ended = false;
        float chrome = 1;
        Button toggle = null!;
        toggle = Control("VideoToggle", "⏸", T("Pausa o reproducir", "Pause or play"), TogglePlay);
        Control("VideoBack10", "⏪ 10 s", T("Atrás 10 segundos", "Back 10 seconds"), () => _video.SeekBy(-10_000));
        Control("VideoForward10", "10 s ⏩", T("Adelante 10 segundos", "Forward 10 seconds"), () => _video.SeekBy(10_000));
        full = Control("VideoFullScreen", "⛶", T("Pantalla completa", "Full screen"), () => SetSurface(surface == VideoSurface.FullScreen ? original : VideoSurface.FullScreen));
        Control("VideoStop", "⏹", T("Detener y volver", "Stop and return"), () => Close());
        time = new Label { Name = "VideoTime", SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Right };
        controls.AddChild(time);
        progress.DragStarted += () => dragging = true;
        progress.DragEnded += changed =>
        {
            dragging = false;
            if (_video.LengthMs > 0)
                _video.SeekBy((long)(progress.Value * _video.LengthMs) - _video.PositionMs);
        };
        picture.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
            {
                if (click.DoubleClick)
                    full.EmitSignal(BaseButton.SignalName.Pressed);
                else
                    TogglePlay();
                picture.AcceptEvent();
            }
        };

        _back = Close;
        _inspect = null;
        _viewOptions = null;
        _interfaceShortcut = false;
        _video.Volume = preferences.Volume;
        _video.Changed += Changed;
        _video.Finished += Ended;
        GetViewport().SizeChanged += Layout;
        GetTree().ProcessFrame += Tick;
        SetSurface(surface);
        _video.Play(video, preferences.Height);
        toggle.GrabFocus();
        GD.Print($"Video player opened: {surface}");
        return;

        // R11: at the end the player stays; Confirm plays the video again.
        void TogglePlay()
        {
            if (!ended)
            {
                _video.Toggle();
                return;
            }
            ended = false;
            _video.Play(video, preferences.Height);
            Changed();
        }

        // The controls fade away after a while without input, except in the window, where the picture is framed anyway.
        void Chrome(float alpha)
        {
            if (Math.Abs(chrome - alpha) < 0.001f)
                return;
            chrome = alpha;
            foreach (var part in new CanvasItem[] { heading, status, progress, controls })
                part.Modulate = part.Modulate with { A = alpha };
            frame.SelfModulate = frame.SelfModulate with { A = picture.Visible ? 1 : alpha };
        }

        void SetSurface(VideoSurface next)
        {
            surface = next;
            full.Text = surface == VideoSurface.FullScreen ? "🗗" : "⛶";
            full.TooltipText = surface == VideoSurface.FullScreen ? T("Salir de pantalla completa", "Leave full screen") : T("Pantalla completa", "Full screen");
            backdrop.Visible = surface is VideoSurface.Window or VideoSurface.FullScreen;
            backdrop.Color = surface == VideoSurface.FullScreen ? Colors.Black : new Color(0, 0, 0, 0.78f);
            backdrop.MouseFilter = backdrop.Visible ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
            bool outside = surface is VideoSurface.Television or VideoSurface.Background;
            picture.Visible = !outside;
            heading.Visible = surface != VideoSurface.FullScreen;
            // Over the XMB the controls keep its look: white text on the waves, without a panel.
            frame.AddThemeStyleboxOverride("panel", surface == VideoSurface.Background ? new StyleBoxEmpty() : frameStyle);
            television?.Invoke(outside ? _video.Texture : null);
            chrome = -1;
            Chrome(1);
            Layout();
        }

        void Layout()
        {
            if (!IsInstanceValid(root))
                return;
            var size = GetViewport().GetVisibleRect().Size;
            root.Size = size;
            backdrop.Size = size;
            Rect2 area = surface switch
            {
                VideoSurface.FullScreen => new Rect2(Vector2.Zero, size),
                VideoSurface.Embedded when region?.Invoke() is { } stage && stage.Size.X > 100 && stage.Size.Y > 80 => stage,
                // Beside the television when the Shelf says where; otherwise along the bottom.
                VideoSurface.Television when region?.Invoke() is { } beside && beside.Size.X > 100 => beside,
                VideoSurface.Television => new Rect2(new Vector2(size.X * 0.2f, size.Y - 120), new Vector2(size.X * 0.6f, 110)),
                VideoSurface.Background => new Rect2(new Vector2(size.X * 0.52f, size.Y - 200), new Vector2(size.X * 0.44f, 120)),
                _ => new Rect2(size * 0.12f, size * 0.76f)
            };
            frame.Position = area.Position;
            frame.Size = area.Size;
            frame.CustomMinimumSize = Vector2.Zero;
        }

        void Changed()
        {
            if (!IsInstanceValid(root))
                return;
            picture.Texture = _video.Texture;
            if (surface is VideoSurface.Television or VideoSurface.Background)
                television?.Invoke(_video.Texture);
            toggle.Text = ended ? "↻" : _video.Playing || _video.Loading ? "⏸" : "▶";
            toggle.TooltipText = ended ? T("Ver de nuevo", "Watch again") : T("Pausa o reproducir", "Pause or play");
            status.Text = _video.Error is { } error
                ? error switch
                {
                    "missing" => T("El archivo del vídeo ya no existe.", "The video file no longer exists."),
                    "unavailable" or "decoder" => T("No se pudo reproducir el vídeo.", "The video could not be played."),
                    _ => T($"No se pudo reproducir el vídeo: {error}", $"The video could not be played: {error}")
                }
                : ended ? T("Terminado · Confirmar para verlo de nuevo", "Finished · Confirm to watch it again")
                : _video.Loading ? T("Cargando…", "Loading…")
                : _video.Local ? VideoKindName(video.Kind)
                : $"{VideoKindName(video.Kind)} · YouTube · {VideoQuality.Describe(_video.Height)}";
        }

        void Tick()
        {
            if (!IsInstanceValid(root) || !open)
                return;
            long length = _video.LengthMs;
            if (!dragging)
                progress.Value = length > 0 ? Math.Clamp(_video.PositionMs / (double)length, 0, 1) : 0;
            time.Text = $"{MusicTime(_video.PositionMs)} / {MusicTime(length)}";
            bool hides = surface is VideoSurface.Television or VideoSurface.Background or VideoSurface.FullScreen;
            bool idle = Time.GetTicksMsec() - _lastInputMs > VideoControlsHideSeconds * 1000;
            Chrome(hides && idle && _video.Playing ? 0 : 1);
        }

        void Ended()
        {
            // R11: the player stays on its last picture; the music that paused for the video continues.
            GD.Print("Video finished; the player stays.");
            ended = true;
            _music.ResumeAfterVideo();
            Changed();
            Chrome(1);
            if (IsInstanceValid(toggle) && toggle.IsInsideTree())
                toggle.GrabFocus();
        }

        void Close()
        {
            if (!open)
                return;
            open = false;
            _video.Changed -= Changed;
            _video.Finished -= Ended;
            GetViewport().SizeChanged -= Layout;
            GetTree().ProcessFrame -= Tick;
            double measured = _video.Local ? 0 : _video.MeasuredBitsPerSecond;
            _video.Stop();
            television?.Invoke(null);
            var saved = _database.GetVideoPreferences(active.Id);
            if (measured > 0)
                saved = saved with { MeasuredBitsPerSecond = measured };
            // The full-screen choice is remembered per interface.
            if (rememberGrid)
                saved = saved with { GridFullScreen = surface == VideoSurface.FullScreen };
            if (original is VideoSurface.Embedded or VideoSurface.Background)
                saved = saved with { XmbFullScreen = surface == VideoSurface.FullScreen };
            _database.SaveVideoPreferences(active.Id, saved);
            layer.QueueFree();
            _back = previousBack;
            _inspect = previousInspect;
            _viewOptions = previousOptions;
            _interfaceShortcut = previousShortcut;
            GD.Print("Video player closed.");
            if (focus is not null && IsInstanceValid(focus) && focus.IsInsideTree())
                focus.GrabFocus();
            closed?.Invoke();
        }
    }
}
