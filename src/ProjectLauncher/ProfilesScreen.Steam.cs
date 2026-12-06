using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private void ShowSteamImport(Action returnToLibrary)
    {
        ClearScreen();
        Action back = () => ShowImportMenu(returnToLibrary);
        _back = back;
        AddHeading(T("Juegos instalados de Steam", "Installed Steam games"));
        SteamScanSettings? settings = _database.Steam.GetSettings();
        var folder = AddTextField(T("Carpeta de Steam", "Steam folder"), settings?.ClientFolder ?? SteamLibrary.FindClientFolder() ?? "", 1024);
        var browse = AddButton(T("Explorar…", "Browse…"), () => SelectPath(folder, GameSource.Rom, true));
        var scan = new Button { Text = T("Detectar juegos", "Detect games") };
        _content.AddChild(scan);
        var list = new ItemList { Name = "SteamDetectedGames", CustomMinimumSize = new Vector2(0, 125), Visible = false, WraparoundItems = false };
        _content.AddChild(list);
        var auto = new CheckBox
        {
            Text = T("Actualizar al abrir y en segundo plano", "Refresh at startup and in the background"),
            ButtonPressed = settings?.AutoRefresh == true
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

        scan.Pressed += async () =>
        {
            string selected = folder.Text.Trim();
            SetBusy(true);
            status.Text = T("Buscando juegos en Steam…", "Looking for Steam games…");
            reviewed = null;
            list.Clear();
            list.Hide();
            try
            {
                SteamScan result = await Task.Run(() => SteamScanner.Scan(selected));
                reviewed = selected;
                foreach (var game in result.Games)
                    list.AddItem(game.Title);
                list.Visible = list.ItemCount > 0;
                if (list.Visible)
                    list.Select(0);
                status.Text = Describe(result);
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
                SteamImportResult result = await Task.Run(() => _database.Steam.Import(selected, refresh));
                status.Text = T($"Añadidos: {result.Added} · Ya en biblioteca: {result.Known}",
                    $"Added: {result.Added} · Already in library: {result.Known}") + "\n" + Describe(result.Scan);
                disableAuto.Visible = refresh;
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
                await Task.Run(_database.Steam.DisableAutoRefresh);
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

        string Describe(SteamScan result) => T($"Juegos detectados: {result.Games.Count} · Otros productos: {result.OtherApps} · Sin clasificar: {result.Unclassified}",
            $"Games detected: {result.Games.Count} · Other products: {result.OtherApps} · Unclassified: {result.Unclassified}")
            + (result.Complete ? "" : T("\nLectura parcial de los datos de Steam.", "\nSteam data was read partially."));

        void Report(Exception error)
        {
            GD.PushWarning($"Steam library unavailable ({error.GetType().Name}).");
            status.Text = T("No se pudo leer la biblioteca de Steam. Comprueba la carpeta indicada.",
                "Could not read the Steam library. Check the selected folder.");
        }
    }
}
