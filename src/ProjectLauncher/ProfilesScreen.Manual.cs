using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private const int ManualPageLimit = 2048;

    private bool HasManual(GameEntry game) =>
        _database.Resources.List(game.Id).Any(resource => resource.Kind == ResourceKind.Manual && resource.Present);

    /// <summary>Pages through the game's manual. Left and right, the bumpers or Page Up and Page Down turn pages.</summary>
    private void ShowManual(GameEntry game, Control? opener)
    {
        GameManual? manual;
        try
        {
            manual = _database.Resources.OpenManual(game.Id);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Manual unavailable ({error.GetType().Name}).");
            manual = null;
        }
        var (dialog, body, close, cancel) = CreatePreferencesDialog("ManualReader", T($"Manual de {game.Title}", $"{game.Title} manual"), opener);
        close.Text = T("Cerrar", "Close");
        cancel.Hide();
        close.Pressed += dialog.Hide;
        var page = new TextureRect
        {
            Name = "ManualPage", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 240)
        };
        body.AddChild(page);
        var number = new Label { Name = "ManualPageNumber", HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(number);
        var turn = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        body.AddChild(turn);
        var previous = new Button { Name = "ManualPrevious", Text = T("Página anterior", "Previous page") };
        var next = new Button { Name = "ManualNext", Text = T("Página siguiente", "Next page") };
        turn.AddChild(previous);
        turn.AddChild(next);
        int current = 0;
        int count = manual?.PageCount ?? 0;
        previous.Pressed += () => Show(current - 1);
        next.Pressed += () => Show(current + 1);
        foreach (var button in new[] { previous, next, close })
            button.GuiInput += input =>
            {
                int step = input switch
                {
                    InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder } or InputEventKey { Pressed: true, Keycode: Key.Pagedown } => 1,
                    InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder } or InputEventKey { Pressed: true, Keycode: Key.Pageup } => -1,
                    _ => 0
                };
                if (step == 0)
                    return;
                button.AcceptEvent();
                Show(current + step);
            };
        dialog.VisibilityChanged += () =>
        {
            if (!dialog.Visible)
                manual?.Dispose();
        };
        if (count > 0)
            Show(0);
        else
        {
            previous.Hide();
            next.Hide();
            number.Text = manual is { Supported: false }
                ? T("Este manual es un PDF. La lectura de PDF todavía no está disponible; puedes añadir el manual como imagen o CBZ.",
                    "This manual is a PDF. PDF reading is not available yet; you can add the manual as an image or CBZ.")
                : T("No se pudo abrir el manual. Revisa el archivo en Recursos.", "The manual could not be opened. Check the file in Resources.");
        }
        SetPreferencesFocus(close, cancel, count > 1 ? [previous, next] : []);
        if (count > 1)
        {
            previous.FocusNeighborRight = previous.GetPathTo(next);
            next.FocusNeighborLeft = next.GetPathTo(previous);
        }
        OpenPreferencesDialog(dialog, new Vector2I(1100, 900), count > 1 ? next : close);

        void Show(int index)
        {
            if (manual is null || count == 0)
                return;
            current = Math.Clamp(index, 0, count - 1);
            Texture2D? texture = null;
            if (manual.ReadPage(current) is { } stored && DecodePresentationImage(stored) is { } image)
            {
                using (image)
                {
                    int longest = Math.Max(image.GetWidth(), image.GetHeight());
                    if (longest > ManualPageLimit)
                        image.Resize(Math.Max(1, image.GetWidth() * ManualPageLimit / longest), Math.Max(1, image.GetHeight() * ManualPageLimit / longest),
                            Image.Interpolation.Bilinear);
                    texture = ImageTexture.CreateFromImage(image);
                }
            }
            page.Texture = texture;
            number.Text = (texture is null ? T("Esta página no se puede mostrar. ", "This page cannot be shown. ") : "")
                + T($"Página {current + 1} de {count}", $"Page {current + 1} of {count}");
            previous.Disabled = current == 0;
            next.Disabled = current == count - 1;
        }
    }
}
