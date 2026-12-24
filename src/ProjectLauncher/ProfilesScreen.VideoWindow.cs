using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The window of a game's videos (look «Visor simple» of the canvas approved 2026-12-23), shared by every interface:
/// «Vídeos» only chooses what to watch; «Gestionar vídeos» downloads, renames, sorts and removes; «Añadir vídeos» looks on
/// YouTube, reads a link or takes a file; and the preferences. It is one window with four views: Back goes up through them.
/// </summary>
public partial class ProfilesScreen
{
    private enum VideoView { Watch, Manage, Add, Preferences }

    /// <summary>What the window remembers between its views, and while the player takes its place.</summary>
    private sealed class VideoBox(VideoView root)
    {
        /// <summary>The view that closes the window with Back.</summary>
        public VideoView Root { get; set; } = root;
        public VideoView View { get; set; } = root;
        public long Selected { get; set; }
        public bool Changed { get; set; }
        public string Status { get; set; } = "";
        public CancellationTokenSource? Downloading { get; set; }
        /// <summary>Updates the view on show, if it has something to update.</summary>
        public Action? Refresh { get; set; }

        public int Source { get; set; }
        public int Kind { get; set; }
        public string? Query { get; set; }
        public string? SearchStatus { get; set; }
        public CancellationTokenSource? Searching { get; set; }
        public int Generation { get; set; }
        public int Result { get; set; }
        public List<VideoCandidate> Found { get; } = [];
        public HashSet<string> Chosen { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, Texture2D> Pictures { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>The game's videos to play at once. Nothing plays until the user chooses.</summary>
    /// <param name="refresh">Runs when the window closes after a change in the videos.</param>
    private void ShowVideoPicker(LauncherProfile active, GameEntry game, Control opener, Action<GameVideo> play, Action refresh) =>
        ShowVideoBox(active, game, new VideoBox(VideoView.Watch), opener, play, changed =>
        {
            if (changed)
                refresh();
        });

    private void ShowGameVideos(LauncherProfile active, GameEntry game, Action returnTo, long select = 0) =>
        ShowVideoBox(active, game, new VideoBox(VideoView.Manage) { Selected = select }, GetViewport().GuiGetFocusOwner(), null, _ => returnTo());

    private void ShowVideoSearch(LauncherProfile active, GameEntry game, Action returnTo) =>
        ShowVideoBox(active, game, new VideoBox(VideoView.Add), GetViewport().GuiGetFocusOwner(), null, _ => returnTo());

    private void ShowVideoPreferences(LauncherProfile active, Control opener, Action saved) =>
        ShowVideoBox(active, null, new VideoBox(VideoView.Preferences), opener, null, _ => saved());

    private void ShowVideoBox(LauncherProfile active, GameEntry? game, VideoBox state, Control? opener, Action<GameVideo>? play, Action<bool> closed)
    {
        var (window, ui, board) = CreatePrismWindow("VideoWindow", T("Vídeos", "Videos"), opener, back: _display.HighContrast ? new Color(0, 0, 0, 0.8f) : new Color(13 / 255f, 9 / 255f, 26 / 255f, 0.55f));
        var videos = new List<GameVideo>();
        Control? first = null;
        // The interface shows through it, blurred.
        window.Dialog.SetMeta(PrismBlurMeta, true);
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        board.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var box = ui.Panel(ui.Window, 26, 2, ui.Stroke, 36, 32);
        box.Name = "Box";
        box.CustomMinimumSize = ui.V(1300, 800);
        center.AddChild(box);
        var column = ui.Column(24, "BoxColumn");
        box.AddChild(column);

        // ---- Header ----
        var header = ui.Row(12, "VideoHeader");
        column.AddChild(header);
        if (game is not null)
            header.AddChild(GamePicture(ui, game.Id, 50, 74, 8, 128));
        var names = ui.Column(0);
        names.Alignment = BoxContainer.AlignmentMode.Center;
        SetWide(names);
        header.AddChild(ui.Inset(names, game is null ? 0 : 8, 0, 0, 0));
        SetWide(names.GetParent<Control>());
        var title = ui.Label("", 34, 700, line: 44, cut: true, name: "VideoBoxTitle");
        names.AddChild(title);
        if (game is not null)
            names.AddChild(ui.Label(game.Title, 19, 400, ui.Dim, 27, cut: true));
        var tools = ui.Row(12, "VideoTools");
        header.AddChild(tools);
        var body = ui.Column(0, "VideoBody");
        body.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.AddChild(body);

        var hints = PrismHintRow(ui, "VideoHints");
        ui.Pin(board, hints, 72, null, 72, 32);
        PrismWindowHints(window.Dialog, hints, (confirm, back) =>
            [new(confirm, state.View == VideoView.Watch ? T("Reproducir", "Play") : T("Confirmar", "Confirm"), null), new(back, state.View == state.Root ? T("Cerrar", "Close") : T("Volver", "Back"), Back)]);

        AddFinish(window, ui, () => (state.View == VideoView.Add ? body.FindChild("VideoAddChosen", true, false) as Button : null, T("Añadir", "Add")));

        // The player takes the place of the window, which comes back as it was.
        bool playing = false;
        _windowBack[window.Dialog.GetInstanceId()] = () =>
        {
            if (state.View == state.Root)
                return false;
            Back();
            return true;
        };
        window.Dialog.PopupHide += () =>
        {
            state.Refresh = null;
            if (playing)
                return;
            state.Downloading?.Cancel();
            state.Searching?.Cancel();
        };
        // A game without videos has nothing to watch: the window opens where they are added.
        if (state.View == VideoView.Watch && _database.Videos.List(game!.Id).Count == 0)
            state.View = state.Root = VideoView.Manage;
        Show(state.View);
        OpenPrismPage(window, first!, () =>
        {
            if (!playing)
                closed(state.Changed);
        });

        void Back()
        {
            if (state.View == state.Root)
                window.Dialog.Hide();
            else
            {
                state.Searching?.Cancel();
                Show(state.View is VideoView.Add or VideoView.Preferences ? VideoView.Manage : VideoView.Watch);
                first?.GrabFocus();
            }
        }

        void Go(VideoView view)
        {
            Show(view);
            first?.GrabFocus();
        }

        void Show(VideoView view)
        {
            state.View = view;
            state.Refresh = null;
            if (game is not null)
            {
                videos.Clear();
                videos.AddRange(_database.Videos.List(game.Id));
                if (videos.All(video => video.Id != state.Selected))
                    state.Selected = videos.FirstOrDefault()?.Id ?? 0;
            }
            foreach (var host in new Container[] { tools, body })
                foreach (var child in host.GetChildren())
                {
                    host.RemoveChild(child);
                    child.QueueFree();
                }
            title.Text = view switch
            {
                VideoView.Watch => T("Vídeos", "Videos"),
                VideoView.Manage => T("Gestionar vídeos", "Manage videos"),
                VideoView.Add => T("Añadir vídeos", "Add videos"),
                _ => T("Preferencias de vídeo", "Video preferences")
            };
            switch (view)
            {
                case VideoView.Watch: BuildWatch(); break;
                case VideoView.Manage: BuildManage(); break;
                case VideoView.Add: BuildAdd(); break;
                default: BuildPreferences(); break;
            }
            RefreshInputHints();
        }

        Button Tool(string name, string text, string icon, Action run, bool main = false)
        {
            var button = ui.Button(name, text, icon, main ? PrismButton.Main : PrismButton.Plain, 56);
            button.Pressed += run;
            tools.AddChild(button);
            return button;
        }

        Button Close()
        {
            var close = Tool("VideoClose", "", "prism-close", window.Dialog.Hide);
            close.CustomMinimumSize = new Vector2(ui.Ph(56), ui.Ph(56));
            close.TooltipText = close.AccessibilityName = T("Cerrar", "Close");
            return close;
        }

        // «Volver» to the view above, or the cross on the first one.
        Button Up(string text) => state.View == state.Root ? Close() : Tool("VideoBack", text, "prism-back", Back);

        void Play(GameVideo video)
        {
            // After a change the interface behind is out of date: the player is the common one and the window comes back.
            if (play is not null && !state.Changed)
            {
                window.Dialog.Hide();
                play(video);
                return;
            }
            Watch(video, _database.GetVideoPreferences(active.Id).GridFullScreen ? VideoSurface.FullScreen : VideoSurface.Window);
        }

        void Watch(GameVideo video, VideoSurface surface)
        {
            playing = true;
            var under = _interfaceBrowser;
            window.Dialog.Hide();
            PlayVideo(active, video, surface, opener, closed: () =>
            {
                if (_interfaceBrowser == under)
                    ShowVideoBox(active, game, state, opener, play, closed);
            });
        }

        // ---- The chosen video, large ----
        (PrismCard Card, Action<GameVideo> Show) Hero(float width, float height, float titleSize, Container parent)
        {
            var card = new PrismCard("VideoPlay") { CustomMinimumSize = ui.V(width, height), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            ui.Paint(card, Colors.Transparent, null, ui.Text, 18, 0, 0, 0);
            parent.AddChild(card);
            var clip = new Panel { ClipChildren = CanvasItem.ClipChildrenMode.AndDraw, MouseFilter = MouseFilterEnum.Ignore };
            clip.AddThemeStyleboxOverride("panel", ui.Box(ui.PanelMid, 18));
            card.AddChild(clip);
            clip.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            var facets = new PrismFacets(ui, 2, 2).Face(ui.Badge, 1, 1, 0, 0, 2, 0).Face(ui.Contrast ? ui.PanelDark : new Color("#261C4A"), 1, 1, 2, 0, 2, 2, 1, 2);
            clip.AddChild(facets);
            facets.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            // A video without a picture shows the cover of the game.
            float tall = height * 0.9f, wide = tall * 263 / 395;
            var cover = ui.At(card, GamePicture(ui, game!.Id, wide, tall, 12, 420), (width - wide) / 2, (height - tall) / 2, wide, tall);
            var picture = new PrismPicture(ui, null, 0, 0, 18, Colors.Transparent) { Name = "VideoPlayPicture" };
            card.AddChild(picture);
            picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            ui.At(card, new PrismHex(ui, 104, 118) { Whole = true, Fill = ui.Main, Icon = "prism-triangle", IconSize = 48, IconColor = ui.Ink }, (width - 104) / 2, (height - 118) / 2, 104, 118);
            var time = TimeTag(card, 14, 14, 12, 8, 18, 32);
            parent.AddChild(ui.Gap(titleSize > 28 ? 20 : 18));
            var name = ui.Label("", titleSize, 700, line: titleSize + 10, cut: true, name: "VideoTitle");
            parent.AddChild(name);
            var about = ui.Label("", titleSize > 28 ? 19 : 18, 400, ui.Dim, titleSize > 28 ? 27 : 26, cut: true, name: "VideoDetail");
            parent.AddChild(about);
            return (card, video =>
            {
                var shown = VideoThumbnail(video.Thumbnail, 960);
                picture.Show(shown);
                picture.Visible = shown is not null;
                cover.Visible = shown is null;
                time.Text = MusicTime(video.DurationMs);
                time.GetParent<Control>().Visible = video.DurationMs > 0;
                name.Text = video.Title;
                about.Text = Kinds(video) + (video.Channel.Length > 0 ? " · " + video.Channel : "");
                card.AccessibilityName = T($"Reproducir {video.Title}", $"Play {video.Title}");
            });
        }

        string Kinds(GameVideo video) => VideoKindName(video.Kind) + " · " + VideoWhere(video);

        // The length of a video on the corner of its picture.
        Label TimeTag(Control parent, float right, float bottom, float pad, float radius, float size, float height)
        {
            var tag = ui.Panel(ui.Back, radius, 0, null, pad);
            tag.CustomMinimumSize = new Vector2(0, ui.Ph(height));
            ui.Pin(parent, tag, null, null, right, bottom);
            var label = ui.Label("", size, 700);
            tag.AddChild(label);
            return label;
        }

        (PrismCard Row, PrismPicture Picture) VideoRow(string name, string text, string about, long length, Texture2D? thumbnail, float width, float height, float size, PrismTick? tick)
        {
            var row = new PrismCard(name) { AccessibilityName = $"{text}. {about}" };
            row.Pad(ui, tick is null ? 10 : 14, tick is null ? 10 : 8, 14, tick is null ? 10 : 8);
            var line = ui.Row(16);
            row.Content.AddChild(line);
            if (tick is not null)
                line.AddChild(tick);
            var picture = new PrismPicture(ui, thumbnail, width, height, 10, ui.Badge) { Name = "Picture", SizeFlagsVertical = SizeFlags.ShrinkCenter };
            line.AddChild(picture);
            if (thumbnail is null && game is not null && tick is null)
                RequestGameArt(null, game.Id, [ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Icon], 256, (texture, _) =>
                {
                    if (IsInstanceValid(picture) && texture is not null)
                        picture.Show(texture);
                });
            var time = TimeTag(picture, 6, 6, 7, 6, 14, 22);
            time.Text = MusicTime(length);
            time.GetParent<Control>().Visible = length > 0;
            var texts = ui.Column(3);
            texts.Alignment = BoxContainer.AlignmentMode.Center;
            SetWide(texts);
            line.AddChild(texts);
            var caption = ui.Label(text, size, 700, line: 27, wrap: true);
            caption.MaxLinesVisible = 2;
            caption.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            texts.AddChild(caption);
            texts.AddChild(ui.Label(about, 16, 400, ui.Dim, 23, cut: true, name: "About"));
            return (row, picture);
        }

        void MarkRow(PrismCard row, bool on) => ui.Paint(row, on ? ui.Picked : ui.Card, on ? ui.Main : ui.EdgeLow, ui.Text, 16);

        // The list of the videos; the one with the focus is the one shown large.
        List<PrismCard> VideoList(Container parent, Action<GameVideo> show)
        {
            var scroll = ui.Scroll("VideoListScroll", bar: false);
            parent.AddChild(ScrollRoom(ui, scroll));
            var list = ui.Column(12, "VideoList");
            var inset = ui.Inset(list, 6, 6, 6, 6);
            SetWide(inset);
            scroll.AddChild(inset);
            var rows = new List<PrismCard>();
            for (int index = 0; index < videos.Count; index++)
            {
                int at = index;
                var (row, _) = VideoRow($"VideoItem{index}", videos[index].Title, Kinds(videos[index]), videos[index].DurationMs, VideoThumbnail(videos[index].Thumbnail, 320), 130, 74, 20, null);
                row.FocusEntered += () =>
                {
                    state.Selected = videos[at].Id;
                    for (int other = 0; other < rows.Count; other++)
                        MarkRow(rows[other], other == at);
                    show(videos[at]);
                };
                row.Pressed += () => Play(videos[at]);
                MarkRow(row, videos[index].Id == state.Selected);
                list.AddChild(row);
                rows.Add(row);
            }
            LinkFocus(rows, vertical: true);
            return rows;
        }

        int Chosen() => Math.Max(0, videos.FindIndex(video => video.Id == state.Selected));

        // ---- «Vídeos»: only what to watch ----
        void BuildWatch()
        {
            var manage = Tool("VideoManage", T("Gestionar vídeos", "Manage videos"), "edit", () => Go(VideoView.Manage));
            var close = Close();
            bool one = videos.Count == 1;
            var parts = ui.Row(one ? 0 : 32);
            parts.Alignment = BoxContainer.AlignmentMode.Center;
            parts.SizeFlagsVertical = SizeFlags.ExpandFill;
            body.AddChild(parts);
            var left = ui.Column(0);
            left.CustomMinimumSize = ui.V(one ? 960 : 780, 0);
            parts.AddChild(left);
            var (hero, show) = one ? Hero(960, 540, 30, left) : Hero(780, 439, 30, left);
            hero.Pressed += () => Play(videos[Chosen()]);
            show(videos[Chosen()]);
            if (one)
            {
                SetFocusRows(null, [manage, close], [hero]);
                first = hero;
                return;
            }
            var rows = VideoList(parts, show);
            LinkFocus([manage, close], vertical: false);
            foreach (var control in new[] { manage, close })
                control.FocusNeighborBottom = control.GetPathTo(rows[Chosen()]);
            rows[0].FocusNeighborTop = rows[0].GetPathTo(manage);
            hero.FocusNeighborTop = hero.GetPathTo(manage);
            foreach (var row in rows)
            {
                row.FocusNeighborLeft = row.GetPathTo(hero);
                row.FocusNeighborRight = row.GetPathTo(row);
                row.FocusEntered += () => hero.FocusNeighborRight = hero.GetPathTo(row);
            }
            hero.FocusNeighborRight = hero.GetPathTo(rows[Chosen()]);
            hero.FocusNeighborLeft = hero.FocusNeighborBottom = hero.GetPathTo(hero);
            first = rows[Chosen()];
        }

        // ---- «Gestionar vídeos» ----
        void BuildManage()
        {
            if (videos.Count == 0)
                state.Root = VideoView.Manage;
            var add = Tool("VideoAdd", T("Añadir vídeos", "Add videos"), "plus", () => Go(VideoView.Add), main: true);
            var settings = Tool("VideoSettings", T("Preferencias", "Preferences"), "settings", () => Go(VideoView.Preferences));
            var up = Up(T("Vídeos", "Videos"));
            var parts = ui.Row(28);
            parts.SizeFlagsVertical = SizeFlags.ExpandFill;
            body.AddChild(parts);
            var status = ui.Label(state.Status, 17, 500, ui.Soft, 24, wrap: true, name: "VideoListStatus");
            if (videos.Count == 0)
            {
                var empty = ui.Column(0, "VideoListEmpty");
                empty.Alignment = BoxContainer.AlignmentMode.Center;
                SetWide(empty);
                parts.AddChild(empty);
                empty.AddChild(new PrismHex(ui, 200, 232) { Faceted = true, Frame = 9, Icon = "video", IconSize = 80, IconColor = ui.Main, SizeFlagsHorizontal = SizeFlags.ShrinkCenter });
                empty.AddChild(ui.Gap(28));
                empty.AddChild(ui.Label(T("Todavía no hay vídeos", "No videos yet"), 34, 700, line: 44, align: HorizontalAlignment.Center));
                empty.AddChild(ui.Gap(8));
                status.Text = state.Status.Length > 0 ? state.Status : T("Búscalos en YouTube, que deja fuera los gameplays, o añade un enlace o un archivo.",
                    "Find them on YouTube, which leaves gameplay out, or add a link or a file.");
                status.HorizontalAlignment = HorizontalAlignment.Center;
                ui.Style(status, 20, 400, 30);
                empty.AddChild(status);
                LinkFocus([add, settings, up], vertical: false);
                first = add;
                return;
            }
            var left = ui.Column(0);
            left.CustomMinimumSize = ui.V(740, 0);
            left.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            parts.AddChild(left);
            var (hero, show) = Hero(740, 416, 28, left);
            hero.Pressed += () => Play(videos[Chosen()]);
            left.AddChild(PrismUi.Spring(true));
            left.AddChild(status);
            left.AddChild(ui.Gap(10));
            var actions = ui.Row(10, "VideoActions");
            left.AddChild(actions);
            Button Action(string name, string text, string icon, Action run)
            {
                var button = ui.Button(name, text, icon, height: 56, size: 18, padLeft: 16, padRight: 16);
                button.Pressed += run;
                actions.AddChild(button);
                return button;
            }
            var download = Action("VideoDownload", T("Descargar", "Download"), "download", () =>
            {
                if (state.Downloading is { } running)
                    running.Cancel();
                else
                    Download(videos[Chosen()]);
            });
            var kind = Action("VideoKind", T("Cambiar tipo", "Change kind"), "layers", () => ChangeKind(videos[Chosen()]));
            var rename = Action("VideoRename", T("Renombrar", "Rename"), "text", () => Rename(videos[Chosen()]));
            var remove = Action("VideoRemove", T("Quitar", "Remove"), "trash", () => Remove(videos[Chosen()]));

            void ShowChosen(GameVideo video)
            {
                show(video);
                bool running = state.Downloading is not null;
                download.Text = running ? T("Cancelar", "Cancel") : video.Downloaded ? T("Quitar descarga", "Remove download") : T("Descargar", "Download");
                download.TooltipText = running ? T("Cancelar la descarga en curso", "Cancel the download in progress") : "";
                download.Disabled = !running && !video.IsYouTube;
            }
            var rows = VideoList(parts, video => ShowChosen(video));
            ShowChosen(videos[Chosen()]);
            state.Refresh = () =>
            {
                status.Text = state.Status;
                ShowChosen(videos[Chosen()]);
            };
            LinkFocus([add, settings, up], vertical: false);
            LinkFocus([download, kind, rename, remove], vertical: false);
            foreach (var control in new[] { add, settings, up })
                control.FocusNeighborBottom = control.GetPathTo(rows[Chosen()]);
            foreach (var control in new[] { download, kind, rename, remove })
            {
                control.FocusNeighborTop = control.GetPathTo(hero);
                control.FocusNeighborBottom = control.GetPathTo(control);
            }
            hero.FocusNeighborTop = hero.GetPathTo(add);
            hero.FocusNeighborBottom = hero.GetPathTo(kind);
            hero.FocusNeighborLeft = hero.GetPathTo(hero);
            rows[0].FocusNeighborTop = rows[0].GetPathTo(add);
            rows[^1].FocusNeighborBottom = rows[^1].GetPathTo(remove);
            void Beside(PrismCard row)
            {
                hero.FocusNeighborRight = hero.GetPathTo(row);
                remove.FocusNeighborRight = remove.GetPathTo(row);
            }
            foreach (var row in rows)
            {
                row.FocusNeighborLeft = row.GetPathTo(hero);
                row.FocusNeighborRight = row.GetPathTo(row);
                row.FocusEntered += () => Beside(row);
            }
            Beside(rows[Chosen()]);
            first = rows[Chosen()];
        }

        void Say(string text)
        {
            state.Status = text;
            state.Refresh?.Invoke();
        }

        // The list changed: the view is built again where it was.
        void Changed(string? focus = null)
        {
            state.Changed = true;
            if (!IsInstanceValid(window.Dialog) || !window.Dialog.Visible || state.View != VideoView.Manage)
                return;
            Show(VideoView.Manage);
            ((focus is null ? null : body.FindChild(focus, true, false) as Control) ?? first)?.GrabFocus();
        }

        void Remove(GameVideo video) => ConfirmMusic((Control)body.FindChild("VideoRemove", true, false), "VideoRemoveConfirm", video.IsYouTube
            ? T($"¿Quitar «{video.Title}» de este juego? Su copia descargada se borra si ningún otro juego la usa.",
                $"Remove \"{video.Title}\" from this game? Its downloaded copy is deleted if no other game uses it.")
            : T($"¿Quitar «{video.Title}» de este juego? El archivo no se borra.", $"Remove \"{video.Title}\" from this game? The file is not deleted."), () =>
        {
            DeleteVideoFiles(_database.Videos.Remove(video.Id));
            state.Status = "";
            Changed();
        });

        void ChangeKind(GameVideo video) => ShowShelfActionList((Control)body.FindChild("VideoKind", true, false), [.. Enum.GetValues<VideoKind>().Select(item =>
            ((item == video.Kind ? "✓ " : "") + VideoKindName(item), (Action)(() =>
            {
                _database.Videos.SetKind(video.Id, item);
                Changed("VideoKind");
            })))], "VideoKindChoice", T("Tipo de vídeo", "Video kind"));

        void Rename(GameVideo video)
        {
            var (dialog, content, apply, cancel) = CreatePreferencesDialog("VideoRenameDialog", T("Renombrar vídeo", "Rename video"), (Control)body.FindChild("VideoRename", true, false));
            var field = AddTextField(T("Título", "Title"), video.Title, GameVideoStore.TitleLimit, content);
            field.Name = "VideoRenameField";
            apply.Pressed += () =>
            {
                _database.Videos.Rename(video.Id, field.Text);
                dialog.Hide();
                Changed("VideoRename");
            };
            SetPreferencesFocus(apply, cancel);
            OpenPreferencesDialog(dialog, new Vector2I(560, 220), field);
        }

        async void Download(GameVideo video)
        {
            if (video.YouTubeId is not { } id)
                return;
            if (video.Downloaded)
            {
                DeleteVideoFiles(_database.Videos.RemoveDownload(video.Source));
                state.Status = T($"Se quitó la copia de «{video.Title}»; volverá a reproducirse por streaming.", $"The copy of \"{video.Title}\" was removed; it streams again.");
                Changed("VideoDownload");
                return;
            }
            if (!YouTube.Backend.Available)
            {
                Say(T("Hace falta yt-dlp: instálalo en Música › Importar… › Desde YouTube…", "yt-dlp is needed: install it in Music › Import… › From YouTube…"));
                return;
            }
            var stop = state.Downloading = new CancellationTokenSource();
            var token = stop.Token;
            var preferences = _database.GetVideoPreferences(active.Id);
            int height = preferences.Quality > 0 ? preferences.Quality : 1080;
            string folder = Path.Combine(_dataDirectory, "video-downloads");
            // R14: also listed (and cancellable) in Downloads.
            var activity = _downloadActivity.Start("video", video.Title, "", stop);
            bool done = false;
            try
            {
                Directory.CreateDirectory(folder);
                Say(T($"Descargando «{video.Title}»…", $"Downloading \"{video.Title}\"…"));
                var files = await YouTube.Backend.DownloadVideoAsync(id, Path.Combine(folder, YouTubeMusic.SafeName(video.Title) + " [" + id + "]"), height,
                    // Progress arrives later than the end; once the download is over it must not replace the result.
                    new Progress<double>(value =>
                    {
                        if (state.Downloading == stop)
                        {
                            activity.Report(value);
                            Say(T($"Descargando «{video.Title}»: {value:P0}", $"Downloading \"{video.Title}\": {value:P0}"));
                        }
                    }), token);
                // A file outside the downloads folder is never recorded (yt-dlp output is not trusted blindly).
                string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
                if (!Path.GetFullPath(files.Video).StartsWith(root, StringComparison.OrdinalIgnoreCase)
                    || (files.Audio is { } audio && !Path.GetFullPath(audio).StartsWith(root, StringComparison.OrdinalIgnoreCase)))
                    throw new YouTubeException("The download was saved outside the launcher's folder.");
                _database.Videos.SetDownload(video.Source, files.Video, files.Audio);
                activity.Complete();
                done = true;
                GD.Print($"Video download finished: {video.Title}");
                // A discreet notice, wherever the user is by then.
                ShowToast("VideoDownloadToast", VideoThumbnail(video.Thumbnail), T("Descarga completada", "Download finished"), video.Title, "download");
                state.Status = T($"«{video.Title}» se guardó ({VideoQuality.Describe(files.Height)}) y ya se ve sin conexión.",
                    $"\"{video.Title}\" was saved ({VideoQuality.Describe(files.Height)}) and now plays offline.");
            }
            catch (OperationCanceledException)
            {
                activity.Fail("", cancelled: true);
                state.Status = T("Descarga cancelada.", "Download cancelled.");
            }
            catch (Exception error) when (error is YouTubeException or IOException or UnauthorizedAccessException or InvalidOperationException
                or System.ComponentModel.Win32Exception or Microsoft.Data.Sqlite.SqliteException)
            {
                GD.Print($"Video download failed: {error.Message}");
                activity.Fail(error.Message);
                state.Status = T($"La descarga falló: {error.Message}", $"The download failed: {error.Message}");
            }
            finally
            {
                state.Downloading = null;
                if (done && state.Refresh is not null)
                    Changed(window.Dialog.Visible ? window.Dialog.GuiGetFocusOwner()?.Name.ToString() : null);
                else
                    state.Refresh?.Invoke();
            }
        }

        // ---- «Añadir vídeos» ----
        void BuildAdd()
        {
            var up = Up(T("Gestionar vídeos", "Manage videos"));
            var queries = VideoQueries.For(game!, _database.Metadata.GetDetails(game!.Id), _language);
            var parts = ui.Row(32);
            parts.SizeFlagsVertical = SizeFlags.ExpandFill;
            body.AddChild(parts);
            var left = ui.Column(22);
            left.CustomMinimumSize = ui.V(480, 0);
            left.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            parts.AddChild(left);
            var (sources, sourceFlow) = ChipGroup(ui, T("De dónde", "From where"), "VideoSources");
            left.AddChild(sources);
            var sourceChips = new List<Button>();
            string[] sourceNames = ["YouTube", T("Enlace", "Link"), T("Archivo", "File")];
            for (int index = 0; index < sourceNames.Length; index++)
            {
                int own = index;
                var chip = ui.Chip($"VideoSource{index}", sourceNames[index], state.Source == index);
                chip.Pressed += () =>
                {
                    if (state.Source == own)
                        return;
                    state.Source = own;
                    state.SearchStatus = null;
                    state.Searching?.Cancel();
                    Show(VideoView.Add);
                    ((Control)body.FindChild($"VideoSource{own}", true, false)).GrabFocus();
                };
                sourceFlow.AddChild(chip);
                sourceChips.Add(chip);
            }
            string usual = state.Source switch
            {
                0 => T("Los gameplays quedan fuera. Nada se añade sin tu confirmación.", "Gameplay is left out. Nothing is added without your confirmation."),
                1 => T("Un vídeo de YouTube, no una lista.", "A YouTube video, not a playlist."),
                _ => T("El archivo se queda donde está.", "The file stays where it is.")
            };
            var line = ui.Row(12);
            left.AddChild(line);
            var query = ui.Input(state.Source == 1 ? "VideoLinkField" : state.Source == 2 ? "VideoFileField" : "VideoQuery", state.Source == 0 ? state.Query ?? queries[0] : "",
                state.Source switch { 1 => "https://", 2 => T("Ruta del archivo", "File path"), _ => "" });
            query.MaxLength = 500;
            var field = ui.Field(state.Source switch { 0 => T("Buscar en YouTube", "Search YouTube"), 1 => T("Enlace del vídeo", "Video link"), _ => T("Archivo de vídeo", "Video file") }, query);
            SetWide(field);
            line.AddChild(field);
            var go = ui.Button("VideoSearchButton", state.Source switch { 0 => T("Buscar", "Search"), 1 => T("Añadir", "Add"), _ => T("Explorar…", "Browse…") },
                state.Source switch { 0 => "search", 1 => "plus", _ => "folder" }, PrismButton.Main, 56);
            go.SizeFlagsVertical = SizeFlags.ShrinkEnd;
            line.AddChild(go);
            var kindChips = new List<Button>();
            if (state.Source == 0)
            {
                var (kinds, kindFlow) = ChipGroup(ui, T("Qué buscar", "What to look for"), "VideoKinds");
                left.AddChild(kinds);
                string[] kindNames = [T("Todos", "All"), T("Tráileres", "Trailers"), T("Anuncios", "Advertisements"), T("Entrevistas", "Interviews"), T("Documentales", "Documentaries"), T("Diarios de desarrollo", "Developer diaries")];
                for (int index = 0; index < kindNames.Length; index++)
                {
                    var chip = ui.Chip($"VideoFind{index}", kindNames[index], state.Kind == index);
                    kindFlow.AddChild(chip);
                    kindChips.Add(chip);
                }
            }
            var note = ui.Note("info", state.SearchStatus ?? usual, "VideoSearchStatus");
            left.AddChild(note);
            var status = (Label)note.FindChild("VideoSearchStatus", true, false);

            void Tell(string? text)
            {
                state.SearchStatus = text;
                if (IsInstanceValid(status))
                    status.Text = text ?? usual;
            }

            var above = new List<IEnumerable<Control?>> { sourceChips, new Control[] { query, go } };
            if (state.Source != 0)
            {
                parts.AddChild(PrismUi.Spring());
                SetFocusRows(null, [[up], .. above]);
                first = state.Source == 1 ? query : go;
                bool confirmGameplay = false;
                query.TextChanged += _ => confirmGameplay = false;
                if (state.Source == 2)
                {
                    go.Pressed += () => SelectPath(query, GameSource.Rom, folder: false, string.Join(",", GameVideoStore.Extensions.Select(extension => "*" + extension)), T("Vídeos", "Videos"));
                    query.TextChanged += text =>
                    {
                        if (File.Exists(text.Trim().Trim('"')))
                            AddFile(text);
                    };
                    query.TextSubmitted += AddFile;
                }
                else
                {
                    go.Pressed += AddLink;
                    query.TextSubmitted += _ => AddLink();
                }
                return;

                void AddFile(string text)
                {
                    try { Added(_database.Videos.AddLocal(game.Id, text.Trim().Trim('"'))); }
                    catch (Exception error) when (error is ArgumentException or FileNotFoundException or IOException or Microsoft.Data.Sqlite.SqliteException)
                    {
                        Tell(T("Ese archivo no es un vídeo que el launcher reproduzca.", "That file is not a video the launcher plays."));
                    }
                }

                // Reads the video and warns before adding what looks like gameplay.
                async void AddLink()
                {
                    const string Watch = "https://www.youtube.com/watch?v=";
                    if (!YouTubeLinks.TryNormalize(query.Text, out string url) || !url.StartsWith(Watch, StringComparison.Ordinal))
                    {
                        Tell(T("Escribe el enlace de un vídeo de YouTube (no de una lista).", "Type the link of a YouTube video (not a playlist)."));
                        return;
                    }
                    if (!YouTube.Backend.Available)
                    {
                        Tell(T("Hace falta yt-dlp: instálalo en Música › Importar… › Desde YouTube…", "yt-dlp is needed: install it in Music › Import… › From YouTube…"));
                        return;
                    }
                    string id = url[Watch.Length..];
                    go.Disabled = true;
                    Tell(T("Leyendo el vídeo…", "Reading the video…"));
                    try
                    {
                        string json = await YouTube.Backend.ReadAsync(url, CancellationToken.None);
                        using var document = System.Text.Json.JsonDocument.Parse(json);
                        var root = document.RootElement;
                        string Text(string name) => root.TryGetProperty(name, out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String ? value.GetString() ?? "" : "";
                        long duration = root.TryGetProperty("duration", out var seconds) && seconds.ValueKind == System.Text.Json.JsonValueKind.Number ? (long)(seconds.GetDouble() * 1000) : 0;
                        string name = Text("title").Length > 0 ? Text("title") : id;
                        if (!IsInstanceValid(query) || !query.IsInsideTree())
                            return;
                        if (VideoClassifier.IsGameplay(name, duration) && !confirmGameplay)
                        {
                            confirmGameplay = true;
                            Tell(T($"«{name}» parece un gameplay, que el launcher deja fuera de las búsquedas. Pulsa Añadir otra vez para añadirlo igualmente.",
                                $"\"{name}\" looks like gameplay, which the launcher leaves out of searches. Press Add again to add it anyway."));
                            return;
                        }
                        byte[]? thumbnail = await YouTube.Backend.ImageAsync($"https://i.ytimg.com/vi/{id}/hqdefault.jpg", CancellationToken.None);
                        Added(_database.Videos.Add(game.Id, name, VideoClassifier.Kind(name), YouTubeLinks.TrackPath(id), Text("channel").Length > 0 ? Text("channel") : Text("uploader"), duration, thumbnail));
                    }
                    catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception
                        or System.Text.Json.JsonException or ArgumentException or Microsoft.Data.Sqlite.SqliteException)
                    {
                        GD.Print($"Video link could not be read: {error.Message}");
                        Tell(T($"No se pudo leer el vídeo: {error.Message}", $"The video could not be read: {error.Message}"));
                    }
                    finally
                    {
                        if (IsInstanceValid(go))
                            go.Disabled = false;
                    }
                }
            }

            // The results of YouTube.
            var right = ui.Column(14);
            SetWide(right);
            parts.AddChild(right);
            right.AddChild(ui.Label(T("Resultados", "Results"), 20, 700, ui.Soft, 28));
            var scroll = ui.Scroll("VideoResultsScroll", bar: false);
            right.AddChild(ScrollRoom(ui, scroll));
            var list = ui.Column(10, "VideoResults");
            var inset = ui.Inset(list, 6, 6, 6, 6);
            SetWide(inset);
            scroll.AddChild(inset);
            var foot = ui.Row(12);
            foot.Alignment = BoxContainer.AlignmentMode.End;
            right.AddChild(foot);
            var preview = ui.Button("VideoPreview", T("Vista previa", "Preview"), "prism-run");
            foot.AddChild(preview);
            var add = ui.Button("VideoAddChosen", T("Añadir", "Add"), "plus", PrismButton.Main);
            foot.AddChild(add);
            var rows = new List<(PrismCard Row, PrismPicture Picture, PrismTick Tick)>();
            // The control of the left side last used.
            Control? aside = null;
            var existing = _database.Videos.List(game.Id).Select(video => video.Source).ToHashSet(StringComparer.Ordinal);
            query.TextChanged += text => state.Query = text;
            query.TextSubmitted += _ => Search([query.Text]);
            go.Pressed += () =>
            {
                if (state.Searching is { } running)
                    running.Cancel();
                else
                    Search([query.Text]);
            };
            for (int index = 0; index < kindChips.Count; index++)
            {
                int own = index;
                kindChips[index].Pressed += () =>
                {
                    state.Kind = own;
                    for (int at = 0; at < kindChips.Count; at++)
                        ui.MarkChip(kindChips[at], at == own);
                    // Each kind has its own searches, in the language of the program first.
                    IReadOnlyList<string> texts = own switch { 0 => queries, 1 => [.. queries.Take(Math.Max(1, queries.Count - 4))], _ => [queries[Math.Max(0, queries.Count - 6 + own)]] };
                    query.Text = state.Query = texts[0];
                    Search(texts);
                };
            }
            preview.Pressed += () =>
            {
                if (state.Result >= state.Found.Count)
                    return;
                var found = state.Found[state.Result];
                Watch(new GameVideo(0, game.Id, found.Title, found.Kind, found.Source, found.Channel, found.DurationMs ?? 0, null, null, null, 0), VideoSurface.Window);
            };
            add.Pressed += AddChosen;
            foreach (var control in sourceChips.Concat(kindChips).Append<Control>(query).Append(go))
                control.FocusEntered += () => aside = control;
            if (kindChips[0].GetParent() is Container flow)
                flow.SortChildren += () => Callable.From(Wire).CallDeferred();
            Fill();
            first = rows.Count > 0 ? rows[Math.Min(state.Result, rows.Count - 1)].Row : query;
            if (state.Found.Count == 0 && state.Generation == 0)
                Search([.. queries.Take(2)]);
            Update();

            // The two sides are walked apart: up and down keep to the side, and going across returns to where each one was
            // left. The kinds take as many lines as fit, so their rows are read once laid out.
            void Wire()
            {
                if (!IsInstanceValid(list) || !list.IsInsideTree())
                    return;
                Control[][] lines = [sourceChips.ToArray(), [query, go], .. kindChips.GroupBy(chip => chip.Position.Y).OrderBy(line => line.Key).Select(line => line.ToArray<Control>())];
                SetFocusRows(null, [[up], .. lines]);
                foreach (var chip in lines[^1])
                    chip.FocusNeighborBottom = chip.GetPathTo(chip);
                up.FocusNeighborTop = up.FocusNeighborRight = up.GetPathTo(up);
                up.FocusNeighborLeft = up.GetPathTo(sourceChips[^1]);
                var cards = rows.Select(item => (Control)item.Row).ToList();
                LinkFocus(cards, vertical: true);
                // A button that is off is skipped.
                Control foot = add.Disabled ? preview : add;
                preview.FocusNeighborRight = preview.GetPathTo(foot);
                add.FocusNeighborLeft = add.GetPathTo(preview);
                add.FocusNeighborRight = add.GetPathTo(add);
                foreach (var button in new[] { preview, add })
                    button.FocusNeighborBottom = button.GetPathTo(button);
                foreach (var card in cards)
                    card.FocusNeighborRight = card.GetPathTo(card);
                if (cards.Count > 0)
                {
                    cards[0].FocusNeighborTop = cards[0].GetPathTo(up);
                    cards[^1].FocusNeighborBottom = cards[^1].GetPathTo(foot);
                }
                Cross();
            }

            void Cross()
            {
                Control? card = rows.Count > 0 ? rows[Math.Clamp(state.Result, 0, rows.Count - 1)].Row : null;
                var side = aside is not null && IsInstanceValid(aside) ? aside : query;
                foreach (var edge in kindChips.GroupBy(chip => chip.Position.Y).Select(line => line.Last()).Append(go).Append(sourceChips[^1]))
                    edge.FocusNeighborRight = edge.GetPathTo(card ?? edge);
                if (card is null)
                    return;
                up.FocusNeighborBottom = up.GetPathTo(card);
                card.FocusNeighborLeft = card.GetPathTo(side);
                preview.FocusNeighborLeft = preview.GetPathTo(side);
                preview.FocusNeighborTop = preview.GetPathTo(card);
                add.FocusNeighborTop = add.GetPathTo(card);
            }

            void Fill()
            {
                foreach (var child in list.GetChildren())
                {
                    list.RemoveChild(child);
                    child.QueueFree();
                }
                rows.Clear();
                for (int index = 0; index < state.Found.Count; index++)
                {
                    int at = index;
                    var found = state.Found[index];
                    bool known = existing.Contains(found.Source);
                    var tick = new PrismTick(ui, state.Chosen.Contains(found.Id));
                    var (row, picture) = VideoRow($"VideoResult{index}", found.Title, known ? T("Ya añadido", "Already added")
                        : VideoKindName(found.Kind) + (found.Channel.Length > 0 ? " · " + found.Channel : ""), found.DurationMs ?? 0, state.Pictures.GetValueOrDefault(found.Id), 116, 66, 19, tick);
                    row.TooltipText = found.Title;
                    if (known)
                        row.Modulate = new Color(1, 1, 1, 0.6f);
                    MarkRow(row, tick.On);
                    row.FocusEntered += () =>
                    {
                        state.Result = at;
                        Cross();
                    };
                    row.Pressed += () =>
                    {
                        if (known)
                            return;
                        if (!state.Chosen.Remove(found.Id))
                            state.Chosen.Add(found.Id);
                        tick.On = state.Chosen.Contains(found.Id);
                        MarkRow(row, tick.On);
                        Update();
                    };
                    list.AddChild(row);
                    rows.Add((row, picture, tick));
                }
                Wire();
            }

            void Update()
            {
                int count = state.Chosen.Count;
                add.Text = count == 0 ? T("Añadir", "Add") : count == 1 ? T("Añadir 1 vídeo", "Add 1 video") : T($"Añadir {count} vídeos", $"Add {count} videos");
                add.Disabled = count == 0;
                preview.Disabled = state.Found.Count == 0;
                bool running = state.Searching is not null;
                go.Text = running ? T("Cancelar", "Cancel") : T("Buscar", "Search");
                go.Icon = UniversalIcons.Get(running ? "close" : "search", ui.Pi(24));
                Wire();
            }

            async void Search(IReadOnlyList<string> texts)
            {
                texts = [.. texts.Select(text => text.Trim()).Where(text => text.Length > 0)];
                if (texts.Count == 0)
                {
                    Tell(T("Escribe qué buscar.", "Type what to look for."));
                    return;
                }
                if (!YouTube.Backend.Available)
                {
                    Tell(T("Hace falta yt-dlp: instálalo en Música › Importar… › Desde YouTube…", "yt-dlp is needed: install it in Music › Import… › From YouTube…"));
                    return;
                }
                state.Searching?.Cancel();
                var stop = state.Searching = new CancellationTokenSource();
                int search = ++state.Generation;
                state.Found.Clear();
                state.Chosen.Clear();
                state.Result = 0;
                Fill();
                Update();
                try
                {
                    var found = new List<VideoSearchResult>();
                    for (int index = 0; index < texts.Count; index++)
                    {
                        Tell(T($"Buscando en YouTube «{texts[index]}» ({index + 1}/{texts.Count})…", $"Searching YouTube for \"{texts[index]}\" ({index + 1}/{texts.Count})…"));
                        found.Add(await new VideoSearch(YouTube.Backend).SearchAsync(texts[index], _language, 15, stop.Token));
                        if (search != state.Generation)
                            return;
                    }
                    var merged = VideoSearch.Merge(found);
                    state.Found.AddRange(merged.Candidates);
                    string left = merged.ExcludedGameplay > 0 ? T($" Se dejaron fuera {merged.ExcludedGameplay} gameplay(s).", $" {merged.ExcludedGameplay} gameplay video(s) were left out.") : "";
                    Tell(state.Found.Count == 0
                        ? T("No se encontraron vídeos. Prueba otros términos u otro tipo.", "No videos were found. Try other words or another kind.") + left
                        : T($"{state.Found.Count} resultado(s). Marca uno o varios; nada se añade sin tu confirmación.", $"{state.Found.Count} result(s). Mark one or more; nothing is added without your confirmation.") + left);
                    if (!IsInstanceValid(list) || !list.IsInsideTree())
                        return;
                    Fill();
                    foreach (var candidate in state.Found.ToList())
                        LoadPicture(candidate, search);
                    if (rows.Count > 0)
                        rows[0].Row.GrabFocus();
                }
                catch (OperationCanceledException)
                {
                    if (search == state.Generation)
                        Tell(T("Búsqueda cancelada.", "Search cancelled."));
                }
                catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception
                    or ArgumentException or HttpRequestException or System.Text.Json.JsonException)
                {
                    GD.Print($"Video search failed: {error.Message}");
                    Tell(T($"La búsqueda falló: {error.Message}", $"The search failed: {error.Message}"));
                }
                finally
                {
                    if (state.Searching == stop)
                        state.Searching = null;
                    if (IsInstanceValid(list) && list.IsInsideTree())
                        Update();
                }
            }

            async void LoadPicture(VideoCandidate candidate, int search)
            {
                if (candidate.Thumbnail is not { } url || state.Pictures.ContainsKey(candidate.Id))
                    return;
                byte[]? bytes;
                try { bytes = await YouTube.Backend.ImageAsync(url, CancellationToken.None); }
                catch (Exception error) when (error is IOException or HttpRequestException or TaskCanceledException) { return; }
                if (search != state.Generation || VideoThumbnail(bytes, 320) is not { } picture)
                    return;
                state.Pictures[candidate.Id] = picture;
                int index = state.Found.IndexOf(candidate);
                if (IsInstanceValid(list) && index >= 0 && index < rows.Count && IsInstanceValid(rows[index].Picture))
                    rows[index].Picture.Show(picture);
            }

            async void AddChosen()
            {
                var fresh = state.Found.Where(found => state.Chosen.Contains(found.Id) && !existing.Contains(found.Source)).ToArray();
                if (fresh.Length == 0)
                    return;
                add.Disabled = true;
                long last = 0;
                foreach (var candidate in fresh)
                {
                    byte[]? thumbnail = null;
                    if (candidate.Thumbnail is { } url)
                        try { thumbnail = await YouTube.Backend.ImageAsync(url, CancellationToken.None); }
                        catch (Exception error) when (error is IOException or HttpRequestException or TaskCanceledException) { }
                    last = _database.Videos.Add(game.Id, candidate.Title, candidate.Kind, candidate.Source, candidate.Channel, candidate.DurationMs ?? 0, thumbnail);
                }
                GD.Print($"Videos added: {fresh.Length}");
                Added(last, fresh.Length);
            }
        }

        // What was added is shown among the videos of the game.
        void Added(long id, int count = 1)
        {
            state.Changed = true;
            state.Selected = id;
            state.Chosen.Clear();
            state.SearchStatus = null;
            if (state.Root == VideoView.Add)
                state.Root = VideoView.Manage;
            state.Status = count == 1 ? T("Se añadió 1 vídeo.", "1 video was added.") : T($"Se añadieron {count} vídeos.", $"{count} videos were added.");
            if (IsInstanceValid(window.Dialog) && window.Dialog.Visible)
                Go(VideoView.Manage);
        }

        // ---- «Preferencias de vídeo»: each change is kept at once ----
        void BuildPreferences()
        {
            var up = Up(T("Gestionar vídeos", "Manage videos"));
            var middle = ui.Row();
            middle.Alignment = BoxContainer.AlignmentMode.Center;
            body.AddChild(middle);
            var form = ui.Column(22, "VideoPreferences");
            form.CustomMinimumSize = ui.V(760, 0);
            middle.AddChild(form);
            var preferences = _database.GetVideoPreferences(active.Id);
            void Save(Func<VideoPreferences, VideoPreferences> change) => _database.SaveVideoPreferences(active.Id, change(_database.GetVideoPreferences(active.Id)));

            var (quality, qualityFlow) = ChipGroup(ui, T("Calidad", "Quality"), "VideoQualityChoice");
            form.AddChild(quality);
            int[] heights = [0, .. VideoQuality.Heights];
            var chips = new List<Button>();
            foreach (int height in heights)
            {
                var chip = ui.Chip($"VideoQuality{height}", height == 0 ? T("Automática", "Automatic") : VideoQuality.Describe(height), preferences.Quality == height);
                qualityFlow.AddChild(chip);
                chips.Add(chip);
            }
            for (int index = 0; index < chips.Count; index++)
            {
                int own = index;
                chips[index].Pressed += () =>
                {
                    Save(item => item with { Quality = heights[own] });
                    for (int at = 0; at < chips.Count; at++)
                        ui.MarkChip(chips[at], at == own);
                };
            }
            var volume = new PrismVolume(ui, "VideoVolume", T("Volumen de los vídeos", "Video volume"), preferences.Volume);
            volume.Changed += value => Save(item => item with { Volume = value });
            form.AddChild(ui.Field(T("Volumen de los vídeos", "Video volume"), volume, 10));
            var full = new PrismToggle(ui, "VideoGridFullScreen", T("Abrir a pantalla completa", "Open full screen"), T("En la Cuadrícula.", "In the Grid."), preferences.GridFullScreen, 72, 20, edge: ui.EdgeLow);
            full.Toggled += on => Save(item => item with { GridFullScreen = on });
            form.AddChild(full);
            form.AddChild(ui.Note("info", T($"La calidad automática usa la velocidad medida en el último vídeo (ahora {VideoQuality.Describe((preferences with { Quality = 0 }).Height)}).",
                $"Automatic quality uses the speed measured in the last video (now {VideoQuality.Describe((preferences with { Quality = 0 }).Height)}).")));
            SetFocusRows(null, [up], chips, [volume], [full]);
            volume.FocusNeighborLeft = volume.FocusNeighborRight = volume.GetPathTo(volume);
            first = chips[Math.Max(0, Array.IndexOf(heights, preferences.Quality))];
        }
    }
}
