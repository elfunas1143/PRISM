using Godot;
using ProjectLauncher.Core;
using ProjectLauncher.Vlc;

/// <summary>
/// Bringing music in (look «Escenario» of the canvas approved 2026-12-24): one window with its ways at the left, a folder
/// of the computer, music of YouTube, a soundtrack of YouTube or a pasted link, and the classification every album needs.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>Where the music to import comes from: the part of the window that opens first.</summary>
    private enum MusicImportFrom { Folder, Music, Soundtrack, Link }

    /// <summary>A box of the music section with its title and «Cerrar»; a height of zero is the one of its content.</summary>
    private (UniversalWindow Window, PrismUi Ui, VBoxContainer Column, Button Close) CreateMusicBox(string name, string title, Control? opener, float width, float height = 0)
    {
        var (window, ui, column) = CreatePrismBox(name, title, opener, width, height, heading: false);
        RetireActions(window);
        return (window, ui, column, BoxHeading(ui, column, title, window.Dialog));
    }

    /// <summary>The foot of a box: what happened at the left and the action at the right.</summary>
    private static (Label Status, Button Apply) MusicFoot(PrismUi ui, VBoxContainer column, string status, string text, string icon)
    {
        var foot = ui.Row(14);
        column.AddChild(foot);
        var label = ui.Label("", 18, 500, ui.Error, 26, wrap: true, name: status);
        SetWide(label);
        foot.AddChild(label);
        var apply = ui.Button("Apply", text, icon, PrismButton.Main);
        foot.AddChild(apply);
        return (label, apply);
    }

    /// <summary>The ways to import, at the left of the window and of the YouTube search.</summary>
    private List<Button> MusicImportTabs(PrismUi ui, Container parent, MusicImportFrom on, Action<MusicImportFrom> go)
    {
        var column = ui.Column(8, "MusicImportTabs");
        column.CustomMinimumSize = ui.V(330, 0);
        parent.AddChild(column);
        var tabs = new List<Button>();
        foreach (var (from, name, text, icon, tip) in new[]
        {
            (MusicImportFrom.Folder, "MusicImportTabFolder", T("Carpeta del equipo", "Folder on this computer"), "folder", T("Los archivos se quedan donde están.", "The files stay where they are.")),
            (MusicImportFrom.Music, "MusicImportTabMusic", T("Música de YouTube", "Music from YouTube"), "music", T("Se guarda en Álbumes.", "It goes to Albums.")),
            (MusicImportFrom.Soundtrack, "MusicImportTabSoundtrack", T("Banda sonora de YouTube", "Soundtrack from YouTube"), "controller", T("Se guarda en Bandas sonoras.", "It goes to Soundtracks.")),
            (MusicImportFrom.Link, "MusicImportTabLink", T("Pegar un enlace", "Paste a link"), "world", T("Una lista, un álbum o un vídeo de YouTube.", "A YouTube playlist, album or video."))
        })
        {
            var tab = ui.SideTab(name, text, icon, from == on);
            tab.TooltipText = tip;
            tab.Pressed += () => go(from);
            column.AddChild(tab);
            tabs.Add(tab);
        }
        return tabs;
    }

    /// <summary>
    /// Imports music from a folder or from YouTube. <paramref name="showTab"/> opens a section of the library with an
    /// album selected, where the YouTube searches go once something is imported.
    /// </summary>
    private void ShowMusicImport(LauncherProfile profile, Control opener, Action done, Action<MusicTab, long> showTab, MusicImportFrom from = MusicImportFrom.Folder)
    {
        // The library may have been drawn again since: the focus goes back to a control that is still there.
        void Open(MusicImportFrom next) => ShowMusicImport(profile, ValidOpener(opener), done, showTab, next);
        if (from == MusicImportFrom.Music)
        {
            ShowSoundtrackSearch(profile, SoundtrackTarget.ForMusic(), () => { }, ids => showTab(MusicTab.Albums, ids.FirstOrDefault()), Open);
            return;
        }
        var (window, ui, column, close) = CreateMusicBox("MusicImportDialog", T("Importar música", "Import music"), opener, 1240, 740);
        var dialog = window.Dialog;
        var body = ui.Row(28);
        body.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.AddChild(body);
        Action<MusicImportFrom> go = _ => { };
        Action<bool> pick = _ => { };
        var tabs = MusicImportTabs(ui, body, from, next => go(next));
        var main = ui.Column(18);
        SetWide(main);
        body.AddChild(main);

        var folderPage = ui.Column(18, "MusicImportFolderPage");
        main.AddChild(folderPage);
        folderPage.AddChild(ui.Label(T("Los archivos se quedan donde están.", "The files stay where they are."), 20, 400, ui.Soft, 30));
        var line = ui.Row(12);
        var folder = ui.Input("MusicImportFolder", placeholder: T("Elige una carpeta", "Choose a folder"));
        folder.AccessibilityName = T("Carpeta de música", "Music folder");
        line.AddChild(folder);
        var browse = ui.Button("MusicImportBrowse", T("Explorar", "Browse"), "folder", height: 56);
        browse.Pressed += () => SelectPath(folder, GameSource.Rom, folder: true);
        line.AddChild(browse);
        folderPage.AddChild(ui.Field(T("Carpeta de música", "Music folder"), line));
        var subfolders = new PrismToggle(ui, "MusicImportSubfolders", T("Incluir subcarpetas", "Include subfolders"), T("Busca también dentro de cada carpeta.", "It also looks inside each folder."), true);
        folderPage.AddChild(subfolders);

        var gamePage = ui.Column(14, "MusicImportSoundtrackPage");
        main.AddChild(gamePage);
        gamePage.AddChild(ui.Label(T("Elige de qué obra es. La búsqueda tiene en cuenta su nombre y su consola.", "Choose which work it is from. The search takes its name and console into account."),
            20, 400, ui.Soft, 30, wrap: true));
        var library = new PrismLine(ui, "MusicYouTubeFromLibrary", "controller", T("Un juego de tu biblioteca", "A game in your library"), T("Quedará asociada a ese juego", "It stays associated with that game"), 92);
        library.Pressed += () => pick(true);
        gamePage.AddChild(library);
        var other = new PrismLine(ui, "MusicYouTubeOtherGame", "search", T("Otra obra", "Another work"), T("Un videojuego, una película, una serie, un anime…", "A video game, a film, a series, an anime…"), 92);
        other.Pressed += () => pick(false);
        gamePage.AddChild(other);

        var linkPage = ui.Column(18, "MusicImportLinkPage");
        main.AddChild(linkPage);
        linkPage.AddChild(ui.Label(T("Sirve el enlace de una lista, un álbum de YouTube Music o un vídeo.", "The link of a playlist, a YouTube Music album or a video works."), 20, 400, ui.Soft, 30, wrap: true));
        var link = ui.Input("MusicYouTubeLink", placeholder: "https://www.youtube.com/playlist?list=…");
        linkPage.AddChild(ui.Field(T("Enlace", "Link"), link));

        main.AddChild(PrismUi.Spring(vertical: true));
        var (status, apply) = MusicFoot(ui, column, "MusicImportStatus", T("Buscar música", "Find music"), "search");
        var tool = ui.Column(10, "MusicImportTool");
        main.AddChild(tool);
        var (install, deno) = AddYouTubeTool(dialog, tool, status, busy => apply.Disabled = library.Disabled = other.Disabled = busy, ui);
        go = Go;
        pick = PickGame;
        folder.TextSubmitted += _ => Run();
        link.TextSubmitted += _ => Run();
        apply.Pressed += Run;
        ShowPage();
        OpenFullScreenWindow(dialog, First());
        return;

        Control First() => from switch { MusicImportFrom.Folder => folder, MusicImportFrom.Soundtrack => library, _ => link };

        void Go(MusicImportFrom next)
        {
            if (next == MusicImportFrom.Music)
            {
                dialog.Hide();
                Callable.From(() => Open(next)).CallDeferred();
                return;
            }
            from = next;
            ShowPage();
            First().GrabFocus();
        }

        void ShowPage()
        {
            for (int index = 0; index < tabs.Count; index++)
                ui.MarkTab(tabs[index], index == (int)from);
            folderPage.Visible = from == MusicImportFrom.Folder;
            gamePage.Visible = from == MusicImportFrom.Soundtrack;
            linkPage.Visible = from == MusicImportFrom.Link;
            tool.Visible = from != MusicImportFrom.Folder;
            apply.Visible = from != MusicImportFrom.Soundtrack;
            apply.Text = from == MusicImportFrom.Folder ? T("Buscar música", "Find music") : T("Leer enlace", "Read link");
            status.Text = "";
            Control[] tools = [.. new Control[] { install, deno }.Where(button => button.Visible)];
            IReadOnlyList<Control>[] rows = from switch
            {
                MusicImportFrom.Folder => [[close], [folder, browse], [subfolders], [apply]],
                MusicImportFrom.Soundtrack => tools.Length > 0 ? [[close], [library], [other], tools] : [[close], [library], [other]],
                _ => tools.Length > 0 ? [[close], [link], tools, [apply]] : [[close], [link], [apply]]
            };
            SetFocusRows(null, [.. rows]);
            LinkPanel(tabs, () => tabs[(int)from], rows);
        }

        bool Ready()
        {
            if (YouTube.Backend.Available || SoundtrackSearchOverride is not null)
                return true;
            status.Text = T("Primero descarga yt-dlp.", "Download yt-dlp first.");
            install.GrabFocus();
            return false;
        }

        void PickGame(bool own)
        {
            if (!Ready())
                return;
            dialog.Hide();
            // Back from the game list comes back to this window over the music library.
            Action again = () =>
            {
                done();
                Callable.From(() => Open(MusicImportFrom.Soundtrack)).CallDeferred();
            };
            ShowSoundtrackGamePicker(profile, own, again, ids => showTab(MusicTab.Soundtracks, ids.FirstOrDefault()));
        }

        void Run()
        {
            if (apply.Disabled)
                return;
            if (from == MusicImportFrom.Folder)
                ScanFolder();
            else
                ReadLink();
        }

        async void ScanFolder()
        {
            string path = folder.Text.Trim();
            apply.Disabled = true;
            status.Text = T("Buscando música…", "Looking for music…");
            try
            {
                bool deep = subfolders.ButtonPressed;
                var proposals = await Task.Run(() => _database.Music.Scan(path, deep, new VlcAudioProbe()));
                if (!IsInstanceValid(dialog) || !dialog.Visible)
                    return;
                apply.Disabled = false;
                if (proposals.Count == 0)
                {
                    status.Text = T("No se encontró música nueva en esa carpeta.", "No new music was found in that folder.");
                    return;
                }
                dialog.Hide();
                ShowMusicClassification(opener, proposals, done);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                GD.Print($"Music folder rejected: {error.GetType().Name}");
                if (!IsInstanceValid(status))
                    return;
                status.Text = T("No se pudo abrir esa carpeta.", "That folder could not be opened.");
                apply.Disabled = false;
            }
        }

        async void ReadLink()
        {
            if (!YouTubeLinks.TryNormalize(link.Text, out _))
            {
                status.Text = T("Ese enlace no es de una lista, un álbum o un vídeo de YouTube.", "That link is not a YouTube playlist, album or video.");
                return;
            }
            if (!YouTube.Backend.Available)
            {
                Ready();
                return;
            }
            apply.Disabled = install.Disabled = true;
            status.Text = T("Leyendo la lista de YouTube…", "Reading the YouTube list…");
            try
            {
                var proposal = await YouTube.ReadAsync(link.Text);
                if (!IsInstanceValid(dialog) || !dialog.Visible)
                    return;
                dialog.Hide();
                ShowMusicClassification(opener, [proposal], done);
                return;
            }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException
                or System.ComponentModel.Win32Exception or OperationCanceledException)
            {
                GD.Print($"YouTube list rejected: {error.Message}");
                if (IsInstanceValid(status))
                    status.Text = T($"No se pudo leer: {error.Message}", $"It could not be read: {error.Message}");
            }
            if (IsInstanceValid(dialog))
                apply.Disabled = install.Disabled = false;
        }
    }

    /// <summary>The control a reopened menu gives the focus back to: the old one if the library was not rebuilt.</summary>
    private Control ValidOpener(Control opener) => IsInstanceValid(opener) && opener.IsInsideTree() ? opener
        : GetViewport().GuiGetFocusOwner() ?? opener;

    /// <summary>The kinds in the few words of a chip.</summary>
    private string MusicKindShort(MusicKind kind) => kind switch
    {
        MusicKind.Game => T("Videojuego", "Video game"),
        MusicKind.Movie => T("Película", "Film"),
        MusicKind.Series => T("Serie", "Series"),
        MusicKind.Anime => T("Anime", "Anime"),
        MusicKind.OtherMedia => T("Otra obra", "Other work"),
        _ => MusicKindName(kind)
    };

    /// <summary>
    /// Every album needs a confirmed kind before it is stored; each starts on the suggestion. With a
    /// <paramref name="section"/>, only that section's kinds are offered (a music search goes to Albums).
    /// </summary>
    private void ShowMusicClassification(Control opener, IReadOnlyList<MusicAlbumProposal> proposals, Action done, Action<IReadOnlyList<long>>? imported = null,
        MusicSection? section = null)
    {
        Action count = () => { };
        var (window, ui, column, close) = CreateMusicBox("MusicClassify", T("Clasificar antes de importar", "Classify before importing"), opener, 1240, 680);
        column.AddChild(ui.Label(T("Comprueba qué es cada uno. Podrás cambiarlo después.", "Check what each one is. You can change it later."), 20, 400, ui.Soft, 30, wrap: true));
        var scroll = ui.Scroll("MusicClassifyScroll");
        column.AddChild(ScrollRoom(ui, scroll));
        var list = ui.Column(14);
        var inset = ui.Inset(list, 6, 4, 14, 4);
        SetWide(inset);
        scroll.AddChild(inset);
        // Albums first, as in the library: what is imported most often is the nearest.
        MusicKind[] order = [MusicKind.Album, MusicKind.Single, MusicKind.Ep, MusicKind.Compilation, MusicKind.Concert, MusicKind.Game, MusicKind.Movie, MusicKind.Series, MusicKind.Anime, MusicKind.OtherMedia];
        var kinds = section is { } only ? MusicKinds.In(only).ToArray() : order;
        var choices = new List<(PrismCard Include, PrismTick Tick, PrismChoice Kind)>();
        for (int index = 0; index < proposals.Count; index++)
        {
            var proposal = proposals[index];
            var card = ui.Panel(ui.Card, 16, 2, ui.EdgeLow, 20, 14);
            list.AddChild(card);
            var line = ui.Row(20);
            card.AddChild(line);
            var (art, picture) = AlbumArt(ui, 88, 12, index);
            line.AddChild(art);
            LoadProposalCover(proposal, picture);
            var texts = ui.Column(8);
            SetWide(texts);
            line.AddChild(texts);
            var head = ui.Row(10);
            texts.AddChild(head);
            var title = ui.Label(proposal.Title + (proposal.Artist.Length > 0 ? " — " + proposal.Artist : ""), 20, 700, line: 28, cut: true, name: $"MusicClassifyTitle{index}");
            head.AddChild(title);
            head.AddChild(ui.Label(SongCount(proposal.Tracks.Count), 17, 400, ui.Soft, 28));
            var kind = new PrismChoice(ui, $"MusicClassifyKind{index}", T("Clasificación", "Classification"));
            kind.GetChild<Control>(0).Visible = false;
            foreach (var value in kinds)
                kind.AddItem(MusicKindShort(value));
            kind.Select(Math.Max(0, Array.IndexOf(kinds, proposal.Suggested)));
            texts.AddChild(kind);
            // With several albums, each one can be left out.
            var include = new PrismCard($"MusicClassifyInclude{index}", ui.Ph(52)) { ToggleMode = true, ButtonPressed = true, Visible = proposals.Count > 1,
                SizeFlagsVertical = SizeFlags.ShrinkCenter, AccessibilityName = T($"Importar {proposal.Title}", $"Import {proposal.Title}"), TooltipText = T("Importar este", "Import this one") };
            include.CustomMinimumSize = ui.V(52, 52);
            include.Pad(ui, 11, 11, 11, 11);
            ui.Paint(include, Colors.Transparent, null, ui.Text, 12, 0);
            var tick = new PrismTick(ui, true);
            include.Content.AddChild(tick);
            include.Toggled += on =>
            {
                tick.On = on;
                kind.Modulate = title.Modulate = new Color(1, 1, 1, on ? 1 : 0.45f);
                count();
            };
            line.AddChild(include);
            choices.Add((include, tick, kind));
        }
        var (_, apply) = MusicFoot(ui, column, "MusicClassifyStatus", T("Importar", "Import"), "import");
        count = Count;
        Count();
        apply.Pressed += () =>
        {
            var stored = new List<long>();
            for (int index = 0; index < proposals.Count; index++)
            {
                if (!choices[index].Include.ButtonPressed)
                    continue;
                try
                {
                    stored.Add(_database.Music.Import(proposals[index], kinds[choices[index].Kind.Selected]));
                }
                catch (Exception error) when (error is ArgumentException or Microsoft.Data.Sqlite.SqliteException or IOException)
                {
                    GD.Print($"Music album skipped: {error.GetType().Name}");
                }
            }
            window.Dialog.Hide();
            imported?.Invoke(stored);
            done();
            GD.Print($"Music import: {stored.Count} album(s)");
        };
        // The chips are drawn first: the rows are linked over the ones that exist.
        var rows = choices.Select(choice =>
        {
            var first = choice.Kind.First;
            Control?[] row = [.. first?.GetParent().GetChildren().OfType<Control>() ?? [], choice.Include.Visible ? choice.Include : null];
            return (IEnumerable<Control?>)row;
        });
        SetFocusRows(null, [[close], .. rows, [apply]]);
        AddFinish(window, ui, () => (apply, T("Importar", "Import")));
        OpenFullScreenWindow(window.Dialog, choices.Count > 0 ? choices[0].Kind.First ?? apply : apply);

        void Count()
        {
            int chosen = choices.Count(choice => choice.Include.ButtonPressed);
            apply.Disabled = chosen == 0;
            apply.Text = proposals.Count == 1 ? T("Importar", "Import") : chosen == 1 ? T("Importar 1 álbum", "Import 1 album") : T($"Importar {chosen} álbumes", $"Import {chosen} albums");
        }
    }

    // The cover found in the folder or inside its songs, read without stopping the window.
    private async void LoadProposalCover(MusicAlbumProposal proposal, PrismPicture picture)
    {
        try
        {
            var bytes = proposal.EmbeddedCover ?? (proposal.Cover is { } path && File.Exists(path) ? await File.ReadAllBytesAsync(path) : null);
            if (IsInstanceValid(picture) && VideoThumbnail(bytes, 256) is { } texture)
            {
                picture.Show(texture);
                picture.Visible = true;
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.Print($"Album cover not read: {error.GetType().Name}");
        }
    }
}
