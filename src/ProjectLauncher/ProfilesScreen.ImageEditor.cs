using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private const int MaxEditedImageEdge = 8192;

    private void ShowImageEditor(GameEntry game, GameResource resource, ResourceEditSource source, Button opener,
        Action reopen, Label screenStatus, Action? restored = null)
    {
        Image? image = DecodePresentationImage(source.Image);
        if (image is null)
        {
            screenStatus.Text = T("No se pudo decodificar la imagen.", "Could not decode the image.");
            return;
        }

        // Look «Taller» of the canvas (2026-12-24): the picture at the left with the crop over it, the adjustments at the right.
        var (window, ui, column) = CreatePrismBox("ImageEditor", T("Editar imagen", "Edit image"), opener, 1320, 860, heading: false);
        RetireActions(window);
        var dialog = window.Dialog;
        var cancel = BoxHeading(ui, column, T("Editar imagen", "Edit image"), dialog);
        var columns = ui.Row(34);
        columns.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.AddChild(columns);
        var well = ui.Panel(ui.PanelDark, 18, 0, null, 30, 30);
        SetWide(well);
        columns.AddChild(well);
        var art = new TextureRect
        {
            Name = "CropPreview", CustomMinimumSize = ui.V(120, 175),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Stop
        };
        well.AddChild(art);
        var outline = new Panel { MouseFilter = MouseFilterEnum.Ignore };
        var line = ui.Box(Colors.Transparent, 0, 3, ui.Main);
        line.DrawCenter = false;
        // What the crop leaves out is darkened.
        line.ShadowColor = new Color(0, 0, 0, 0);
        outline.AddThemeStyleboxOverride("panel", line);
        ColorRect[] shades = [.. Enumerable.Range(0, 4).Select(_ => new ColorRect { Color = new Color(9 / 255f, 7 / 255f, 18 / 255f, 0.66f), MouseFilter = MouseFilterEnum.Ignore })];
        foreach (var shade in shades)
            art.AddChild(shade);
        art.AddChild(outline);

        var adjustments = ui.Column(18, "ImageAdjustments");
        adjustments.CustomMinimumSize = ui.V(560, 0);
        columns.AddChild(adjustments);
        var rotation = ui.Row(12);
        var left = ui.Button("RotateLeft", T("Girar a la izquierda", "Turn left"), "rotate-left", height: 52, size: 19, padLeft: 14, padRight: 14);
        var right = ui.Button("RotateRight", T("Girar a la derecha", "Turn right"), "rotate-right", height: 52, size: 19, padLeft: 14, padRight: 14);
        foreach (var button in new[] { left, right })
        {
            SetWide(button);
            button.Alignment = HorizontalAlignment.Center;
            rotation.AddChild(button);
        }
        adjustments.AddChild(rotation);
        var (ratioGroup, ratioFlow) = ChipGroup(ui, T("Recorte", "Crop"), "CropRatio");
        adjustments.AddChild(ratioGroup);
        var ratios = new List<Button>();
        foreach (string text in new[] { T("Libre", "Free"), "1:1", "16:9", "2:3" })
        {
            int own = ratios.Count;
            var chip = ui.Chip($"CropRatio{own}", text, own == 0);
            ratioFlow.AddChild(chip);
            ratios.Add(chip);
        }
        void PickRatio(int index)
        {
            for (int at = 0; at < ratios.Count; at++)
                ui.MarkChip(ratios[at], at == index);
        }

        GridContainer Pair(string name)
        {
            var grid = PrismGrid(ui, name, 2, 10);
            grid.AddThemeConstantOverride("h_separation", ui.Pi(24));
            adjustments.AddChild(grid);
            return grid;
        }
        (PrismSlider Slider, Label Value) Adjust(GridContainer into, string name, string caption, double minimum, double maximum, double step, double value)
        {
            var field = ui.Column();
            SetWide(field);
            into.AddChild(field);
            var texts = ui.Row();
            field.AddChild(texts);
            var label = ui.Label(caption, 17, 400, ui.Soft, 24);
            SetWide(label);
            texts.AddChild(label);
            var number = ui.Label("", 17, 700, line: 24);
            texts.AddChild(number);
            var slider = new PrismSlider(ui, name, caption, 0, 10) { CustomMinimumSize = ui.V(200, 28), FocusMode = FocusModeEnum.All };
            (slider.MinValue, slider.MaxValue, slider.Step, slider.Value) = (minimum, maximum, step, value);
            field.AddChild(slider);
            return (slider, number);
        }
        string[] sides = [T("Izquierda", "Left"), T("Derecha", "Right"), T("Arriba", "Top"), T("Abajo", "Bottom")];
        var margins = Pair("CropMargins");
        var cuts = sides.Select((side, index) => Adjust(margins, $"CropMargin{index}", side, 0, 1, 1, 0)).ToArray();
        var sliders = cuts.Select(cut => cut.Slider).ToArray();
        adjustments.AddChild(ui.Label(T("Imagen", "Image"), 20, 700, ui.Soft, 28));
        var toneGrid = Pair("ImageTones");
        string[] tones = [T("Brillo", "Brightness"), T("Contraste", "Contrast"), T("Saturación", "Saturation")];
        string[] toneNames = ["ImageBrightness", "ImageContrast", "ImageSaturation"];
        var toneParts = tones.Select((tone, index) => Adjust(toneGrid, toneNames[index], tone, 0, 200, 5, 100)).ToArray();
        var toneSliders = toneParts.Select(part => part.Slider).ToArray();
        var (scale, scaleText) = Adjust(toneGrid, "ImageScale", T("Escala", "Scale"), 10, 200, 1, 100);
        var sizeText = ui.Label("", 17, 400, ui.Dim, 24, name: "ImageEditSize");
        adjustments.AddChild(sizeText);
        adjustments.AddChild(PrismUi.Spring(vertical: true));
        var status = ui.Label("", 18, 500, ui.Error, 25, wrap: true, name: "ImageEditStatus");
        adjustments.AddChild(status);
        var foot = ui.Row(12);
        adjustments.AddChild(foot);
        var restore = ui.Button("ImageRestore", T("Restaurar original", "Restore original"), "prism-back", height: 58);
        restore.Visible = resource.Edited;
        foot.AddChild(restore);
        foot.AddChild(PrismUi.Spring());
        var save = ui.Button("Apply", T("Guardar", "Save"), "check", PrismButton.Main, 58);
        foot.AddChild(save);
        int turns = 0;
        var crop = new Rect2I(Vector2I.Zero, image.GetSize());
        Vector2I? dragStart = null;
        Vector2 dragPosition = Vector2.Zero;
        bool busy = false;
        bool synchronizing = false;
        Control[] fields = [left, right, .. ratios, .. sliders, .. toneSliders, scale];
        // Down goes through the adjustments; the chips of the crop are one step.
        Control[] route = [left, right, ratios[0], .. sliders, .. toneSliders, scale];
        var preview = new Image();

        foreach (var chip in ratios)
            chip.Pressed += () =>
            {
                PickRatio(ratios.IndexOf(chip));
                CenterCrop(ratios.IndexOf(chip));
            };
        left.Pressed += () => Rotate(false);
        right.Pressed += () => Rotate(true);
        left.FocusNeighborRight = left.GetPathTo(right);
        right.FocusNeighborLeft = right.GetPathTo(left);
        foreach (var slider in sliders)
            slider.ValueChanged += _ => AdjustMargins();
        scale.ValueChanged += _ => Refresh();
        foreach (var slider in toneSliders)
            slider.ValueChanged += _ =>
            {
                if (busy)
                    return;
                UpdateTexture();
                Refresh();
            };
        art.Resized += PositionOutline;
        dialog.PopupHide += () =>
        {
            art.Resized -= PositionOutline;
            preview.Dispose();
            image.Dispose();
        };
        art.GuiInput += HandlePointer;
        save.Pressed += Save;
        RebuildPreview();
        Refresh();
        restore.Pressed += () => RestoreOriginal(game, resource, source, () =>
        {
            dialog.Hide();
            (restored ?? reopen)();
        }, text => status.Text = text);
        OpenFullScreenWindow(dialog, left);

        void RebuildPreview()
        {
            preview.CopyFrom(image);
            Vector2I size = image.GetSize();
            int longest = Math.Max(size.X, size.Y);
            if (longest > 384)
                preview.Resize(Math.Max(1, 384 * size.X / longest), Math.Max(1, 384 * size.Y / longest), Image.Interpolation.Bilinear);
            UpdateTexture();
        }

        void UpdateTexture()
        {
            using var adjusted = new Image();
            adjusted.CopyFrom(preview);
            ApplyTone(adjusted);
            using var texture = ImageTexture.CreateFromImage(adjusted);
            art.Texture = texture;
        }

        bool HasTone() => toneSliders.Any(slider => slider.Value != 100);

        void ApplyTone(Image target)
        {
            if (HasTone())
                target.AdjustBcs((float)toneSliders[0].Value / 100, (float)toneSliders[1].Value / 100, (float)toneSliders[2].Value / 100);
        }

        Rect2 DisplayedImage()
        {
            Vector2 size = image.GetSize();
            float factor = Mathf.Min(art.Size.X / size.X, art.Size.Y / size.Y);
            Vector2 display = size * factor;
            return new Rect2((art.Size - display) / 2, display);
        }

        void PositionOutline()
        {
            Rect2 display = DisplayedImage();
            Vector2 size = image.GetSize();
            outline.Position = display.Position + (Vector2)crop.Position / size * display.Size;
            outline.Size = (Vector2)crop.Size / size * display.Size;
            var (from, to) = (outline.Position, outline.Position + outline.Size);
            Rect2[] outside =
            [
                new(display.Position, new Vector2(display.Size.X, from.Y - display.Position.Y)), new(new Vector2(display.Position.X, to.Y), new Vector2(display.Size.X, display.End.Y - to.Y)),
                new(new Vector2(display.Position.X, from.Y), new Vector2(from.X - display.Position.X, outline.Size.Y)), new(new Vector2(to.X, from.Y), new Vector2(display.End.X - to.X, outline.Size.Y))
            ];
            for (int index = 0; index < shades.Length; index++)
                (shades[index].Position, shades[index].Size) = (outside[index].Position, outside[index].Size.Max(Vector2.Zero));
        }

        void Refresh()
        {
            if (busy)
                return;
            synchronizing = true;
            Vector2I size = image.GetSize();
            int[] trims = [crop.Position.X, size.X - crop.End.X, crop.Position.Y, size.Y - crop.End.Y];
            for (int index = 0; index < sliders.Length; index++)
            {
                int dimension = index < 2 ? size.X : size.Y;
                sliders[index].MaxValue = Math.Max(0, dimension - trims[index ^ 1] - 1);
                sliders[index].SetValueNoSignal(trims[index]);
                cuts[index].Value.Text = $"{trims[index]} px";
            }
            synchronizing = false;
            Vector2I output = OutputSize();
            scaleText.Text = $"{scale.Value:0} %";
            sizeText.Text = T($"Se guardará a {output.X} × {output.Y} px", $"It will be saved at {output.X} × {output.Y} px");
            for (int index = 0; index < tones.Length; index++)
                toneParts[index].Value.Text = $"{toneSliders[index].Value:0} %";
            bool oversized = output.X > MaxEditedImageEdge || output.Y > MaxEditedImageEdge;
            status.Text = oversized ? T("Reduce la escala para guardar esta imagen.", "Lower the scale to save this image.") : "";
            save.Disabled = oversized || (turns == 0 && crop.Size == size && scale.Value == 100 && !HasTone());
            SetFocusCycle(save.Disabled ? [.. route, cancel] : [.. route, save, cancel]);
            foreach (var chip in ratios.Skip(1))
                (chip.FocusNeighborTop, chip.FocusNeighborBottom) = (chip.GetPathTo(right), chip.GetPathTo(sliders[0]));
            LinkFocus(ratios, vertical: false);
            left.FocusNeighborRight = left.GetPathTo(right);
            right.FocusNeighborLeft = right.GetPathTo(left);
            Control[] ends = [restore, save];
            LinkFocus([.. ends.Where(control => control.Visible && control is Button { Disabled: false })], vertical: false);
            if (restore.Visible)
            {
                restore.FocusNeighborTop = restore.GetPathTo(scale);
                restore.FocusNeighborBottom = restore.GetPathTo(cancel);
                if (save.Disabled)
                    scale.FocusNeighborBottom = scale.GetPathTo(restore);
            }
            PositionOutline();
        }

        Vector2I OutputSize() => new(Math.Max(1, Mathf.RoundToInt((float)(crop.Size.X * scale.Value / 100))),
            Math.Max(1, Mathf.RoundToInt((float)(crop.Size.Y * scale.Value / 100))));

        void AdjustMargins()
        {
            if (busy || synchronizing)
                return;
            int x = (int)sliders[0].Value;
            int y = (int)sliders[2].Value;
            crop = new Rect2I(x, y, image.GetWidth() - x - (int)sliders[1].Value, image.GetHeight() - y - (int)sliders[3].Value);
            PickRatio(0);
            Refresh();
        }

        void CenterCrop(long index)
        {
            if (busy)
                return;
            Vector2I size = image.GetSize();
            if (index == 0)
                crop = new Rect2I(Vector2I.Zero, size);
            else
            {
                float aspect = index == 1 ? 1f : index == 2 ? 16f / 9 : 2f / 3;
                int width = Mathf.Clamp(Mathf.RoundToInt(size.Y * aspect), 1, size.X);
                int height = Mathf.Clamp(Mathf.RoundToInt(width / aspect), 1, size.Y);
                var fitted = new Vector2I(width, height);
                crop = new Rect2I((size - fitted) / 2, fitted);
            }
            Refresh();
        }

        void Rotate(bool clockwise)
        {
            if (busy)
                return;
            Vector2I before = image.GetSize();
            crop = clockwise
                ? new Rect2I(before.Y - crop.End.Y, crop.Position.X, crop.Size.Y, crop.Size.X)
                : new Rect2I(crop.Position.Y, before.X - crop.End.X, crop.Size.Y, crop.Size.X);
            image.Rotate90(clockwise ? ClockDirection.Clockwise : ClockDirection.Counterclockwise);
            turns = (turns + (clockwise ? 1 : 3)) % 4;
            PickRatio(0);
            RebuildPreview();
            Refresh();
        }

        void HandlePointer(InputEvent input)
        {
            if (busy)
                return;
            Rect2 display = DisplayedImage();
            if (!display.HasArea())
                return;
            if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
            {
                if (button.Pressed && display.HasPoint(button.Position))
                {
                    dragStart = PixelAt(button.Position);
                    dragPosition = button.Position;
                    art.AcceptEvent();
                }
                else if (!button.Pressed && dragStart is not null)
                {
                    Drag(button.Position);
                    dragStart = null;
                    art.AcceptEvent();
                }
            }
            else if (input is InputEventMouseMotion motion && dragStart is not null)
            {
                Drag(motion.Position);
                art.AcceptEvent();
            }

            Vector2I PixelAt(Vector2 point) => (Vector2I)(((point - display.Position) / display.Size).Clamp(Vector2.Zero, Vector2.One) * image.GetSize());
            void Drag(Vector2 point)
            {
                if (point.DistanceTo(dragPosition) < 3 || dragStart is not { } start)
                    return;
                Vector2I end = PixelAt(point);
                var minimum = start.Min(end).Min(image.GetSize() - Vector2I.One);
                crop = new Rect2I(minimum, (start.Max(end) - minimum).Max(Vector2I.One));
                PickRatio(0);
                Refresh();
            }
        }

        async void Save()
        {
            busy = true;
            save.Disabled = cancel.Disabled = true;
            foreach (var control in fields)
                control.FocusMode = FocusModeEnum.None;
            try
            {
                using var result = image.GetRegion(crop);
                Vector2I size = OutputSize();
                if (size != crop.Size)
                    result.Resize(size.X, size.Y, Image.Interpolation.Lanczos);
                ApplyTone(result);
                byte[] png = result.SavePngToBuffer();
                bool applied = await Task.Run(() => _database.Resources.SaveImageEdit(game.Id, resource.Kind, resource.Slot, source, png));
                if (!IsInstanceValid(dialog) || !dialog.Visible)
                    return;
                dialog.Hide();
                if (applied)
                    reopen();
                else
                    screenStatus.Text = T("El recurso cambió. Abre la imagen de nuevo.", "The resource changed. Open the image again.");
            }
            catch (Exception error)
            {
                GD.PushWarning($"Image edit unavailable ({error.GetType().Name}).");
                if (!IsInstanceValid(dialog) || !dialog.Visible)
                    return;
                busy = false;
                cancel.Disabled = false;
                foreach (var control in fields)
                    control.FocusMode = FocusModeEnum.All;
                Refresh();
                status.Text = T("No se pudo guardar la edición. Prueba reducir la escala.", "Could not save the edit. Try lowering the scale.");
                save.GrabFocus();
            }
        }
    }

    /// <summary>Takes the edit off a resource, after asking: its original is used again.</summary>
    private void RestoreOriginal(GameEntry game, GameResource item, ResourceEditSource image, Action done, Action<string> say) =>
        ConfirmDataChange(T("¿Restaurar imagen original?", "Restore the original image?"),
            T("La edición aplicada se quitará de este recurso.", "The applied edit will be removed from this resource."),
            T("Restaurar", "Restore"), () =>
            {
                try
                {
                    if (_database.Resources.RestoreOriginalImage(game.Id, item.Kind, item.Slot, image))
                        done();
                    else
                        say(T("El original falta o el recurso cambió.", "The original is missing or the resource changed."));
                }
                catch (Exception error)
                {
                    GD.PushWarning($"Resource image unavailable ({error.GetType().Name}).");
                    say(T("No se pudo abrir o actualizar la imagen.", "Could not open or update the image."));
                }
            });
}
