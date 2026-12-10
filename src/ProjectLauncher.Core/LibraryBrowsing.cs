using System.Globalization;
using System.Text;

namespace ProjectLauncher.Core;

/// <summary>
/// Text matching shared by the global search and the library (R13): case and accents are ignored, so «pokemon»
/// finds «Pokémon». A lower score is a better match: the whole text, then its start, then the start of a word, then
/// anywhere inside it.
/// </summary>
public static class SearchText
{
    public const int NoMatch = -1;

    public static string Fold(string text)
    {
        if (string.IsNullOrEmpty(text))
            return "";
        var builder = new StringBuilder(text.Length);
        foreach (char character in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
                continue;
            builder.Append(char.ToLowerInvariant(character));
        }
        return string.Join(' ', builder.ToString().Normalize(NormalizationForm.FormC)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>How well <paramref name="text"/> answers <paramref name="query"/>; <see cref="NoMatch"/> when it does not.</summary>
    public static int Score(string text, string query)
    {
        string folded = Fold(text), wanted = Fold(query);
        if (wanted.Length == 0)
            return 4;
        if (folded == wanted)
            return 0;
        if (folded.StartsWith(wanted, StringComparison.Ordinal))
            return 1;
        int index = folded.IndexOf(wanted, StringComparison.Ordinal);
        if (index < 0)
        {
            // Every word of the query somewhere in the text, in any order («mario kart» finds «Kart Mario»).
            string[] words = wanted.Split(' ');
            return words.Length > 1 && words.All(word => folded.Contains(word, StringComparison.Ordinal)) ? 3 : NoMatch;
        }
        do
        {
            if (index == 0 || !char.IsLetterOrDigit(folded[index - 1]))
                return 2;
            index = folded.IndexOf(wanted, index + 1, StringComparison.Ordinal);
        }
        while (index >= 0);
        return 3;
    }

    /// <summary>The items that match, best first and then alphabetically, at most <paramref name="limit"/>.</summary>
    public static IReadOnlyList<T> Rank<T>(IEnumerable<T> items, string query, Func<T, IEnumerable<string>> texts, int limit = int.MaxValue)
    {
        return items
            .Select(item => (item, score: texts(item).Select(text => Score(text, query)).Where(score => score >= 0).DefaultIfEmpty(NoMatch).Min(),
                key: Fold(texts(item).FirstOrDefault() ?? "")))
            .Where(entry => entry.score >= 0)
            .OrderBy(entry => entry.score).ThenBy(entry => entry.key, StringComparer.Ordinal)
            .Take(Math.Max(0, limit))
            .Select(entry => entry.item)
            .ToList();
    }
}

/// <summary>Whether a game can be played now on this computer.</summary>
public enum LibraryInstallFilter { All, Installed, NotInstalled }

/// <summary>The filters of the library screen (R13): every one that has a value must match.</summary>
public sealed record LibraryQuery
{
    public string Text { get; init; } = "";
    public string? Platform { get; init; }
    public GameSource? Source { get; init; }
    public bool FavoritesOnly { get; init; }
    public GameStatus? Status { get; init; }
    public LibraryInstallFilter Install { get; init; }
    /// <summary>The games of a collection (a Grid folder), or null for every game.</summary>
    public IReadOnlySet<long>? Collection { get; init; }

    public static LibraryQuery All { get; } = new();

    public bool IsEmpty => Text.Trim().Length == 0 && Platform is null && Source is null && !FavoritesOnly && Status is null
        && Install == LibraryInstallFilter.All && Collection is null;
}

public static class LibraryBrowsing
{
    /// <summary>Installed means it can start now: an existing file, an installed store game or a saved link.</summary>
    public static bool IsInstalled(GameEntry game) => game.Availability is GameAvailability.LocalFile or GameAvailability.Installed
        or GameAvailability.SavedLink;

    public static IReadOnlyList<GameEntry> Apply(IEnumerable<GameEntry> games, LibraryQuery query)
    {
        var matching = games.Where(game =>
            (query.Platform is null || string.Equals(game.Platform, query.Platform, StringComparison.OrdinalIgnoreCase))
            && (query.Source is null || game.Source == query.Source)
            && (!query.FavoritesOnly || game.Personal.Favorite)
            && (query.Status is null || game.Personal.Status == query.Status)
            && (query.Collection is null || query.Collection.Contains(game.Id))
            && query.Install switch
            {
                LibraryInstallFilter.Installed => IsInstalled(game),
                LibraryInstallFilter.NotInstalled => !IsInstalled(game),
                _ => true
            });
        if (query.Text.Trim().Length == 0)
            return matching.ToList();
        return SearchText.Rank(matching, query.Text, game => [game.Title, game.Edition, game.Platform]);
    }

    /// <summary>The platforms present, alphabetically, for the platform filter.</summary>
    public static IReadOnlyList<string> Platforms(IEnumerable<GameEntry> games) => games
        .Select(game => game.Platform.Trim()).Where(platform => platform.Length > 0)
        .GroupBy(platform => platform, StringComparer.OrdinalIgnoreCase).Select(group => group.First())
        .OrderBy(SearchText.Fold, StringComparer.Ordinal).ToList();
}
