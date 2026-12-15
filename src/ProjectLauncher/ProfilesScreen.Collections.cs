using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private void SetGridCollection(long profileId, long? collectionId) =>
        _database.Collections.SaveGridPreferences(profileId, _database.Collections.GetGridPreferences(profileId) with
        {
            CollectionId = collectionId, Collection = GameFilter.All
        });

    /// <summary>
    /// The Grid's collection (2026-12-15): all games or one of the named collections shared with the Shelf and the XMB.
    /// A collection can combine a filter with games added by hand, never twice the same game.
    /// </summary>
    private void ShowGridCollection(LauncherProfile profile, Control? opener, Action applied)
    {
        var preferences = _database.Collections.GetGridPreferences(profile.Id);
        var named = _database.UserCollections.List(profile.Id);
        var current = preferences.CollectionId is long id ? named.FirstOrDefault(item => item.Id == id) : null;
        var window = CreateGridWindow("GridCollection", T("Colección", "Collection"), opener);
        var (dialog, body, apply, cancel) = (window.Dialog, window.Body, window.Apply, window.Cancel);
        apply.Hide();
        cancel.Text = T("Cerrar", "Close");
        body.AddThemeConstantOverride("separation", 12);
        var rows = new List<IEnumerable<Control?>>();
        var library = _database.Library.ListAll(profile.Id);

        var chooseCard = Card("GridCollectionChooseCard");
        chooseCard.AddChild(GridOptionHeading(T("Mostrar en la Cuadrícula", "Show on the Grid"),
            T("Las colecciones se comparten con el Librero y la XMB.", "Collections are shared with the Shelf and the XMB.")));
        var choices = new List<Control> { Choice("GridCollectionAll", T("Todos los juegos", "All games"), library.Count, current is null, null) };
        foreach (var collection in named)
            choices.Add(Choice($"GridCollection{collection.Id}", collection.Name, _database.UserCollections.Games(profile.Id, collection, library).Count,
                current?.Id == collection.Id, collection));
        foreach (var choice in choices)
            rows.Add([choice]);

        var manageCard = Card("GridCollectionManageCard");
        manageCard.AddChild(GridOptionHeading(current is null ? T("Colecciones", "Collections") : current.Name,
            current is null ? T("Crea una para agrupar juegos con un nombre.", "Create one to group games under a name.")
                : T("Añade cualquier juego aunque no cumpla su filtro.", "Add any game even if it does not match its filter.")));
        var buttons = new HFlowContainer();
        buttons.AddThemeConstantOverride("h_separation", 10);
        buttons.AddThemeConstantOverride("v_separation", 10);
        manageCard.AddChild(buttons);
        var manage = new List<Control>();
        Button Action(string name, string text, Action run)
        {
            var button = new Button { Name = name, Text = text };
            button.Pressed += run;
            buttons.AddChild(button);
            manage.Add(button);
            return button;
        }
        Action("GridCollectionNew", T("Nueva colección", "New collection"), () => ShowCollectionEditor(profile.Id, dialog.GuiGetFocusOwner() ?? cancel, null, created =>
        {
            Choose(created);
        }));
        if (current is not null)
        {
            Action("GridCollectionAdd", T("Añadir juegos", "Add games"), () => ShowGridCollectionGames(profile, current, adding: true, dialog.GuiGetFocusOwner(), Reopen));
            if (_database.UserCollections.AddedGames(current.Id).Count > 0)
                Action("GridCollectionRemove", T("Quitar juegos añadidos", "Remove added games"),
                    () => ShowGridCollectionGames(profile, current, adding: false, dialog.GuiGetFocusOwner(), Reopen));
            Action("GridCollectionEdit", T("Nombre y filtro", "Name and filter"), () => ShowCollectionEditor(profile.Id, dialog.GuiGetFocusOwner() ?? cancel, current,
                _ => Reopen()));
        }
        rows.Add(manage);
        rows.Add([cancel]);
        SetFocusRows(cancel, [.. rows]);
        OpenPreferencesDialog(dialog, new Vector2I(620, 760), choices.FirstOrDefault(choice => choice is GridChoiceRow { Chosen: true }) ?? choices[0]);

        void Choose(long? collectionId)
        {
            SetGridCollection(profile.Id, collectionId);
            dialog.Hide();
            applied();
        }

        void Reopen()
        {
            applied();
            // The window being replaced gives up its name, so the new one keeps it.
            dialog.Name = "GridCollectionClosing";
            dialog.Hide();
            Callable.From(() => ShowGridCollection(profile, opener, applied)).CallDeferred();
        }

        Control Choice(string name, string title, int count, bool chosen, UserCollection? collection)
        {
            var row = new GridChoiceRow(name, title, T($"{count} juegos", $"{count} games") + (collection?.Filter is not null ? T(" · con filtro", " · with a filter") : ""),
                chosen, GridFont(800), GridFont());
            row.Pressed += () => Choose(collection?.Id);
            chooseCard.AddChild(row);
            return row;
        }

        VBoxContainer Card(string name)
        {
            var card = GridKit.CardBox(name);
            var inside = new VBoxContainer { Name = "Inside" };
            inside.AddThemeConstantOverride("separation", 8);
            card.AddChild(inside);
            body.AddChild(card);
            return inside;
        }
    }

    /// <summary>
    /// Adds games of the library to a collection (any game, even outside its filter, never twice), or removes the ones
    /// added by hand.
    /// </summary>
    private void ShowGridCollectionGames(LauncherProfile profile, UserCollection collection, bool adding, Control? opener, Action done)
    {
        var library = _database.Library.ListAll(profile.Id);
        var inside = _database.UserCollections.Games(profile.Id, collection, library).Select(game => game.Id).ToHashSet();
        var added = _database.UserCollections.AddedGames(collection.Id).ToHashSet();
        var games = adding ? library.Where(game => !inside.Contains(game.Id)).ToList() : library.Where(game => added.Contains(game.Id)).ToList();
        var window = CreateGridWindow("GridCollectionGames", adding ? T($"Añadir a «{collection.Name}»", $"Add to \"{collection.Name}\"")
            : T($"Quitar de «{collection.Name}»", $"Remove from \"{collection.Name}\""), opener);
        var (dialog, body, apply, cancel) = (window.Dialog, window.Body, window.Apply, window.Cancel);
        apply.Text = adding ? T("Añadir", "Add") : T("Quitar", "Remove");
        body.AddChild(GridOptionHeading(adding ? T("Elige los juegos", "Choose the games") : T("Juegos añadidos a mano", "Games added by hand"),
            games.Count == 0 ? adding ? T("Todos los juegos ya están en la colección.", "Every game is already in the collection.") : T("No hay juegos añadidos a mano.", "There are no games added by hand.")
                : adding ? T("Los que ya están en la colección no aparecen.", "Those already in the collection are not listed.") : null));
        var checks = new List<CheckButton>();
        foreach (var game in games)
        {
            var check = new CheckButton { Name = $"GridCollectionGame{game.Id}", Text = game.Title, AccessibilityName = game.Title,
                ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
            body.AddChild(check);
            checks.Add(check);
        }
        apply.Pressed += () =>
        {
            for (int index = 0; index < games.Count; index++)
            {
                if (!checks[index].ButtonPressed)
                    continue;
                if (adding)
                    _database.UserCollections.Add(profile.Id, collection.Id, games[index].Id);
                else
                    _database.UserCollections.Remove(collection.Id, games[index].Id);
            }
            dialog.Hide();
            done();
        };
        var focusRows = checks.Select(check => (IEnumerable<Control?>)new Control?[] { check }).ToList();
        focusRows.Add([cancel, apply]);
        SetFocusRows(apply, [.. focusRows]);
        OpenPreferencesDialog(dialog, new Vector2I(600, 760), checks.Count > 0 ? checks[0] : cancel);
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
