using System.Text.RegularExpressions;

namespace ProjectLauncher.Core;

/// <summary>
/// The languages of a scanned manual (2026-12-24), as two-letter codes: first what its title says («(En,Fr,De)», «Spanish»,
/// «Spielanleitung»), then the language its page declares, and last the country of its edition. Empty when nothing tells it.
/// </summary>
public static partial class ManualLanguage
{
    private static readonly (string Code, string[] Words)[] Names =
    [
        ("es", ["spanish", "espanol", "castellano", "spa", "spain", "espana"]), ("en", ["english", "ingles", "eng"]),
        ("fr", ["french", "francais", "frances", "fre", "fra", "france"]), ("de", ["german", "deutsch", "aleman", "ger", "deu", "germany", "spielanleitung"]),
        ("it", ["italian", "italiano", "ita", "italy"]), ("pt", ["portuguese", "portugues", "por", "portugal", "brazil", "brasil"]),
        ("ja", ["japanese", "japones", "jpn", "japan"]), ("nl", ["dutch", "nederlands", "dut", "nld", "netherlands"]),
        ("ru", ["russian", "ruso", "rus", "russia"]), ("pl", ["polish", "polski", "pol", "poland"]), ("sv", ["swedish", "svenska", "swe", "sweden"]),
        ("ko", ["korean", "kor", "korea"]), ("zh", ["chinese", "chi", "zho", "china"])
    ];
    private static readonly HashSet<string> Countries = ["spa", "spain", "espana", "france", "germany", "italy", "portugal", "brazil", "brasil", "japan", "netherlands", "russia",
        "poland", "sweden", "korea", "china"];

    public static IReadOnlyList<string> Of(string title, IEnumerable<string>? declared = null)
    {
        // «(En,Fr,De,Es)»: every part of the brackets is a two-letter code of the ones known.
        foreach (Match group in Brackets().Matches(title))
        {
            var codes = group.Groups[1].Value.Split([',', '+', '/', '-', ' '], StringSplitOptions.RemoveEmptyEntries).Select(part => part.ToLowerInvariant()).ToArray();
            if (codes.Length > 0 && codes.All(code => code.Length == 2 && Names.Any(name => name.Code == code)))
                return [.. codes.Distinct()];
        }
        var words = LaunchBoxIndex.Fold(title.Replace('_', ' ').Replace('-', ' ')).Split([' ', '(', ')', '[', ']', ',', '.', ':'], StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        // Short codes and countries in a title may be words of the game («Shogun: Total War – Japan»): only the names of the languages count here.
        string[] Said(Func<string, bool> counts) => [.. Names.Where(name => name.Words.Any(word => counts(word) && words.Contains(word))).Select(name => name.Code)];
        if (Said(word => word.Length > 3 && !Countries.Contains(word)) is { Length: > 0 } named)
            return named;
        var told = (declared ?? []).SelectMany(value => value.Split([',', ';', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Select(value => LaunchBoxIndex.Fold(value)).Select(value => Names.FirstOrDefault(name => name.Code == value || name.Words.Contains(value)).Code)
            .OfType<string>().Distinct().ToArray();
        if (told.Length > 0)
            return told;
        foreach (Match group in Brackets().Matches(title))
        {
            string place = LaunchBoxIndex.Fold(group.Groups[1].Value);
            if (place is "usa" or "us" or "uk" or "australia" or "ntsc u")
                return ["en"];
            if (Countries.Contains(place) && Names.FirstOrDefault(name => name.Words.Contains(place)).Code is { } code)
                return [code];
        }
        return [];
    }

    [GeneratedRegex(@"[\(\[]([^\)\]]+)[\)\]]")]
    private static partial Regex Brackets();
}
