using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private const int MaxEditedImageEdge = 8192;

    private void ShowImageEditor(GameEntry game, GameResource resource, ResourceEditSource source, Button opener,
        Action reopen, Label screenStatus)
    {
        Image? image = DecodePresentationImage(source.Image);
        if (image is null)
        {
            screenStatus.Text = T("No se pudo decodificar la imagen.", "Could not decode the image.");
            return;
        }

        var (dialog, body, save, cancel) = CreatePreferencesDialog("ImageEditor", T("Editar imagen", "Edit image"), opener);
        save.Text = T("Guardar edición", "Save edit");
        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 12);
        body.AddChild(columns);
        var art = new TextureRect
        {
            Name = "CropPreview", CustomMinimumSize = new Vector2(120, Mathf.Clamp(GetWindow().Size.Y - 185, 175, 420)),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Stop, ClipContents = true
        };
        columns.AddChild(art);
        var outline = new Panel { MouseFilter = MouseFilterEnum.Ignore };
        using (var line = new StyleBoxFlat
        {
            DrawCenter = false, BorderColor = Colors.Yellow, BorderWidthLeft = 2, BorderWidthRight = 2,
            BorderWidthTop = 2, BorderWidthBottom = 2
        })
            outline.AddThemeStyleboxOverride("panel", line);
        art.AddChild(outline);

        var adjustmentScroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true,
            CustomMinimumSize = new Vector2(205, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        columns.AddChild(adjustmentScroll);
        var adjustments = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        adjustmentScroll.AddChild(adjustments);
        var rotation = new HBoxContainer();
        var left = new Button { Name = "RotateLeft", Text = T("Girar ↶", "Rotate ↶"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var right = new Button { Name = "RotateRight", Text = T("Girar ↷", "Rotate ↷"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        rotation.AddChild(left);
        rotation.AddChild(right);
        adjustments.AddChild(rotation);

        var ratio = new OptionButton { Name = "CropRatio" };
        ratio.AddItem(T("Recorte libre", "Free crop"));
        ratio.AddItem("1:1");
        ratio.AddItem("16:9");
        ratio.AddItem("2:3");
        ratio.Select(0);
        adjustments.AddChild(ratio);

        string[] sides = [T("Izquierda", "Left"), T("Derecha", "Right"), T("Arriba", "Top"), T("Abajo", "Bottom")];
        var sliders = new HSlider[sides.Length];
        var labels = new Label[sides.Length];
        for (int index = 0; index < sides.Length; index++)
        {
            var label = new Label();
            var slider = new HSlider { Name = $"CropMargin{index}", Step = 1, FocusMode = FocusModeEnum.All, AccessibilityName = sides[index] };
            labels[index] = label;
            sliders[index] = slider;
            adjustments.AddChild(label);
            adjustments.AddChild(slider);
        }
        var scaleText = new Label();
        var scale = new HSlider { Name = "ImageScale", MinValue = 10, MaxValue = 200, Step = 1, Value = 100,
            FocusMode = FocusModeEnum.All, AccessibilityName = T("Escala", "Scale") };
        adjustments.AddChild(scaleText);
        adjustments.AddChild(scale);
        string[] tones = [T("Brillo", "Brightness"), T("Contraste", "Contrast"), T("Saturación", "Saturation")];
        string[] toneNames = ["ImageBrightness", "ImageContrast", "ImageSaturation"];
        var toneSliders = new HSlider[tones.Length];
        var toneLabels = new Label[tones.Length];
        for (int index = 0; index < tones.Length; index++)
        {
            var label = new Label();
            var slider = new HSlider { Name = toneNames[index], MinValue = 0, MaxValue = 200, Step = 5, Value = 100,
                FocusMode = FocusModeEnum.All, AccessibilityName = tones[index] };
            toneLabels[index] = label;
            toneSliders[index] = slider;
            adjustments.AddChild(label);
            adjustments.AddChild(slider);
        }
        var status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        int turns = 0;
        var crop = new Rect2I(Vector2I.Zero, image.GetSize());
        Vector2I? dragStart = null;
        Vector2 dragPosition = Vector2.Zero;
        bool busy = false;
        bool synchronizing = false;
        Control[] fields = [left, right, ratio, .. sliders, scale, .. toneSliders];
        var preview = new Image();

        left.Pressed += () => Rotate(false);
        right.Pressed += () => Rotate(true);
        left.FocusNeighborRight = left.GetPathTo(right);
        right.FocusNeighborLeft = right.GetPathTo(left);
        ratio.ItemSelected += CenterCrop;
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
        OpenPreferencesDialog(dialog, new Vector2I(820, 610), left);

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
        }

        void Refresh()
        {
            if (busy)
                return;
            synchronizing = true;
            Vector2I size = image.GetSize();
            int[] margins = [crop.Position.X, size.X - crop.End.X, crop.Position.Y, size.Y - crop.End.Y];
            for (int index = 0; index < sliders.Length; index++)
            {
                int dimension = index < 2 ? size.X : size.Y;
                sliders[index].MaxValue = dimension - margins[index ^ 1] - 1;
                sliders[index].SetValueNoSignal(margins[index]);
                labels[index].Text = $"{sides[index]} · {margins[index]} px";
            }
            synchronizing = false;
            Vector2I output = OutputSize();
            scaleText.Text = T($"Escala {scale.Value:0}% · {output.X} × {output.Y} px", $"Scale {scale.Value:0}% · {output.X} × {output.Y} px");
            for (int index = 0; index < tones.Length; index++)
                toneLabels[index].Text = $"{tones[index]} · {toneSliders[index].Value:0}%";
            bool oversized = output.X > MaxEditedImageEdge || output.Y > MaxEditedImageEdge;
            status.Text = oversized ? T("Reduce la escala para guardar esta imagen.", "Lower the scale to save this image.") : "";
            save.Disabled = oversized || (turns == 0 && crop.Size == size && scale.Value == 100 && !HasTone());
            SetFocusCycle(save.Disabled ? [.. fields, cancel] : [.. fields, save, cancel]);
            save.FocusNeighborLeft = save.FocusNeighborRight = save.GetPathTo(cancel);
            cancel.FocusNeighborLeft = cancel.FocusNeighborRight = cancel.GetPathTo(save.Disabled ? cancel : save);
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
            ratio.Select(0);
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
            ratio.Select(0);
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
                ratio.Select(0);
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
}
