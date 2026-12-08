using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private void ShowStoreImport(GameSource store, Action returnToLibrary)
    {
        bool steam = store == GameSource.Steam;
        string name = steam ? "Steam" : "Epic Games";
        ClearScreen();
        Action back = () => ShowImportMenu(returnToLibrary);
        _back = back;
        AddHeading(T($"Juegos instalados de {name}", $"Installed {name} games"));
        var steamSettings = steam ? _database.Steam.GetSettings() : null;
        var epicSettings = steam ? null : _database.Epic.GetSettings();
        string initialFolder = steam ? steamSettings?.ClientFolder ?? SteamLibrary.FindClientFolder() ?? "" : epicSettings?.ManifestsFolder ?? EpicScanner.DefaultFolder;
        string folderLabel = steam ? T("Carpeta de Steam", "Steam folder") : T("Carpeta de manifiestos de Epic", "Epic manifests folder");
        var folder = AddTextField(folderLabel, initialFolder, 1024);
        var browse = AddButton(T("Explorar…", "Browse…"), () => SelectPath(folder, GameSource.Rom, true));
        var scan = new Button { Text = T("Detectar juegos", "Detect games") };
        _content.AddChild(scan);
        var list = new ItemList { AccessibilityName = T("Juegos detectados", "Detected games"), Name = steam ? "SteamDetectedGames" : "EpicDetectedGames", CustomMinimumSize = new Vector2(0, 125), Visible = false, WraparoundItems = false };
        _content.AddChild(list);
        var auto = new CheckBox
        {
            Text = T("Actualizar al abrir y en segundo plano", "Refresh at startup and in the background"),
            ButtonPressed = steamSettings?.AutoRefresh == true || epicSettings?.AutoRefresh == true
        };
        _content.AddChild(auto);
        var submit = new Button { Text = T("Importar instalados", "Import installed games"), Disabled = true };
        _content.AddChild(submit);
        var disableAuto = new Button { Text = T("Desactivar actualización automática", "Disable automatic refresh"), Visible = auto.ButtonPressed };
        _content.AddChild(disableAuto);
        var status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _content.AddChild(status);
        var close = AddButton(T("Volver", "Back"), back);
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
            try
            {
                string[] titles;
                if (steam)
                {
                    SteamScan result = await Task.Run(() => SteamScanner.Scan(selected));
                    titles = result.Games.Select(game => game.Title).ToArray();
                    status.Text = Describe(titles.Length, result.OtherApps, result.Unclassified, result.Complete);
                }
                else
                {
                    epicReview = await Task.Run(() => EpicScanner.Scan(selected));
                    titles = epicReview.Games.Select(game => game.Title).ToArray();
                    status.Text = Describe(titles.Length, epicReview.OtherApps, epicReview.Unreadable, epicReview.Complete);
                }
                reviewed = selected;
                foreach (string title in titles)
                    list.AddItem(title);
                list.Visible = list.ItemCount > 0;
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
        list.FocusNeighborTop = list.GetPathTo(scan);
        list.FocusNeighborBottom = list.GetPathTo(auto);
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
