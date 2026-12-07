using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    /// <summary>Chooses the Grid collection: one value per criterion, combined so that games must match all of them.</summary>
    private void ShowGridCollection(LauncherProfile profile, Control? opener, Action applied)
    {
        var collections = _database.Collections;
        var preferences = collections.GetGridPreferences(profile.Id);
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("GridCollection", T("Colección", "Collection"), opener);
        body.AddChild(new Label
        {
            Text = T("Combina criterios: se muestran los juegos que cumplen todos.", "Combine criteria: games that match all of them are shown."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        var editor = AddFilterEditor(body, preferences.Collection, "Collection");
        apply.Pressed += () =>
        {
            collections.SaveGridPreferences(profile.Id, preferences with { Collection = editor.Read() });
            dialog.Hide();
            applied();
        };
        SetPreferencesFocus(apply, cancel, editor.Fields);
        OpenPreferencesDialog(dialog, new Vector2I(560, 640), editor.Fields[0]);
    }

    /// <summary>
    /// Adds one choice per criterion and the three checks. Node names start with <paramref name="prefix"/>
    /// (for example CollectionPlatform); the last field clears every criterion.
    /// </summary>
    private (Func<GameFilter> Read, BaseButton[] Fields) AddFilterEditor(VBoxContainer body, GameFilter current, string prefix)
    {
        var values = _database.Collections.Values();
        var platform = Choice("Platform", T("Plataforma", "Platform"), values.Platforms, current.Platforms);
        var genre = Choice("Genre", T("Género", "Genre"), values.Genres, current.Genres);
        var franchise = Choice("Franchise", T("Franquicia", "Franchise"), values.Franchises, current.Franchises);
        var tag = Choice("Tag", T("Etiqueta", "Tag"), values.Tags, current.Tags);
        var source = Choice("Source", T("Tienda u origen", "Store or source"), values.Sources.Select(SourceName).ToArray(),
            current.Sources.Select(SourceName).ToArray());
        GameStatus[] statuses = Enum.GetValues<GameStatus>();
        var status = Choice("Status", T("Estado", "Status"), statuses.Select(GameStatusLabel).ToArray(),
            current.Statuses.Select(GameStatusLabel).ToArray());
        var playable = Check("Playable", T("Solo instalados o disponibles", "Installed or available only"), current.PlayableOnly);
        var favorites = Check("Favorites", T("Solo favoritos", "Favorites only"), current.FavoritesOnly);
        var recent = Check("Recent", T("Solo jugados recientemente", "Recently played only"), current.RecentOnly);
        var clear = new Button { Name = prefix + "Clear", Text = T("Todos los juegos", "All games") };
        body.AddChild(clear);
        OptionButton[] choices = [platform, genre, franchise, tag, source, status];
        CheckBox[] checks = [playable, favorites, recent];
        clear.Pressed += () =>
        {
            foreach (var choice in choices)
                choice.Select(0);
            foreach (var check in checks)
                check.ButtonPressed = false;
        };
        return (Read, [.. choices, .. checks, clear]);

        GameFilter Read()
        {
            string[] Picked(OptionButton choice) => choice.Selected <= 0 ? [] : [choice.GetItemText(choice.Selected)];
            return new GameFilter
            {
                Platforms = Picked(platform), Genres = Picked(genre), Franchises = Picked(franchise), Tags = Picked(tag),
                Sources = source.Selected <= 0 ? [] : [values.Sources[source.Selected - 1]],
                Statuses = status.Selected <= 0 ? [] : [statuses[status.Selected - 1]],
                PlayableOnly = playable.ButtonPressed, FavoritesOnly = favorites.ButtonPressed, RecentOnly = recent.ButtonPressed
            };
        }

        OptionButton Choice(string name, string caption, IReadOnlyList<string> options, string[] selected)
        {
            var row = new HBoxContainer();
            row.AddChild(new Label { Text = caption, CustomMinimumSize = new Vector2(190, 0) });
            var choice = new OptionButton
            {
                Name = prefix + name, AccessibilityName = caption, SizeFlagsHorizontal = SizeFlags.ExpandFill,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, FitToLongestItem = false
            };
            choice.AddItem(T("Todos", "All"));
            foreach (string option in options)
                choice.AddItem(option);
            int index = selected.Length == 0 ? 0 : options.ToList().FindIndex(option => LibraryKey(option) == LibraryKey(selected[0])) + 1;
            choice.Select(Math.Max(0, index));
            row.AddChild(choice);
            body.AddChild(row);
            return choice;
        }

        CheckBox Check(string name, string text, bool pressed)
        {
            var check = new CheckBox { Name = prefix + name, Text = text, ButtonPressed = pressed };
            body.AddChild(check);
            return check;
        }
    }

    private string CollectionSummary(GameFilter filter)
    {
        var parts = new List<string>();
        parts.AddRange(filter.Platforms);
        parts.AddRange(filter.Genres);
        parts.AddRange(filter.Franchises);
        parts.AddRange(filter.Tags.Select(tag => "#" + tag));
        parts.AddRange(filter.Sources.Select(SourceName));
        parts.AddRange(filter.Statuses.Select(GameStatusLabel));
        if (filter.PlayableOnly)
            parts.Add(T("disponibles", "available"));
        if (filter.FavoritesOnly)
            parts.Add(T("favoritos", "favorites"));
        if (filter.RecentOnly)
            parts.Add(T("recientes", "recent"));
        return parts.Count == 0 ? T("Todos los juegos", "All games") : string.Join(" · ", parts);
    }

    private string SourceName(GameSource source) => source switch
    {
        GameSource.Windows => T("Windows (EXE/LNK)", "Windows (EXE/LNK)"),
        GameSource.Rom => T("ROM e imágenes", "ROMs and images"),
        GameSource.Cloud => T("Cloud gaming", "Cloud gaming"),
        GameSource.Steam => "Steam",
        GameSource.Epic => "Epic Games",
        _ => source.ToString()
    };

    private static string LibraryKey(string value) => value.Trim().Normalize().ToUpperInvariant();
}
