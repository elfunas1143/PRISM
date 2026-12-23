using Godot;
using ProjectLauncher.Core;
using ProjectLauncher.Pdf.Windows;

public partial class ProfilesScreen
{
    private const int ManualPageLimit = 2048;

    /// <summary>How long each half of a page turn takes, in seconds (R4).</summary>
    private const double ManualTurnHalf = 0.17;

    private bool HasManual(GameEntry game) =>
        _database.Resources.List(game.Id).Any(resource => resource.Kind == ResourceKind.Manual && resource.Present);

    /// <summary>
    /// Pages through the game's manual. Left and right, the bumpers or Page Up and Page Down turn pages. In a wide
    /// window the manual opens as a booklet (R4): the cover alone on the right, then facing pages (2–3, 4–5…), and the
    /// page turns over the spine; in a narrow window one page is shown at a time.
    /// </summary>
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
        bool reduceMotion = _display.ReduceMotion;
        var (dialog, body, close, cancel) = CreatePreferencesDialog("ManualReader", T($"Manual de {game.Title}", $"{game.Title} manual"), opener);
        close.Text = T("Cerrar", "Close");
        cancel.Hide();
        close.Pressed += dialog.Hide;
        // The window fits its content, so the pages ask for most of the screen's height.
        var host = GetWindow();
        var canvas = new Control
        {
            Name = "ManualCanvas", ClipContents = true, SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, Math.Clamp(host.Size.Y * 0.68f, 120, 760))
        };
        body.SizeFlagsVertical = SizeFlags.ExpandFill;
        body.AddChild(canvas);
        TextureRect Sheet(string name) => new()
        {
            Name = name, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore
        };
        // The page in view (in a booklet, the left page of the pair, or the cover) and the page facing it.
        var page = Sheet("ManualPage");
        var facing = Sheet("ManualFacing");
        facing.Visible = false;
        canvas.AddChild(page);
        canvas.AddChild(facing);
        // A soft shadow along the spine makes the pair read as a bound booklet.
        var spine = new TextureRect
        {
            Name = "ManualSpine", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore, Visible = false,
            Texture = new GradientTexture2D
            {
                Width = 64, Height = 4,
                Gradient = new Gradient
                {
                    Offsets = [0, 0.5f, 1],
                    Colors = [new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.32f), new Color(0, 0, 0, 0)]
                }
            }
        };
        canvas.AddChild(spine);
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
        var previousMode = host.Mode;
        bool expanded = false;
        Rect2I previousBounds = default;
        float zoom = 1;
        Vector2 offset = Vector2.Zero;
        int current = 0;
        int count = manual?.PageCount ?? 0;
        bool booklet = false;
        // Pages are rendered away from the main thread, which also feeds the music: the reader first moves to a page
        // (goal) and shows it (current) when it is ready.
        int goal = 0;
        bool goalBooklet = false, goalAnimated = false, showing = true, rendering = false, closed = false;
        var cache = new Dictionary<int, Texture2D?>();
        var recent = new List<int>();
        Tween? turning = null;
        var leaves = new List<Control>();
        canvas.Resized += () =>
        {
            // Resizing may switch between one page and the booklet.
            if (count > 0 && Booklet() != goalBooklet)
                Show(goal, animate: false);
            else
                LayoutPage();
        };
        fullscreen.Pressed += ToggleFullscreen;
        previous.Pressed += () => Show(Step(-1));
        next.Pressed += () => Show(Step(1));
        dialog.WindowInput += HandleInput;
        dialog.VisibilityChanged += () =>
        {
            if (!dialog.Visible)
            {
                if (expanded)
                    host.Mode = previousMode;
                // A page still on its way is remembered too.
                if (!showing && manual is not null)
                    _database.Resources.SaveManualPage(profileId, game.Id, goal);
                closed = true;
                if (!rendering)
                    manual?.Dispose();
            }
        };
        if (count > 0)
            Show(_database.Resources.GetManualPage(profileId, game.Id), animate: false);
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
        OpenPreferencesDialog(dialog, new Vector2I(1400, 980), count > 1 ? (next.Disabled ? previous : next) : close);

        // Facing pages need a landscape canvas; a portrait or tiny one shows one page at a time.
        bool Booklet() => count > 1 && (canvas.Size.Y > 0 ? canvas.Size.X >= canvas.Size.Y * 1.1f : host.Size.X >= host.Size.Y);

        // The first page of the pair that shows a page: the cover alone, then 2–3, 4–5…
        int PairStart(int index) => !goalBooklet || index <= 0 ? Math.Max(0, index) : index % 2 == 1 ? index : index - 1;

        int Step(int direction)
        {
            if (!goalBooklet)
                return goal + direction;
            if (direction > 0)
                return goal == 0 ? 1 : goal + 2;
            return goal <= 1 ? 0 : goal - 2;
        }

        int FacingIndex(int start) => goalBooklet && start > 0 && start + 1 < count ? start + 1 : -1;

        // Where the pages go: a single page centred; a pair meets at the spine in the centre, the cover on its right.
        (Rect2? Left, Rect2? Right, Rect2? Single) Places(Texture2D? first, Texture2D? second, int start)
        {
            if (first is null || canvas.Size.X <= 0 || canvas.Size.Y <= 0)
                return (null, null, null);
            var a = first.GetSize();
            if (!booklet)
            {
                var size = a * Mathf.Min(canvas.Size.X / a.X, canvas.Size.Y / a.Y) * zoom;
                Vector2 limit = ((size - canvas.Size) / 2).Max(Vector2.Zero);
                offset = offset.Clamp(-limit, limit);
                return (null, null, new Rect2((canvas.Size - size) / 2 + offset, size));
            }
            var b = second?.GetSize() ?? a;
            float ratio = Math.Max(a.X / a.Y, b.X / b.Y);
            float height = Math.Min(canvas.Size.Y, canvas.Size.X / (2 * ratio)) * zoom;
            var spread = new Vector2(2 * ratio * height, height);
            Vector2 room = ((spread - canvas.Size) / 2).Max(Vector2.Zero);
            offset = offset.Clamp(-room, room);
            var centre = canvas.Size / 2 + offset;
            Rect2 Page(Vector2 original, bool left)
            {
                var size = new Vector2(original.X / original.Y * height, height);
                return new Rect2(new Vector2(left ? centre.X - size.X : centre.X, centre.Y - height / 2), size);
            }
            if (start == 0)
                return (null, Page(a, false), null);
            return (Page(a, true), second is null ? null : Page(b, false), null);
        }

        void LayoutPage()
        {
            var (left, right, single) = Places(page.Texture, facing.Visible ? facing.Texture : null, current);
            if (single is { } alone)
            {
                page.Position = alone.Position;
                page.Size = alone.Size;
                spine.Visible = false;
                return;
            }
            if (left is null && right is null)
                return;
            var mine = current == 0 ? right!.Value : left!.Value;
            page.Position = mine.Position;
            page.Size = mine.Size;
            if (facing.Visible && right is { } other && current > 0)
            {
                facing.Position = other.Position;
                facing.Size = other.Size;
            }
            float x = (left ?? right)!.Value.Position.X + (left is { } l ? l.Size.X : 0);
            float height = mine.Size.Y;
            spine.Visible = true;
            spine.Size = new Vector2(Math.Max(12, height * 0.06f), height);
            spine.Position = new Vector2(x - spine.Size.X / 2, mine.Position.Y);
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
                    Show(Step(1)); break;
                case InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder }:
                case InputEventKey { Pressed: true, Keycode: Key.Pageup }:
                    Show(Step(-1)); break;
                case InputEventKey { Pressed: true, Keycode: Key.Right or Key.Left } arrow when zoom == 1:
                    Show(Step(arrow.Keycode == Key.Right ? 1 : -1)); break;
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
            FinishTurn();
            LayoutPage();
        }

        // The next page to render: first the ones the reader waits for, then the following and the previous turn.
        int NextToRender()
        {
            foreach (int start in new[] { goal, Step(1), Step(-1) })
            {
                if (start < 0 || start >= count)
                    continue;
                if (!cache.ContainsKey(start))
                    return start;
                if (FacingIndex(start) is >= 0 and var other && !cache.ContainsKey(other))
                    return other;
            }
            return -1;
        }

        void Render()
        {
            if (rendering || closed || manual is null || NextToRender() is not (>= 0 and var index))
                return;
            rendering = true;
            _ = Task.Run(() =>
            {
                Image? image = null;
                try { image = ReadManualImage(manual, index); }
                catch (Exception error) { GD.Print($"Manual page unavailable ({error.GetType().Name})."); }
                Callable.From(() => Rendered(index, image)).CallDeferred();
            });
        }

        void Rendered(int index, Image? image)
        {
            rendering = false;
            using (image)
            {
                if (closed || !IsInstanceValid(dialog))
                {
                    manual?.Dispose();
                    return;
                }
                cache[index] = image is null ? null : ImageTexture.CreateFromImage(image);
            }
            // Rendered pages are kept for the last few pairs, so turning back and forth does not render again.
            recent.Add(index);
            while (recent.Count > 8)
            {
                int oldest = recent.FindIndex(page => page != goal && page != FacingIndex(goal) && page != index);
                cache.Remove(recent[oldest]);
                recent.RemoveAt(oldest);
            }
            Display();
            Render();
        }

        // Moves the reader to a page. The number and the buttons answer at once; the page follows when it is ready.
        void Show(int index, bool animate = true)
        {
            if (manual is null || count == 0)
                return;
            goalBooklet = Booklet();
            int target = PairStart(Math.Clamp(index, 0, count - 1));
            // Turning past the last pair or before the cover changes nothing.
            if (animate && target == goal)
                return;
            goal = target;
            goalAnimated = animate;
            showing = false;
            Describe();
            Display();
            Render();
        }

        void Describe()
        {
            int other = FacingIndex(goal);
            string pages = other >= 0
                ? T($"Páginas {goal + 1}–{other + 1} de {count}", $"Pages {goal + 1}–{other + 1} of {count}")
                : T($"Página {goal + 1} de {count}", $"Page {goal + 1} of {count}");
            bool broken = cache.TryGetValue(goal, out var known) && known is null;
            number.Text = (broken ? T("Esta página no se puede mostrar. ", "This page cannot be shown. ") : "") + pages;
            previous.Disabled = goal == 0;
            next.Disabled = Step(1) >= count;
        }

        void Display()
        {
            int other = FacingIndex(goal);
            if (showing || !cache.TryGetValue(goal, out var texture) || (other >= 0 && !cache.ContainsKey(other)))
                return;
            showing = true;
            bool animate = goalAnimated && page.Texture is not null && booklet == goalBooklet && goal != current;
            int before = current;
            Texture2D? beforeLeft = before == 0 ? null : page.Texture, beforeRight = before == 0 ? page.Texture : facing.Visible ? facing.Texture : null;
            var beforePlaces = Places(page.Texture, facing.Visible ? facing.Texture : null, before);
            FinishTurn();
            booklet = goalBooklet;
            current = goal;
            offset = Vector2.Zero;
            page.Texture = texture;
            facing.Texture = other >= 0 ? cache[other] : null;
            facing.Visible = facing.Texture is not null;
            LayoutPage();
            if (texture is not null)
                _database.Resources.SaveManualPage(profileId, game.Id, current);
            Describe();
            if (animate && !reduceMotion && IsInsideTree())
            {
                if (booklet)
                    TurnLeaf(current > before, beforeLeft, beforeRight, beforePlaces.Left, beforePlaces.Right);
                else
                    Slide(current > before);
            }
        }

        // One page at a time: the new page slides in a little from the side it comes from.
        void Slide(bool forward)
        {
            var home = page.Position;
            page.Position = home + new Vector2(forward ? 36 : -36, 0);
            page.Modulate = new Color(1, 1, 1, 0);
            turning = page.CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            turning.TweenProperty(page, "position", home, UniversalMotion.PageChange);
            turning.TweenProperty(page, "modulate:a", 1.0f, UniversalMotion.PageChange);
        }

        // A booklet: the page lifts from one side, folds over the spine and lands on the other. While it turns, the
        // side it lands on keeps the page it will cover.
        void TurnLeaf(bool forward, Texture2D? oldLeft, Texture2D? oldRight, Rect2? oldLeftPlace, Rect2? oldRightPlace)
        {
            var now = Places(page.Texture, facing.Visible ? facing.Texture : null, current);
            Texture2D? lifted = forward ? oldRight : oldLeft;
            Rect2? liftedPlace = forward ? oldRightPlace : oldLeftPlace;
            Texture2D? landing = forward ? (current == 0 ? null : page.Texture) : (current == 0 ? page.Texture : facing.Visible ? facing.Texture : null);
            Rect2? landingPlace = forward ? now.Left : now.Right;
            Texture2D? kept = forward ? oldLeft : oldRight;
            Rect2? keptPlace = forward ? oldLeftPlace : oldRightPlace;
            TextureRect Leaf(Texture2D texture, Rect2 place)
            {
                var leaf = Sheet("ManualLeaf");
                leaf.Texture = texture;
                leaf.Position = place.Position;
                leaf.Size = place.Size;
                canvas.AddChild(leaf);
                leaves.Add(leaf);
                return leaf;
            }
            if (kept is not null && keptPlace is { } keep)
                Leaf(kept, keep);
            canvas.MoveChild(spine, -1);
            turning = canvas.CreateTween();
            if (lifted is not null && liftedPlace is { } from)
            {
                var leaf = Leaf(lifted, from);
                // The fold is at the spine: the left edge of a right page, the right edge of a left page.
                leaf.PivotOffset = new Vector2(forward ? 0 : from.Size.X, from.Size.Y / 2);
                turning.TweenProperty(leaf, "scale:x", 0.0f, ManualTurnHalf).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
                turning.Parallel().TweenProperty(leaf, "modulate", new Color(0.72f, 0.72f, 0.72f), ManualTurnHalf);
                turning.TweenCallback(Callable.From(() => leaf.Visible = false));
            }
            if (landing is not null && landingPlace is { } to)
            {
                var leaf = Leaf(landing, to);
                leaf.PivotOffset = new Vector2(forward ? to.Size.X : 0, to.Size.Y / 2);
                leaf.Scale = new Vector2(0, 1);
                leaf.Modulate = new Color(0.72f, 0.72f, 0.72f);
                turning.TweenProperty(leaf, "scale:x", 1.0f, ManualTurnHalf).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
                turning.Parallel().TweenProperty(leaf, "modulate", Colors.White, ManualTurnHalf);
            }
            turning.TweenCallback(Callable.From(FinishTurn));
        }

        void FinishTurn()
        {
            if (turning is { } running && running.IsValid())
                running.Kill();
            turning = null;
            foreach (var leaf in leaves)
            {
                if (IsInstanceValid(leaf))
                    leaf.QueueFree();
            }
            leaves.Clear();
            page.Modulate = Colors.White;
        }
    }

    /// <summary>A manual page at reading size. Slow (a PDF page takes over 100 ms): never on the main thread.</summary>
    private static Image? ReadManualImage(GameManual manual, int index)
    {
        if (manual.ReadPage(index) is not { } stored || DecodePresentationImage(stored) is not { } image)
            return null;
        int longest = Math.Max(image.GetWidth(), image.GetHeight());
        if (longest > ManualPageLimit)
            image.Resize(Math.Max(1, image.GetWidth() * ManualPageLimit / longest), Math.Max(1, image.GetHeight() * ManualPageLimit / longest),
                Image.Interpolation.Bilinear);
        return image;
    }
}
