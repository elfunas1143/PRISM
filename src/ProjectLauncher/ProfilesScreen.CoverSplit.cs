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

        // Look «Taller» of the canvas (2026-12-24): the whole cover with its two cuts drawn over it.
        var (window, ui, column) = CreatePrismBox("CoverSplit", T("Dividir carátula", "Split cover"), opener, 1100, 0, heading: false);
        RetireActions(window);
        var dialog = window.Dialog;
        var cancel = BoxHeading(ui, column, T("Dividir carátula", "Split cover"), dialog);
        dialog.PopupHide += image.Dispose;
        int width = image.GetWidth();
        int height = image.GetHeight();
        float shownScale = Math.Min(ui.Px(1020) / width, ui.Px(520) / height);
        var shown = new Vector2(width, height) * shownScale;
        var place = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddChild(place);
        var parts = ui.Column(10);
        place.AddChild(parts);
        var picture = new TextureRect { Name = "CoverSplitPicture", Texture = ImageTexture.CreateFromImage(image), CustomMinimumSize = shown,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore };
        parts.AddChild(picture);
        ColorRect[] lines = [new() { Color = ui.Main, MouseFilter = MouseFilterEnum.Ignore }, new() { Color = ui.Main, MouseFilter = MouseFilterEnum.Ignore }];
        foreach (var cut in lines)
            picture.AddChild(cut);
        var partNames = ui.Label("", 17, 400, ui.Dim, 24, align: HorizontalAlignment.Center, name: "CoverSplitParts");
        parts.AddChild(partNames);

        int spineWidth = Math.Clamp(Mathf.RoundToInt(width * 0.08f), 1, width - 2);
        int initialLeft = (width - spineWidth) / 2;
        var cutGrid = PrismGrid(ui, "CoverCuts", 2, 24);
        column.AddChild(cutGrid);
        (PrismSlider Slider, Label Value) Cut(string name, string caption, int minimum, int maximum, int value)
        {
            var field = ui.Column();
            SetWide(field);
            cutGrid.AddChild(field);
            var texts = ui.Row();
            field.AddChild(texts);
            var label = ui.Label(caption, 17, 400, ui.Soft, 24);
            SetWide(label);
            texts.AddChild(label);
            var number = ui.Label("", 17, 700, line: 24);
            texts.AddChild(number);
            var slider = new PrismSlider(ui, name, caption, 0, 10) { CustomMinimumSize = ui.V(200, 28), FocusMode = FocusModeEnum.All };
            (slider.MaxValue, slider.MinValue, slider.Step, slider.Value) = (maximum, minimum, 1, value);
            field.AddChild(slider);
            return (slider, number);
        }
        var (left, leftText) = Cut("CoverLeftCut", T("Corte izquierdo", "Left cut"), 1, width - 2, initialLeft);
        var (right, rightText) = Cut("CoverRightCut", T("Corte derecho", "Right cut"), 2, width - 1, initialLeft + spineWidth);
        if (replaceExisting)
            column.AddChild(ui.Label(T("Al guardar, se reemplazarán las piezas que ya están asociadas al juego.",
                "Saving replaces the parts already linked to this game."), 18, 400, ui.Soft, 26, wrap: true));
        var status = ui.Label("", 18, 500, ui.Error, 25, wrap: true);
        status.Visible = false;
        column.AddChild(status);
        var foot = ui.Row(24);
        column.AddChild(foot);
        var reverse = new PrismToggle(ui, "CoverFrontOnLeft", T("Portada a la izquierda", "Front cover on the left"), T("Actívalo si la carátula está al revés.", "Turn it on if the cover is the other way round."), false);
        SetWide(reverse);
        foot.AddChild(reverse);
        var save = ui.Button("Apply", replaceExisting ? T("Reemplazar las tres piezas", "Replace the three parts") : T("Guardar las tres piezas", "Save the three parts"), "check", PrismButton.Main, 58);
        foot.AddChild(save);
        Control[] route = [left, right, reverse, save, cancel];
        SetFocusCycle(route);
        reverse.FocusNeighborRight = reverse.GetPathTo(save);
        save.FocusNeighborLeft = save.GetPathTo(reverse);
        save.FocusNeighborRight = new NodePath(".");
        cancel.FocusNeighborLeft = cancel.FocusNeighborRight = new NodePath(".");

        bool refreshing = false;
        left.ValueChanged += _ => Refresh();
        right.ValueChanged += _ => Refresh();
        reverse.Toggled += _ => Refresh();
        save.Pressed += Save;
        Refresh();
        OpenFullScreenWindow(dialog, left);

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
            (lines[0].Position, lines[0].Size) = (new Vector2((float)left.Value * shownScale - ui.Px(1.5f), 0), new Vector2(ui.Px(3), shown.Y));
            (lines[1].Position, lines[1].Size) = (new Vector2((float)right.Value * shownScale - ui.Px(1.5f), 0), new Vector2(ui.Px(3), shown.Y));
            partNames.Text = string.Join("  ·  ", ResourceName(reverse.ButtonPressed ? ResourceKind.FrontCover : ResourceKind.BackCover), ResourceName(ResourceKind.Spine),
                ResourceName(reverse.ButtonPressed ? ResourceKind.BackCover : ResourceKind.FrontCover));
            leftText.Text = $"{left.Value:0} px";
            rightText.Text = $"{right.Value:0} px";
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
                status.Visible = true;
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
