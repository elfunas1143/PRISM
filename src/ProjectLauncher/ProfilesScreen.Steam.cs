using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private void ShowStoreImport(GameSource store, Action returnToLibrary)
    {
        bool steam = store == GameSource.Steam;
        string name = steam ? "Steam" : "Epic Games";
        var page = BeginUniversalPage("StoreImport", steam ? "controller" : "apps", T($"Juegos instalados de {name}", $"Installed {name} games"),
            T($"Detecta los juegos instalados con {name} y revísalos antes de añadirlos.", $"Detects the games installed with {name} and lets you review them before adding them."));
        Action back = () => ShowImportMenu(returnToLibrary);
        _back = back;
        var steamSettings = steam ? _database.Steam.GetSettings() : null;
        var epicSettings = steam ? null : _database.Epic.GetSettings();
        string initialFolder = steam ? steamSettings?.ClientFolder ?? SteamLibrary.FindClientFolder() ?? "" : epicSettings?.ManifestsFolder ?? EpicScanner.DefaultFolder;
        string folderLabel = steam ? T("Carpeta de Steam", "Steam folder") : T("Carpeta de manifiestos de Epic", "Epic manifests folder");
        PageSection(page, page.Main, folderLabel);
        var folderRow = new HBoxContainer();
        folderRow.AddThemeConstantOverride("separation", page.Px(10));
        page.Main.AddChild(folderRow);
        var folderBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        folderRow.AddChild(folderBox);
        var folder = PageField(page, folderBox, "StoreFolder", folderLabel, initialFolder, 1024, icon: null);
        var browse = PageButton(page, folderRow, "StoreBrowse", "folder", T("Explorar…", "Browse…"), () => SelectPath(folder, GameSource.Rom, true));
        var scan = PageButton(page, folderRow, "StoreScan", "search", T("Detectar juegos", "Detect games"), () => { });
        PageSection(page, page.Main, T("Juegos detectados", "Detected games"));
        var list = PageList(page, page.Main, steam ? "SteamDetectedGames" : "EpicDetectedGames", T("Juegos detectados", "Detected games"));
        list.WraparoundItems = false;
        list.Visible = false;
        // Before detecting, a message in the middle takes the list's place.
        var waiting = new VBoxContainer { Name = "StoreWaiting", SizeFlagsVertical = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        waiting.AddThemeConstantOverride("separation", page.Px(12));
        page.Main.AddChild(waiting);
        waiting.AddChild(new TextureRect { Texture = UniversalIcons.Get(steam ? "controller" : "apps", page.Px(72)), StretchMode = TextureRect.StretchModeEnum.KeepCentered,
            CustomMinimumSize = new Vector2(0, page.Px(80)), Modulate = new Color(1, 1, 1, 0.5f) });
        var waitingText = PageNote(waiting, "StoreWaitingText", T("Pulsa Detectar juegos: verás la lista antes de añadir nada a la biblioteca.",
            "Press Detect games: you will see the list before anything is added to the library."));
        waitingText.HorizontalAlignment = HorizontalAlignment.Center;

        // The card: the store, the automatic refresh and the result.
        page.Side.AddChild(new TextureRect { Texture = UniversalIcons.Get(steam ? "controller" : "apps", page.Px(72)), StretchMode = TextureRect.StretchModeEnum.KeepCentered,
            CustomMinimumSize = new Vector2(0, page.Px(120)) });
        PageSection(page, page.Side, name);
        var auto = new CheckBox
        {
            Name = "StoreAutoRefresh",
            Text = T("Actualizar al abrir y en segundo plano", "Refresh at startup and in the background"),
            ButtonPressed = steamSettings?.AutoRefresh == true || epicSettings?.AutoRefresh == true
        };
        page.Side.AddChild(auto);
        var disableAuto = PageButton(page, page.Side, "StoreDisableAuto", "refresh", T("Desactivar actualización automática", "Disable automatic refresh"), () => { });
        disableAuto.Visible = auto.ButtonPressed;
        var status = PageNote(page.Side, "StoreStatus");
        var submit = PageButton(page, page.Actions, "StoreImportSubmit", "import", T("Importar instalados", "Import installed games"), () => { }, primary: true);
        submit.Disabled = true;
        var close = PageButton(page, page.Actions, "StoreImportBack", "back", T("Volver", "Back"), () => back());
        SetFocusRows(scan, [folder, folder.GetParent().GetChild<Control>(1), browse, scan], [list], [submit, close]);
        // The card's options are reached with Right from the list and Left back to it.
        list.FocusNeighborRight = list.GetPathTo(auto);
        auto.FocusNeighborLeft = auto.GetPathTo(list);
        auto.FocusNeighborBottom = auto.GetPathTo(disableAuto);
        disableAuto.FocusNeighborTop = disableAuto.GetPathTo(auto);
        disableAuto.FocusNeighborLeft = disableAuto.GetPathTo(list);
        string? reviewed = null;
        EpicScan? epicReview = null;

        scan.Pressed += async () =>
        {
            string selected = folder.Text.Trim();
            SetBusy(true);
            status.Text = T($"Buscando juegos en {name}…", $"Looking for {name} games…");
            reviewed = null;
            list.Clear();
            list.Hide();
            waiting.Show();
            try
            {
                string[] titles;
                if (steam)
                {
                    SteamScan result = await Task.Run(() => _database.Steam.Detect(selected));
                    titles = result.Games.Select(game => game.Title).ToArray();
                    status.Text = Describe(titles.Length, result.OtherApps, result.Unclassified, result.Complete);
                }
                else
                {
                    epicReview = await Task.Run(() => _database.Epic.Detect(selected));
                    titles = epicReview.Games.Select(game => game.Title).ToArray();
                    status.Text = Describe(titles.Length, epicReview.OtherApps, epicReview.Unreadable, epicReview.Complete);
                }
                reviewed = selected;
                foreach (string title in titles)
                    list.AddItem(title);
                list.Visible = list.ItemCount > 0;
                waiting.Visible = !list.Visible;
                waitingText.Text = T("No se detectaron juegos en esa carpeta.", "No games were detected in that folder.");
                if (list.Visible)
                    list.Select(0);
            }
            catch (Exception error) { Report(error); }
            finally
            {
                SetBusy(false);
                (submit.Disabled ? scan : submit).GrabFocus();
            }
        };
        submit.Pressed += async () =>
        {
            string selected = folder.Text.Trim();
            if (reviewed != selected)
                return;
            bool refresh = auto.ButtonPressed;
            SetBusy(true);
            try
            {
                (int added, int known, string summary) result;
                if (steam)
                {
                    SteamImportResult imported = await Task.Run(() => _database.Steam.Import(selected, refresh));
                    result = (imported.Added, imported.Known, Describe(imported.Scan.Games.Count, imported.Scan.OtherApps,
                        imported.Scan.Unclassified, imported.Scan.Complete));
                }
                else
                {
                    EpicImportResult imported = await Task.Run(() => _database.Epic.Import(epicReview!, refresh));
                    result = (imported.Added, imported.Known, Describe(imported.Scan.Games.Count, imported.Scan.OtherApps,
                        imported.Scan.Unreadable, imported.Scan.Complete));
                }
                status.Text = T($"Añadidos: {result.added} · Ya en biblioteca: {result.known}",
                    $"Added: {result.added} · Already in library: {result.known}") + "\n" + result.summary;
                disableAuto.Visible = refresh;
            }
            catch (EpicScanChangedException)
            {
                reviewed = null;
                status.Text = T("La instalación cambió. Vuelve a detectar los juegos.", "The installation changed. Detect the games again.");
            }
            catch (Exception error) { Report(error); }
            finally
            {
                SetBusy(false);
                close.GrabFocus();
            }
        };
        disableAuto.Pressed += async () =>
        {
            SetBusy(true);
            try
            {
                await Task.Run(steam ? _database.Steam.DisableAutoRefresh : _database.Epic.DisableAutoRefresh);
                auto.ButtonPressed = false;
                disableAuto.Hide();
                status.Text = T("Actualización automática desactivada.", "Automatic refresh disabled.");
            }
            catch (Exception error) { Report(error); }
            finally
            {
                SetBusy(false);
                scan.GrabFocus();
            }
        };
        folder.TextChanged += text => submit.Disabled = reviewed != text.Trim();
        scan.GrabFocus();

        void SetBusy(bool busy)
        {
            _back = busy ? null : back;
            folder.Editable = !busy;
            browse.Disabled = scan.Disabled = auto.Disabled = disableAuto.Disabled = close.Disabled = busy;
            submit.Disabled = busy || reviewed != folder.Text.Trim();
        }

        string Describe(int games, int others, int unknown, bool complete) =>
            T($"Juegos detectados: {games} · Omitidos: {others} · Sin clasificar: {unknown}",
                $"Games detected: {games} · Skipped: {others} · Unclassified: {unknown}")
            + (complete ? "" : T($"\nLectura parcial de los datos de {name}.", $"Some {name} data could not be read."));

        void Report(Exception error)
        {
            GD.PushWarning($"{name} library unavailable ({error.GetType().Name}).");
            status.Text = T($"No se pudo leer la biblioteca de {name}. Comprueba la carpeta indicada.",
                $"Could not read the {name} library. Check the selected folder.");
        }
    }
}
