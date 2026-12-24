using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    private void ShowSteamArtwork(LauncherProfile profile, GameEntry game, uint appId,
        IReadOnlyList<GameResource> occupied, Button opener, Action reopen, Label screenStatus)
    {
        string? root = _database.Steam.GetSettings()?.ClientFolder ?? SteamLibrary.FindClientFolder();
        if (root is null)
        {
            screenStatus.Text = T("No se encontró la carpeta de Steam.", "The Steam folder was not found.");
            return;
        }
        SteamArtworkCandidate[][] choices;
        ArtworkRegion region;
        try
        {
            region = _database.Preferences.GetArtworkRegion(game.Id).Effective;
            choices = SteamArtwork.Find(root, appId, region)
                .Where(item => profile.Settings.Resources.Allows(profile.Settings.Interfaces, item.Kind)
                    && occupied.All(resource => resource.Kind != item.Kind))
                .GroupBy(item => item.Kind).Select(group => group.ToArray()).ToArray();
        }
        catch (Exception error)
        {
            GD.PushWarning($"Steam artwork unavailable ({error.GetType().Name}).");
            screenStatus.Text = T("No se pudo leer la caché local de Steam.", "Could not read the local Steam cache.");
            return;
        }
        if (choices.Length == 0)
        {
            screenStatus.Text = T("La caché no contiene imágenes para los tipos habilitados que aún están vacíos.",
                "The cache has no images for the enabled types that are still empty.");
            return;
        }

        var (window, ui, column) = CreatePrismBox("SteamArtwork", T("Arte local de Steam", "Local Steam artwork"), opener, 1000, 0, heading: false);
        RetireActions(window);
        var dialog = window.Dialog;
        var cancel = BoxHeading(ui, column, T("Arte local de Steam", "Local Steam artwork"), dialog);
        if (region != ArtworkRegion.Any)
            column.AddChild(ui.Label(T($"Región preferida: {ArtworkRegionName(region)}", $"Preferred region: {ArtworkRegionName(region)}"), 19, 400, ui.Soft, 27));
        var columns = ui.Row(30);
        column.AddChild(columns);
        var well = ui.Panel(ui.PanelDark, 18, 0, null, 18, 18);
        well.CustomMinimumSize = ui.V(400, 330);
        columns.AddChild(well);
        var art = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore
        };
        well.AddChild(art);
        var body = ui.Column(16);
        SetWide(body);
        columns.AddChild(body);
        var choicesByField = new Dictionary<OptionButton, SteamArtworkCandidate[]>();
        var notice = ui.Label("", 18, 500, ui.Error, 25, wrap: true);
        foreach (var group in choices)
        {
            string kind = ResourceName(group[0].Kind);
            var option = new PrismStepper(ui, "SteamArt" + group[0].Kind, kind);
            ui.Style(option, 18, 500);
            option.AddItem(T("Omitir", "Skip"));
            for (int index = 0; index < group.Length; index++)
            {
                var candidate = group[index];
                string label = candidate.Region == ArtworkRegion.Any ? T("Sin etiqueta regional", "No regional tag") : ArtworkRegionName(candidate.Region);
                option.AddItem($"{label} · {Path.GetFileName(candidate.Path)}");
            }
            option.Select(region == ArtworkRegion.Any || group[0].Region == region || group[0].Region == ArtworkRegion.Any ? 1 : 0);
            body.AddChild(ui.Field(kind, option));
            choicesByField.Add(option, group);
        }
        column.AddChild(notice);
        var foot = ui.Row(12);
        column.AddChild(foot);
        foot.AddChild(PrismUi.Spring());
        var save = ui.Button("Apply", T("Copiar imágenes", "Copy images"), "check", PrismButton.Main, 58);
        foot.AddChild(save);
        var fields = choicesByField.Keys.ToArray();
        foreach (var (option, group) in choicesByField)
        {
            option.FocusEntered += () => Preview(option, group);
            option.ItemSelected += _ => Preview(option, group);
        }
        SetFocusRows(null, [[cancel], .. fields.Select(field => new Control?[] { field }), [save]]);
        OpenFullScreenWindow(dialog, fields[0]);

        void Preview(OptionButton option, SteamArtworkCandidate[] group)
        {
            art.Texture = null;
            notice.Text = "";
            save.Disabled = choicesByField.Keys.All(field => field.Selected == 0);
            SetFocusRows(null, [[cancel], .. fields.Select(field => new Control?[] { field }), [save]]);
            if (option.Selected <= 0)
                return;
            try
            {
                using var image = OpenCandidate(group[option.Selected - 1]);
                if (image is null)
                    throw new InvalidDataException("Unavailable artwork.");
                int edge = Math.Max(image.GetWidth(), image.GetHeight());
                if (edge > 512)
                    image.Resize(Math.Max(1, image.GetWidth() * 512 / edge), Math.Max(1, image.GetHeight() * 512 / edge),
                        Image.Interpolation.Bilinear);
                using var texture = ImageTexture.CreateFromImage(image);
                art.Texture = texture;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                notice.Text = T("La imagen ya no está disponible o no se puede leer.", "The image is unavailable or could not be read.");
            }
        }

        save.Pressed += async () =>
        {
            var selected = choicesByField.Where(pair => pair.Key.Selected > 0)
                .Select(pair => pair.Value[pair.Key.Selected - 1]).ToArray();
            save.Disabled = cancel.Disabled = true;
            foreach (var field in fields)
                field.Disabled = true;
            try
            {
                foreach (var item in selected)
                {
                    using var image = OpenCandidate(item);
                    if (image is null)
                        throw new InvalidDataException("Unavailable artwork.");
                }
                int count = await Task.Run(() => _database.Resources.ImportSteamArtwork(game.Id, appId, root, selected, region));
                if (!IsInstanceValid(dialog) || !dialog.Visible)
                    return;
                dialog.Hide();
                if (count > 0)
                    reopen();
                else
                    screenStatus.Text = T("Los tipos elegidos ya tienen un recurso asociado.", "The selected types already have an associated resource.");
            }
            catch (Exception error)
            {
                GD.PushWarning($"Steam artwork import unavailable ({error.GetType().Name}).");
                if (!IsInstanceValid(dialog) || !dialog.Visible)
                    return;
                notice.Text = T("No se pudieron copiar las imágenes. Revisa la selección o abre la búsqueda de nuevo.",
                    "Could not copy the images. Review the selection or reopen the search.");
                save.Disabled = cancel.Disabled = false;
                foreach (var field in fields)
                    field.Disabled = false;
                save.GrabFocus();
            }
        };
    }

    private static Image? OpenCandidate(SteamArtworkCandidate candidate)
    {
        using var input = File.Open(candidate.Path, FileMode.Open, System.IO.FileAccess.Read, FileShare.Read);
        if (input.Length is <= 0 or > ResourceStore.MaxPresentationImageBytes)
            return null;
        var bytes = new byte[(int)input.Length];
        input.ReadExactly(bytes);
        return DecodePresentationImage(new PresentationImage(Path.GetExtension(candidate.Path), bytes));
    }
}
