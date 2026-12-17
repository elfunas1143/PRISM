using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

/// <summary>The character avatar catalogue installed with the launcher (avatars/catalog.json and its pictures).</summary>
public sealed class CharacterAvatarTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-avatars-test-");

    private static string Installed()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            if (File.Exists(Path.Combine(folder.FullName, "AGENTS.md")))
                return Path.Combine(folder.FullName, "avatars");
        throw new DirectoryNotFoundException("repository root");
    }

    [Fact]
    public void TheInstalledCatalogueHasFiveHundredPicturesWithOneRowPerSagaForGamesAndAnime()
    {
        var catalog = CharacterAvatarCatalog.Load(Installed());
        Assert.Equal(500, catalog.Avatars.Count);
        Assert.Equal([
            "playstation", "xbox", "nintendo", "persona", "crash", "chainsawman", "hololive", "bijou", "marvel", "dc", "silenthill",
            "daftpunk", "sonic", "yakuza", "megaman", "streetfighter", "residentevil", "devilmaycry", "aceattorney", "okami", "metalgear",
            "castlevania", "finalfantasy", "kingdomhearts", "nier", "dragonquest", "pacman", "tombraider", "rayman", "mortalkombat",
            "fatalfury", "witcher", "undertale", "cuphead", "hollowknight", "fnaf", "hades", "shovelknight", "hitman", "halflife",
            "tekken", "eldenring", "darksouls", "godofwar", "cyberpunk", "reddead", "gta", "assassinscreed", "overwatch", "lol",
            "dragonball", "naruto", "onepiece", "bleach", "kimetsu", "jujutsu", "rezero", "konosuba", "frieren", "bocchi", "oshinoko",
            "spyxfamily", "dandadan", "sao", "deathnote", "hxh", "fma", "jojo", "hoyo", "vtubers", "cartoons"],
            catalog.Categories.Select(category => category.Key));
        // The broad rows (history, anime, games) were split into one row per saga or franchise; small sagas may have a single picture.
        foreach (var category in catalog.Categories)
            Assert.NotEmpty(catalog.In(category.Key));
        foreach (string broad in new[] { "playstation", "xbox", "nintendo", "persona", "crash", "chainsawman", "hololive", "bijou", "marvel", "dc",
                     "silenthill", "daftpunk", "hoyo", "vtubers", "cartoons" })
            Assert.True(catalog.In(broad).Count() >= 5, broad);
        Assert.DoesNotContain(catalog.Categories, category => category.Key is "history" or "anime" or "games");
        Assert.Equal(["vg-cloud-strife", "vg-sephiroth", "vg-tifa-lockhart", "games-aerith-gainsborough", "games-yuffie-kisaragi", "games-lightning",
            "games-noctis-lucis-caelum"], catalog.In("finalfantasy").Select(avatar => avatar.Id));
        Assert.Equal(7, catalog.In("dragonball").Count());
        // Every picture exists once (none repeated), within the size budget, and every key fits a profile.
        var files = catalog.Avatars.Select(catalog.ImagePath).ToList();
        Assert.Equal(files.Count, Directory.GetFiles(Path.Combine(Installed(), "images"), "*.webp").Length);
        Assert.Equal(files.Count, files.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(catalog.Avatars, avatar => Assert.True(ProfileAvatar.IsPresetKey(avatar.PresetKey), avatar.Id));
        long bytes = files.Sum(file => new FileInfo(file).Length);
        Assert.True(bytes < 20L * 1024 * 1024, $"{bytes} bytes");
        Assert.Equal(files.Count, files.Select(file => Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(File.ReadAllBytes(file)))).Distinct().Count());
        Assert.All(files, file => Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(file), 0, 4)));
    }

    [Fact]
    public void HololiveHasEveryMemberInScopeAndBijouHerOwnRow()
    {
        var catalog = CharacterAvatarCatalog.Load(Installed());
        var hololive = catalog.In("hololive").Select(avatar => avatar.Name).ToHashSet();
        Assert.True(hololive.Count >= 80, $"{hololive.Count}");
        foreach (string member in new[] { "Tokino Sora", "Yozora Mel", "Hitomi Chris", "Minato Aqua", "Uruha Rushia", "Kiryu Coco", "Mano Aloe",
                     "Achichi Mela", "Hyakuto Kyoko", "Gawr Gura", "Tsukumo Sana", "Fuwawa Abyssgard", "Mococo Abyssgard", "Raora Panthera",
                     "Ayunda Risu", "Kobo Kanaeru", "Hiodoshi Ao", "Kikirara Vivi", "Koseki Bijou" })
            Assert.Contains(member, hololive);
        // Neither hololive China nor HOLOSTARS.
        foreach (string outside in new[] { "Yogiri", "Civia", "Spade Echo", "Doris", "Artia", "Rosalyn", "Hanasaki Miyabi", "Kanade Izuru",
                     "Astel Leda", "Kishido Temma", "Regis Altare", "Magni Dezmond", "Gavis Bettel", "Machina X Flayon", "Banzoin Hakka", "Josuiji Shinri" })
            Assert.DoesNotContain(outside, hololive);
        // Bijou's row has her own collection and shares her Hololive portrait without copying it.
        var bijou = catalog.In("bijou").ToList();
        Assert.InRange(bijou.Count, 18, 24);
        Assert.Contains(bijou, avatar => avatar.Categories.Contains("hololive"));
    }

    [Fact]
    public void ProfilesKeepTheirOwnCharacterAvatarAfterRestart()
    {
        var catalog = CharacterAvatarCatalog.Load(Installed());
        string database = Path.Combine(_temp.FullName, "launcher.sqlite");
        var settings = new ProfileSettings(LauncherLanguage.Spanish, LauncherInterface.All, LauncherInterface.Grid);
        var store = new ProfileStore(database);
        long first = store.CreateAndActivate("Ana", settings);
        long second = store.CreateAndActivate("Leo", settings);
        var kirby = catalog.Avatars.First(avatar => avatar.Id == "nt-kirby");
        store.SetAvatar(first, new ProfileAvatar(kirby.PresetKey, null));
        store.SetAvatar(second, new ProfileAvatar("star", null));
        var reopened = new ProfileStore(database);
        Assert.Equal(kirby, catalog.Find(reopened.GetAvatar(first).Preset));
        Assert.Equal("star", reopened.GetAvatar(second).Preset);
        Assert.Null(catalog.Find("star"));
        Assert.Null(catalog.Find("c-not-installed"));
    }

    [Fact]
    public void ADamagedOrMissingCatalogueIsEmptyAndBadEntriesAreLeftOut()
    {
        Assert.Empty(CharacterAvatarCatalog.Load(Path.Combine(_temp.FullName, "missing")).Avatars);
        File.WriteAllText(Path.Combine(_temp.FullName, "catalog.json"), "{ not json");
        Assert.Empty(CharacterAvatarCatalog.Load(_temp.FullName).Avatars);
        Directory.CreateDirectory(Path.Combine(_temp.FullName, "images"));
        File.WriteAllBytes(Path.Combine(_temp.FullName, "images", "a.webp"), [1]);
        File.WriteAllText(Path.Combine(_temp.FullName, "catalog.json"), """
            {"categories": [{"key": "x", "es": "Equis", "en": "Ex", "color": "#112233"}, {"key": "empty", "es": "Vacía"}],
             "avatars": [
               {"id": "good", "name": "Good", "categories": ["x", "unknown"], "image": "images/a.webp"},
               {"id": "good", "name": "Repeated", "categories": ["x"], "image": "images/a.webp"},
               {"id": "Bad Id", "name": "Bad", "categories": ["x"], "image": "images/a.webp"},
               {"id": "outside", "name": "Outside", "categories": ["x"], "image": "../catalog.json"},
               {"id": "missing", "name": "Missing", "categories": ["x"], "image": "images/none.webp"},
               {"id": "nowhere", "name": "Nowhere", "categories": ["unknown"], "image": "images/a.webp"}]}
            """);
        var catalog = CharacterAvatarCatalog.Load(_temp.FullName);
        var only = Assert.Single(catalog.Avatars);
        Assert.Equal(("good", "c-good"), (only.Id, only.PresetKey));
        Assert.Equal(["x"], only.Categories);
        Assert.Equal(["x"], catalog.Categories.Select(category => category.Key));
    }

    public void Dispose() => _temp.Delete(recursive: true);
}
