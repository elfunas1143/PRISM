using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private string GameStatusLabel(GameStatus status) => status switch
    {
        GameStatus.Playing => T("Jugando", "Playing"),
        GameStatus.Completed => T("Completado", "Completed"),
        GameStatus.Abandoned => T("Abandonado", "Abandoned"),
        _ => T("Pendiente", "Pending")
    };

    private string PersonalGameSummary(PersonalGameDetails details)
    {
        string rating = details.Rating is { } stars ? $"{stars} / 5" : T("Sin valorar", "Unrated");
        string favorite = details.Favorite ? " · " + T("Favorito", "Favorite") : "";
        return $"{GameStatusLabel(details.Status)} · {rating}{favorite}";
    }

    /// <summary>My rating, status and favourite of a game (look «Portada» of the canvas approved 2026-12-24).</summary>
    private void ShowPersonalGameDetails(LauncherProfile profile, GameEntry game, Button opener, Action<PersonalGameDetails> onSave)
    {
        var current = _library.GetPersonalDetails(profile.Id, game.Id);
        var (window, ui, column) = CreatePrismBox("PersonalGameDetails", T("Mis datos", "My details"), opener, 820, 640, heading: false);
        RetireActions(window);
        var close = BoxHeading(ui, column, T("Mis datos", "My details"), window.Dialog);
        int? rating = current.Rating;
        var status = current.Status;

        var rate = ui.Column(8);
        column.AddChild(rate);
        rate.AddChild(ui.Caption(T("Mi valoración", "My rating")));
        var starRow = ui.Row(10, "PersonalRating");
        rate.AddChild(starRow);
        var stars = new List<PrismCard>();
        var glyphs = new List<TextureRect>();
        for (int star = 1; star <= 5; star++)
        {
            int own = star;
            var card = new PrismCard("PersonalRating" + star, ui.Ph(56)) { CustomMinimumSize = new Vector2(ui.Px(56), ui.Ph(56)), AccessibilityName = T($"{star} de 5", $"{star} of 5") };
            card.Pad(ui, 0, 0, 0, 0);
            ui.Paint(card, Colors.Transparent, null, ui.Text, 12, 0, 0, 0);
            var glyph = ui.Icon("star", 40);
            card.Content.AddChild(glyph);
            card.Pressed += () => Rate(own);
            starRow.AddChild(card);
            stars.Add(card);
            glyphs.Add(glyph);
        }
        starRow.AddChild(ui.Gap(0, 14));
        var unrated = ui.Button("PersonalRating0", T("Sin valorar", "Unrated"), "prism-close", height: 56);
        unrated.Pressed += () => Rate(null);
        starRow.AddChild(unrated);

        var (statusGroup, statusFlow) = ChipGroup(ui, T("Estado", "Status"), "PersonalStatus");
        column.AddChild(statusGroup);
        var chips = new List<Button>();
        foreach (GameStatus value in Enum.GetValues<GameStatus>())
        {
            var chip = ui.Chip("PersonalStatus" + value, GameStatusLabel(value), value == status);
            chip.Pressed += () =>
            {
                status = value;
                foreach (var each in chips)
                    ui.MarkChip(each, each == chip);
            };
            statusFlow.AddChild(chip);
            chips.Add(chip);
        }
        var favorite = new PrismToggle(ui, "PersonalFavorite", T("Favorito", "Favourite"), T("Aparece en la vista de favoritos de la biblioteca.", "It shows in the library's favourites."), current.Favorite, 72, 20);
        column.AddChild(favorite);
        var notice = ui.Label("", 18, 500, ui.Error, 26, wrap: true, name: "PersonalStatusNotice");
        column.AddChild(notice);
        column.AddChild(PrismUi.Spring(vertical: true));
        var foot = ui.Row(14);
        column.AddChild(foot);
        foot.AddChild(PrismUi.Spring());
        var save = ui.Button("Apply", T("Guardar", "Save"), "check", PrismButton.Main);
        foot.AddChild(save);
        Rate(rating);
        SetFocusRows(null, [close], [.. stars, unrated], chips, [favorite], [save]);
        save.Pressed += () =>
        {
            var updated = new PersonalGameDetails(favorite.ButtonPressed, rating, status);
            try
            {
                _library.SavePersonalDetails(profile.Id, game.Id, updated);
                onSave(updated);
                window.Dialog.Hide();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Personal game details unavailable ({error.GetType().Name}).");
                notice.Text = T("No se pudieron guardar tus datos del juego.", "Could not save your personal game details.");
            }
        };
        OpenFullScreenWindow(window.Dialog, stars[Math.Max(0, (rating ?? 1) - 1)]);

        void Rate(int? value)
        {
            rating = value;
            for (int star = 1; star <= 5; star++)
            {
                bool on = star <= (value ?? 0);
                glyphs[star - 1].Texture = UniversalIcons.Get(on ? "star-filled" : "star", ui.Pi(40));
                glyphs[star - 1].Modulate = on ? ui.Main : ui.EdgeStrong;
            }
        }
    }
}
