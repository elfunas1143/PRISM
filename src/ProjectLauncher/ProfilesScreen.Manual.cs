using Godot;
using ProjectLauncher.Core;
using ProjectLauncher.Pdf.Windows;

public partial class ProfilesScreen
{
    private const int ManualPageLimit = 2048;

    private bool HasManual(GameEntry game) =>
        _database.Resources.List(game.Id).Any(resource => resource.Kind == ResourceKind.Manual && resource.Present);

    /// <summary>Pages through the game's manual. Left and right, the bumpers or Page Up and Page Down turn pages.</summary>
    private void ShowManual(long profileId, GameEntry game, Control? opener)
    {
        GameManual? manual;
        try
        {
            manual = _database.Resources.OpenManual(game.Id, new WindowsPdfRenderer());
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            GD.Print($"Manual unavailable ({error.GetType().Name}).");
            manual = null;
        }
        var (dialog, body, close, cancel) = CreatePreferencesDialog("ManualReader", T($"Manual de {game.Title}", $"{game.Title} manual"), opener);
        close.Text = T("Cerrar", "Close");
        cancel.Hide();
        close.Pressed += dialog.Hide;
        var canvas = new Control
        {
            Name = "ManualCanvas", ClipContents = true, SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 120)
        };
        body.SizeFlagsVertical = SizeFlags.ExpandFill;
        body.AddChild(canvas);
        var page = new TextureRect
        {
            Name = "ManualPage", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore
        };
        canvas.AddChild(page);
        var number = new Label { Name = "ManualPageNumber", HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(number);
        var turn = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        body.AddChild(turn);
        var previous = new Button { Name = "ManualPrevious", Text = T("Página anterior", "Previous page") };
        var next = new Button { Name = "ManualNext", Text = T("Página siguiente", "Next page") };
        turn.AddChild(previous);
        turn.AddChild(next);
        var fullscreen = new Button { Name = "ManualFullscreen", Text = T("Pantalla completa", "Full screen") };
        turn.AddChild(fullscreen);
        var host = GetWindow();
        var previousMode = host.Mode;
        bool expanded = false;
        Rect2I previousBounds = default;
        float zoom = 1;
        Vector2 offset = Vector2.Zero;
        canvas.Resized += LayoutPage;
        fullscreen.Pressed += ToggleFullscreen;
        int current = 0;
        int count = manual?.PageCount ?? 0;
        previous.Pressed += () => Show(current - 1);
        next.Pressed += () => Show(current + 1);
        dialog.WindowInput += HandleInput;
        dialog.VisibilityChanged += () =>
        {
            if (!dialog.Visible)
            {
                if (expanded)
                    host.Mode = previousMode;
                manual?.Dispose();
            }
        };
        if (count > 0)
            Show(_database.Resources.GetManualPage(profileId, game.Id));
        else
        {
            previous.Hide();
            next.Hide();
            fullscreen.Hide();
            number.Text = T("No se pudo abrir el manual. Revisa el archivo en Recursos.", "The manual could not be opened. Check the file in Resources.");
        }
        SetFocusCycle(new Control[] { previous, next, fullscreen, close }.Where(control => control.Visible).ToArray());
        if (count > 1)
        {
            previous.FocusNeighborRight = previous.GetPathTo(next);
            next.FocusNeighborLeft = next.GetPathTo(previous);
        }
        OpenPreferencesDialog(dialog, new Vector2I(1100, 900), count > 1 ? (next.Disabled ? previous : next) : close);

        void LayoutPage()
        {
            if (page.Texture is not { } texture || canvas.Size.X <= 0 || canvas.Size.Y <= 0)
                return;
            var original = texture.GetSize();
            page.Size = original * Mathf.Min(canvas.Size.X / original.X, canvas.Size.Y / original.Y) * zoom;
            Vector2 limit = ((page.Size - canvas.Size) / 2).Max(Vector2.Zero);
            offset = offset.Clamp(-limit, limit);
            page.Position = (canvas.Size - page.Size) / 2 + offset;
        }

        void ToggleFullscreen()
        {
            expanded = !expanded;
            if (expanded)
            {
                previousMode = host.Mode;
                previousBounds = new Rect2I(dialog.Position, dialog.Size);
                host.Mode = Window.ModeEnum.Fullscreen;
                dialog.Position = Vector2I.Zero;
                dialog.Size = host.Size;
            }
            else
            {
                host.Mode = previousMode;
                dialog.Size = previousBounds.Size;
                dialog.Position = previousBounds.Position;
            }
            fullscreen.Text = expanded ? T("Salir de pantalla completa", "Exit full screen") : T("Pantalla completa", "Full screen");
        }

        void HandleInput(InputEvent input)
        {
            if (count == 0) return;
            switch (input)
            {
                case InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder }:
                case InputEventKey { Pressed: true, Keycode: Key.Pagedown }:
                    Show(current + 1); break;
                case InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder }:
                case InputEventKey { Pressed: true, Keycode: Key.Pageup }:
                    Show(current - 1); break;
                case InputEventKey { Pressed: true, Keycode: Key.Right or Key.Left } arrow when zoom == 1:
                    Show(current + (arrow.Keycode == Key.Right ? 1 : -1)); break;
                case InputEventKey { Pressed: true, Keycode: Key.F11 }:
                    ToggleFullscreen(); break;
                case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }:
                case InputEventJoypadMotion { Axis: JoyAxis.TriggerRight, AxisValue: > 0.5f }:
                case InputEventKey { Pressed: true, Keycode: Key.Plus or Key.Equal or Key.KpAdd }:
                    zoom = Math.Min(4, zoom * 1.25f); break;
                case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }:
                case InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft, AxisValue: > 0.5f }:
                case InputEventKey { Pressed: true, Keycode: Key.Minus or Key.KpSubtract }:
                    zoom = Math.Max(1, zoom / 1.25f); break;
                case InputEventMouseMotion { ButtonMask: MouseButtonMask.Left } drag when zoom > 1:
                    offset += drag.Relative; break;
                default:
                    if (zoom <= 1) return;
                    if (input.IsActionPressed("ui_left", true)) offset.X += 64;
                    else if (input.IsActionPressed("ui_right", true)) offset.X -= 64;
                    else if (input.IsActionPressed("ui_up", true)) offset.Y += 64;
                    else if (input.IsActionPressed("ui_down", true)) offset.Y -= 64;
                    else return;
                    break;
            }
            dialog.SetInputAsHandled();
            LayoutPage();
        }

        void Show(int index)
        {
            if (manual is null || count == 0)
                return;
            current = Math.Clamp(index, 0, count - 1);
            offset = Vector2.Zero;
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
            LayoutPage();
            if (texture is not null)
                _database.Resources.SaveManualPage(profileId, game.Id, current);
            number.Text = (texture is null ? T("Esta página no se puede mostrar. ", "This page cannot be shown. ") : "")
                + T($"Página {current + 1} de {count}", $"Page {current + 1} of {count}");
            previous.Disabled = current == 0;
            next.Disabled = current == count - 1;
        }
    }
}
