namespace ProjectLauncher.Core;

/// <summary>
/// How well a database's game name answers the title of a game in the library, when the two are not written alike:
/// «Fatal Frame 3» and «Fatal Frame III: The Tormented», «SH Shattered Memories» and «Silent Hill: Shattered Memories»,
/// «METAL GEAR SOLID - Master Collection Version» and «Metal Gear Solid: Master Collection Vol. 1». Names are folded as
/// LaunchBox folds them, numbers are compared as numbers (3 = iii), a short all-capital word may stand for the initials
/// of several words, and words that only describe the release (edition, version, remastered…) weigh little.
/// </summary>
public static class GameTitleMatch
{
    /// <summary>Words that describe the release rather than the game; they count little either way.</summary>
    private static readonly HashSet<string> Minor = new(StringComparer.Ordinal)
    {
        "the", "a", "an", "of", "and", "edition", "version", "remastered", "remaster", "hd", "definitive", "complete", "deluxe",
        "goty", "game", "year", "ultimate", "collection", "anniversary", "director", "directors", "cut", "classic", "classics",
        "enhanced", "vol", "volume", "disney", "pixar", "tm"
    };

    /// <summary>Whether a folded word only describes the release («edition», «remastered», «hd»…).</summary>
    public static bool IsReleaseWord(string word) => Minor.Contains(word);

    private static readonly string[] Romans = ["", "i", "ii", "iii", "iv", "v", "vi", "vii", "viii", "ix", "x", "xi", "xii", "xiii", "xiv", "xv"];

    /// <summary>The words of a title, folded; numbers written as digits («iii» → «3»).</summary>
    public static IReadOnlyList<string> Words(string title)
    {
        var words = new List<string>();
        foreach (string word in LaunchBoxIndex.Fold(System.Text.RegularExpressions.Regex.Replace(title, @"\([^)]*\)|\[[^\]]*\]", " ")).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            int roman = Array.IndexOf(Romans, word);
            // «i» alone is too often a word («I Am Bread»): only ii and above are read as numbers.
            words.Add(roman >= 2 ? roman.ToString(System.Globalization.CultureInfo.InvariantCulture) : word);
        }
        return words;
    }

    /// <summary>
    /// A score from 0 to 100: how much of the library title the name covers, less what the name adds. 100 is the same
    /// title; about 60 or more is the same game written differently.
    /// </summary>
    public static int Score(string title, string name)
    {
        var mine = Words(title);
        var theirs = Words(name);
        if (mine.Count == 0 || theirs.Count == 0)
            return 0;
        if (mine.SequenceEqual(theirs))
            return 100;
        var unused = theirs.ToList();
        double wanted = 0, met = 0;
        foreach (string word in mine)
        {
            double weight = Minor.Contains(word) ? 0.25 : char.IsDigit(word[0]) ? 1.5 : 1;
            wanted += weight;
            if (unused.Remove(word))
                met += weight;
            else if (Initials(word, unused) is { } covered)
            {
                met += weight;
                foreach (string used in covered)
                    unused.Remove(used);
            }
            else if (char.IsDigit(word[0]))
                // A different number is a different game («Silent Hill 2» is not «Silent Hill 3»).
                return 0;
        }
        // Words the title already has, said again («Master Collection Vol.1 Metal Gear Solid»), add nothing new.
        unused.RemoveAll(word => mine.Contains(word));
        // A volume number counts as a release word: «Vol. 1» is the collection, not a sequel.
        var volumes = theirs.Where((word, index) => index > 0 && char.IsDigit(word[0]) && theirs[index - 1] is "vol" or "volume").ToHashSet();
        // A number the name has and the title lacks is another game of the series.
        if (unused.Any(word => char.IsDigit(word[0]) && word.Length <= 2 && !volumes.Contains(word)) && !mine.Any(word => char.IsDigit(word[0])))
            met -= 1.5;
        double extra = unused.Sum(word => Minor.Contains(word) || volumes.Contains(word) ? 0.1 : 0.6);
        double score = met / wanted * 100 - extra * 10;
        return (int)Math.Clamp(Math.Round(score), 0, 99);
    }

    /// <summary>The words whose initials a short word spells, in order: «sh» → «silent», «hill».</summary>
    private static string[]? Initials(string word, IReadOnlyList<string> words)
    {
        if (word.Length is < 2 or > 4 || !word.All(char.IsLetter))
            return null;
        for (int start = 0; start + word.Length <= words.Count; start++)
        {
            bool spells = true;
            for (int index = 0; index < word.Length && spells; index++)
                spells = words[start + index][0] == word[index];
            if (spells)
                return [.. words.Skip(start).Take(word.Length)];
        }
        return null;
    }

    /// <summary>
    /// Other ways to write a title for a search engine that wants the words it knows: without brackets, without the
    /// release words, without a short leading abbreviation, and the part before a subtitle.
    /// </summary>
    public static IEnumerable<string> Alternatives(string title)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string clean = System.Text.RegularExpressions.Regex.Replace(title, @"\([^)]*\)|\[[^\]]*\]|[™®©]", " ").Trim();
        foreach (string candidate in Variants(clean))
        {
            string text = System.Text.RegularExpressions.Regex.Replace(candidate, @"\s+", " ").Trim(' ', '-', ':', '–', '—');
            if (text.Length > 1 && seen.Add(text))
                yield return text;
        }

        static IEnumerable<string> Variants(string clean)
        {
            yield return clean;
            var words = clean.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var core = words.Where(word => !Minor.Contains(LaunchBoxIndex.Fold(word)) || LaunchBoxIndex.Fold(word) is "the" or "of" or "a" or "and").ToArray();
            yield return string.Join(' ', core);
            // «SH Shattered Memories»: the abbreviation is left out.
            if (words.Length > 1 && words[0].Length <= 3 && words[0].All(char.IsUpper))
                yield return string.Join(' ', words.Skip(1));
            int cut = clean.IndexOfAny([':', '–', '—']);
            int dash = clean.IndexOf(" - ", StringComparison.Ordinal);
            if (dash > 0 && (cut < 0 || dash < cut))
                cut = dash;
            if (cut > 0)
                yield return clean[..cut];
            // Numbers both ways: «Fatal Frame 3» and «Fatal Frame III».
            string numbered = string.Join(' ', words.Select(word => int.TryParse(word, out int number) && number is > 1 and < 16 ? Romans[number].ToUpperInvariant() : word));
            yield return numbered;
        }
    }
}
