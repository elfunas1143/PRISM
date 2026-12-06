using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private void ShowCoverSplit(GameEntry game, ResourceEditSource source, Button opener, Action reopen, Label screenStatus,
        bool replaceExisting)
    {
        var image = DecodePresentationImage(source.Image);
        if (image is null || image.GetWidth() < 3)
        {
            image?.Dispose();
            screenStatus.Text = T("La carátula debe ser una imagen de al menos tres píxeles de ancho.",
                "The cover must be an image at least three pixels wide.");
            return;
        }

        var (dialog, body, save, cancel) = CreatePreferencesDialog("CoverSplit", T("Dividir carátula", "Split cover"), opener);
        dialog.PopupHide += image.Dispose;
        save.Text = replaceExisting ? T("Reemplazar piezas", "Replace parts") : T("Guardar piezas", "Save parts");
        if (replaceExisting)
            body.AddChild(new Label { Text = T("Al guardar, se reemplazarán las piezas que ya están asociadas al juego.",
                "Saving replaces the parts already linked to this game."), AutowrapMode = TextServer.AutowrapMode.WordSmart });

        int width = image.GetWidth();
        int height = image.GetHeight();
        var row = new HBoxContainer();
        body.AddChild(row);
        var previews = new AtlasTexture[3];
        var names = new Label[3];
        using (var texture = ImageTexture.CreateFromImage(image))
        {
            for (int index = 0; index < previews.Length; index++)
            {
                var panel = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                row.AddChild(panel);
                names[index] = new Label { HorizontalAlignment = HorizontalAlignment.Center };
                panel.AddChild(names[index]);
                var region = new AtlasTexture { Atlas = texture, FilterClip = true };
                previews[index] = region;
                panel.AddChild(new TextureRect
                {
                    Texture = region, CustomMinimumSize = new Vector2(0, 108), MouseFilter = MouseFilterEnum.Ignore,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
                });
            }
        }
        dialog.PopupHide += () =>
        {
            foreach (var preview in previews)
                preview.Dispose();
        };

        Label leftText = new();
        Label rightText = new();
        int spineWidth = Math.Clamp(Mathf.RoundToInt(width * 0.08f), 1, width - 2);
        int initialLeft = (width - spineWidth) / 2;
        HSlider left = new() { Name = "CoverLeftCut", MinValue = 1, MaxValue = width - 2, Step = 1, Value = initialLeft,
            AccessibilityName = T("Corte izquierdo", "Left cut"), FocusMode = FocusModeEnum.All };
        HSlider right = new() { Name = "CoverRightCut", MinValue = 2, MaxValue = width - 1, Step = 1, Value = initialLeft + spineWidth,
            AccessibilityName = T("Corte derecho", "Right cut"), FocusMode = FocusModeEnum.All };
        var reverse = new CheckButton { Name = "CoverFrontOnLeft", Text = T("Portada a la izquierda", "Front cover on the left") };
        var status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        foreach (var control in new Control[] { leftText, left, rightText, right, reverse, status })
            body.AddChild(control);
        Control[] route = [left, right, reverse, save, cancel];
        SetFocusCycle(route);
        save.FocusNeighborLeft = save.FocusNeighborRight = save.GetPathTo(cancel);
        cancel.FocusNeighborLeft = cancel.FocusNeighborRight = cancel.GetPathTo(save);

        bool refreshing = false;
        left.ValueChanged += _ => Refresh();
        right.ValueChanged += _ => Refresh();
        reverse.Toggled += _ => Refresh();
        save.Pressed += Save;
        Refresh();
        OpenPreferencesDialog(dialog, new Vector2I(780, 480), left);

        Rect2I Region(int index)
        {
            int a = (int)left.Value;
            int b = (int)right.Value;
            return index switch
            {
                0 => new Rect2I(0, 0, a, height),
                1 => new Rect2I(a, 0, b - a, height),
                _ => new Rect2I(b, 0, width - b, height)
            };
        }

        void Refresh()
        {
            if (refreshing)
                return;
            refreshing = true;
            left.MaxValue = right.Value - 1;
            right.MinValue = left.Value + 1;
            for (int index = 0; index < previews.Length; index++)
                previews[index].Region = Region(index);
            names[0].Text = ResourceName(reverse.ButtonPressed ? ResourceKind.FrontCover : ResourceKind.BackCover);
            names[1].Text = ResourceName(ResourceKind.Spine);
            names[2].Text = ResourceName(reverse.ButtonPressed ? ResourceKind.BackCover : ResourceKind.FrontCover);
            leftText.Text = T($"Corte izquierdo · {left.Value:0} px", $"Left cut · {left.Value:0} px");
            rightText.Text = T($"Corte derecho · {right.Value:0} px", $"Right cut · {right.Value:0} px");
            refreshing = false;
        }

        async void Save()
        {
            save.Disabled = cancel.Disabled = reverse.Disabled = true;
            left.Editable = right.Editable = false;
            try
            {
                int frontIndex = reverse.ButtonPressed ? 0 : 2;
                byte[] front = Encode(frontIndex);
                byte[] spine = Encode(1);
                byte[] back = Encode(2 - frontIndex);
                bool saved = await Task.Run(() => _database.Resources.SaveCoverParts(game.Id, source, front, spine, back, replaceExisting));
                if (!IsInstanceValid(dialog) || !dialog.Visible)
                    return;
                dialog.Hide();
                if (saved)
                    reopen();
                else
                    screenStatus.Text = T("La carátula o sus piezas cambiaron. Abre la división de nuevo.",
                        "The cover or its parts changed. Open the split editor again.");
            }
            catch (Exception error)
            {
                GD.PushWarning($"Could not split cover ({error.GetType().Name}).");
                if (!IsInstanceValid(dialog) || !dialog.Visible)
                    return;
                status.Text = T("No se pudieron guardar las piezas. Comprueba el espacio y el tamaño de la imagen.",
                    "Could not save the parts. Check free space and the image size.");
                save.Disabled = cancel.Disabled = reverse.Disabled = false;
                left.Editable = right.Editable = true;
                save.GrabFocus();
            }
        }

        byte[] Encode(int index)
        {
            using var part = image.GetRegion(Region(index));
            return part.SavePngToBuffer();
        }
    }
}
