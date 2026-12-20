using System.Globalization;
using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private async Task CapturePlayTime(LauncherProfile profile, string output, Func<Task> settle, bool editorOnly = false)
    {
        var layouts = _database.GridLayouts;
        var library = _database.Library.ListAll(profile.Id);
        if (library.Count == 0)
            throw new InvalidOperationException("The play time gallery needs at least one locally seeded game.");
        var game = library[0];
        var target = library.First(entry => entry.Availability == GameAvailability.NotInstalled);
        GridServices();
        var now = DateTimeOffset.Now;
        var start = now - TimeSpan.FromHours(12346);
        long session = _database.Sessions.Begin(profile.Id, game.Id, start);
        _database.Sessions.Observe(session, new SessionObservation(start, now.AddSeconds(-1)));
        _database.Sessions.Close(session);
        var styles = Enum.GetValues<PlayTimeStyle>();
        if (!editorOnly)
            await CaptureMatrices();
        else
        {
            var shortStart = now.AddMinutes(-3);
            long shortSession = _database.Sessions.Begin(profile.Id, target.Id, shortStart);
            _database.Sessions.Observe(shortSession, new SessionObservation(shortStart, shortStart.AddMinutes(2)));
            _database.Sessions.Close(shortSession);
        }

        long sample = layouts.CreateWidget(profile.Id, GridWidgetKind.PlayTime);
        ShowGrid(profile);
        await settle();
        ShowGridWidgetEditor(profile, layouts.Widgets(profile.Id).Single(widget => widget.Id == sample), _gridSurface,
            layouts.Arrange(profile.Id, library), null, _ => { });
        var editor = _windowLayer.Active ?? throw new InvalidOperationException("The play time editor did not open.");
        for (int index = 0; index < styles.Length; index++)
        {
            Step(editor, "GridPlayTimeStyle", index);
            var style = (GridStepper)editor.FindChild("GridPlayTimeStyle", true, false);
            if (_windowLayer.Active != editor || style.Text != PlayTimeStyleName(styles[index]))
                throw new InvalidOperationException($"The editor did not show the inline style {styles[index]}.");
        }
        Step(editor, "GridPlayTimeStyle", (int)PlayTimeStyle.Led);
        Step(editor, "GridPlayTimeScope", 1);
        Press(editor, "GridPlayTimeChoose");
        var picker = _windowLayer.Active ?? throw new InvalidOperationException("The game picker did not open.");
        var search = (LineEdit)picker.FindChild("GridPlayTimeSearch", true, false);
        search.Text = "no-such-game-7F8A742";
        search.EmitSignal(LineEdit.SignalName.TextChanged, search.Text);
        if (FindChildrenIn<GridChoiceRow>(picker).Any())
            throw new InvalidOperationException("The game picker did not filter by title.");
        search.Text = target.Title;
        search.EmitSignal(LineEdit.SignalName.TextChanged, search.Text);
        Press(picker, $"GridPlayTimeGame{target.Id}");
        picker.Hide();
        Press(editor, "GridPlayTimeChoose");
        picker = _windowLayer.Active!;
        if (FindChildrenIn<GridChoiceRow>(picker).Any(row => row.Chosen))
            throw new InvalidOperationException("The game picker saved an unconfirmed selection.");
        Press(picker, $"GridPlayTimeGame{target.Id}");
        FindChildrenIn<Button>(picker).Single(button => button.Text == "Seleccionar").EmitSignal(BaseButton.SignalName.Pressed);
        Step(editor, "GridPlayTimePeriod", (int)PlayTimePeriod.Today);
        Step(editor, "GridPlayTimeFormat", (int)PlayTimeFormat.Seconds);
        Step(editor, "GridWidgetSize", 1);
        if (editorOnly)
        {
            Step(editor, "GridPlayTimeStyle", (int)PlayTimeStyle.Crt);
            Step(editor, "GridPlayTimeFormat", (int)PlayTimeFormat.Minutes);
            Step(editor, "GridWidgetSize", 1);
            Step(editor, "GridPlayTimeName", 0);
            Step(editor, "GridPlayTimeImage", 0);
            Step(editor, "GridPlayTime_aberration", 3);
            Step(editor, "GridPlayTime_glow", 3);
            await settle();
            using var screenshot = GetViewport().GetTexture().GetImage();
            if (screenshot.IsEmpty() || screenshot.SaveJpg(Path.Combine(output, "editor-tiempo-jugado.jpg"), 0.94f) != Error.Ok)
                throw new InvalidOperationException("The play time editor capture could not be saved.");
            Step(editor, "GridPlayTimeStyle", (int)PlayTimeStyle.Led);
            Step(editor, "GridPlayTimeFormat", (int)PlayTimeFormat.Seconds);
            Step(editor, "GridWidgetSize", 1);
        }
        FindChildrenIn<Button>(editor).Single(button => button.Text == "Guardar").EmitSignal(BaseButton.SignalName.Pressed);
        var saved = layouts.Widgets(profile.Id).Single(widget => widget.Id == sample);
        if (saved is not { Width: 2, Height: 1, PlayTime: { Style: PlayTimeStyle.Led, Period: PlayTimePeriod.Today, Format: PlayTimeFormat.Seconds } }
            || saved.PlayTime.GameId != target.Id)
            throw new InvalidOperationException("The play time editor did not persist the confirmed options.");
        GD.Print("Gallery: the inline selector showed all 13 styles. Game filter, cancel and save checked.");
        if (editorOnly)
        {
            var clock = new GridClock { Style = GridClockStyle.Circular, CircularLight = true, RingColor = "ae60fa" };
            long clockId = layouts.CreateWidget(profile.Id, GridWidgetKind.Clock, clock: clock);
            ShowGridWidgetEditor(profile, layouts.Widgets(profile.Id).Single(widget => widget.Id == clockId), _gridSurface,
                layouts.Arrange(profile.Id, library), null, _ => { });
            var clockEditor = _windowLayer.Active ?? throw new InvalidOperationException("The clock editor did not open.");
            var reset = (Button)clockEditor.FindChild("GridClockReset", true, false);
            reset.GrabFocus();
            reset.EmitSignal(BaseButton.SignalName.Pressed);
            await settle();
            if (clockEditor.GuiGetFocusOwner()?.Name != "GridClockReset"
                || clockEditor.FindChild("GridClockCircularBackground", true, false) is not GridStepper { Index: 1 })
                throw new InvalidOperationException("The clock style reset did not restore the dark circular dial and keep focus.");
            using var screenshot = GetViewport().GetTexture().GetImage();
            if (screenshot.IsEmpty() || screenshot.SaveJpg(Path.Combine(output, "restablecer-reloj.jpg"), 0.94f) != Error.Ok)
                throw new InvalidOperationException("The clock reset capture could not be saved.");
        }

        static void Press(Window window, string name) =>
            ((BaseButton)window.FindChild(name, true, false)).EmitSignal(BaseButton.SignalName.Pressed);
        static void Step(Window window, string name, int value) => ((GridStepper)window.FindChild(name, true, false)).Choose(value);

        async Task CaptureMatrices()
        {
            var specific = new GridPlayTime { Specific = true, GameId = game.Id, Format = PlayTimeFormat.Seconds, UseLogo = true };
            var sizes = GridWidget.Sizes(GridWidgetKind.PlayTime);
            string[] defaultShots = ["tiempo-jugado-1x1", "tiempo-jugado-2x1"];
            for (int i = 0; i < sizes.Count; i++)
            {
                var size = sizes[i];
                await Matrix([.. styles.Select((style, index) => (style, 0, size, index % 7, index / 7,
                    (index + i) % 3 == 0 ? specific with { Specific = false } : specific))], 7, defaultShots[i], "", i);
            }
            (PlayTimeStyle Style, int Variant)[] variants =
            [
                (PlayTimeStyle.GameBoy, 1), (PlayTimeStyle.GameBoy, 2), (PlayTimeStyle.GameBoy, 3), (PlayTimeStyle.GameBoy, 4),
                (PlayTimeStyle.Crt, 1), (PlayTimeStyle.Crt, 2), (PlayTimeStyle.PhantomThief, 1), (PlayTimeStyle.PhantomThief, 2), (PlayTimeStyle.PhantomThief, 3),
                (PlayTimeStyle.DarkHour, 1), (PlayTimeStyle.DarkHour, 2), (PlayTimeStyle.DarkHour, 3), (PlayTimeStyle.Fog, 1),
                (PlayTimeStyle.Fog, 2), (PlayTimeStyle.Fog, 3), (PlayTimeStyle.Jewel, 1), (PlayTimeStyle.Jewel, 2), (PlayTimeStyle.Jewel, 3)
            ];
            foreach (var group in variants.Chunk(9).Select((entries, index) => (entries, index)))
            {
                var tiles = group.entries.SelectMany((variant, column) => sizes.Select((size, row) =>
                    (variant.Style, variant.Variant, size, column, row, specific with { UseLogo = row == 2, Specific = row != 0 })));
                await Matrix([.. tiles], 9, $"tiempo-jugado-variantes-{group.index + 1}", " · Variantes", 2);
            }
        }

        async Task Matrix((PlayTimeStyle Style, int Variant, (int Width, int Height) Size, int Column, int Row, GridPlayTime Options)[] cards,
            int columns, string filename, string suffix, int layout)
        {
            var viewport = GetViewportRect().Size;
            var layer = new CanvasLayer { Layer = 90 };
            AddChild(layer);
            var board = new ColorRect { Color = new Color("1b2031"), MouseFilter = MouseFilterEnum.Ignore, Size = viewport };
            layer.AddChild(board);
            var heading = new Label { Text = "Tiempo jugado" + suffix, Position = new Vector2(35, 22) };
            heading.AddThemeFontSizeOverride("font_size", 30);
            board.AddChild(heading);
            float cell = (viewport.X - 44) / columns;
            float rowHeight = (viewport.Y - 82) / Math.Max(3, cards.Max(card => card.Row) + 1);
            var withArt = new List<GridTile>();

            foreach (var card in cards)
            {
                var options = (card.Options with { Style = card.Style }).Set("variant", card.Variant.ToString(CultureInfo.InvariantCulture));
                var title = new Label
                {
                    Text = PlayTimeStyleName(card.Style) + (card.Variant == 0 ? "" : $" · {card.Variant}"),
                    Position = new Vector2(22 + card.Column * cell, 66 + card.Row * rowHeight),
                    Size = new Vector2(cell, 23), HorizontalAlignment = HorizontalAlignment.Center,
                    TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
                };
                title.AddThemeFontSizeOverride("font_size", columns <= 7 ? 18 : 14);
                board.AddChild(title);
                float aspect = card.Size.Width == card.Size.Height ? 1 : 2.12f;
                float height = Mathf.Min(rowHeight - 42, Mathf.Min(cell / aspect - 13, card.Size.Height == 2 ? 260 : layout == 0 ? 191 : 210));
                var dimensions = new Vector2(height * aspect, height);
                var tile = new GridTile { Font = GridFont(800), Size = dimensions,
                    Position = title.Position + new Vector2((cell - dimensions.X) / 2, 29 + (rowHeight - 42 - dimensions.Y) / 2) };
                board.AddChild(tile);
                var widget = new GridWidget(-1, GridWidgetKind.PlayTime, null, card.Size.Width, card.Size.Height, PlayTime: options);
                tile.Bind(0, 0, GridTileKind.Widget, widget.Id, "");
                BindPlayTime(tile, widget, profile);
                if (options.Specific)
                    withArt.Add(tile);
                tile.Refresh();
            }
            await settle();
            if (withArt.Any(tile => !tile.PlayTimeHasPicture))
                throw new InvalidOperationException("The play time gallery did not load its locally stored game art.");
            using var screenshot = GetViewport().GetTexture().GetImage();
            if (screenshot.IsEmpty() || screenshot.SaveJpg(Path.Combine(output, filename + ".jpg"), 0.94f) != Error.Ok)
                throw new InvalidOperationException($"The play time capture {filename} could not be saved.");
            layer.QueueFree();
        }
    }
}
