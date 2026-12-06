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

    private void ShowPersonalGameDetails(LauncherProfile profile, GameEntry game, Button opener, Action<PersonalGameDetails> onSave)
    {
        var current = _library.GetPersonalDetails(profile.Id, game.Id);
        var (dialog, body, save, cancel) = CreatePreferencesDialog("PersonalGameDetails", T("Mis datos del juego", "My game details"), opener);
        save.Text = T("Guardar", "Save");
        body.AddChild(new Label { Text = T($"Perfil · {profile.Name}", $"Profile · {profile.Name}"),
            AutowrapMode = TextServer.AutowrapMode.WordSmart });

        var favorite = new CheckButton { Name = "PersonalFavorite", Text = T("Favorito", "Favorite"), ButtonPressed = current.Favorite };
        body.AddChild(favorite);
        body.AddChild(new Label { Text = T("Estado", "Status") });
        var status = new OptionButton { Name = "PersonalStatus", AccessibilityName = T("Estado", "Status") };
        foreach (GameStatus value in Enum.GetValues<GameStatus>())
            status.AddItem(GameStatusLabel(value), (int)value);
        status.Select(status.GetItemIndex((int)current.Status));
        body.AddChild(status);
        body.AddChild(new Label { Text = T("Valoración personal", "Personal rating") });
        var rating = new OptionButton { Name = "PersonalRating", AccessibilityName = T("Valoración personal", "Personal rating") };
        rating.AddItem(T("Sin valorar", "Unrated"));
        for (int value = 1; value <= 5; value++)
            rating.AddItem($"{value} / 5");
        rating.Select(current.Rating ?? 0);
        body.AddChild(rating);
        var notice = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(notice);

        save.Pressed += () =>
        {
            var updated = new PersonalGameDetails(favorite.ButtonPressed, rating.Selected == 0 ? null : rating.Selected,
                (GameStatus)status.GetSelectedId());
            try
            {
                _library.SavePersonalDetails(profile.Id, game.Id, updated);
                onSave(updated);
                dialog.Hide();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Personal game details unavailable ({error.GetType().Name}).");
                notice.Text = T("No se pudieron guardar tus datos del juego.", "Could not save your personal game details.");
            }
        };
        SetPreferencesFocus(save, cancel, favorite, status, rating);
        OpenPreferencesDialog(dialog, new Vector2I(540, 375), favorite);
    }
}
