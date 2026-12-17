using System.IO.Compression;
using System.Security.Cryptography;
using ProjectLauncher.Core;

// keygen <private.pem>                    creates the release key (if missing) and prints its public half.
// pack <portable folder> <package.zip>   zips the program without the user's data, backups, updates or logs.
// sign <package.zip> <version> <package-url> <private.pem> <feed.json> [notes]
//                                         writes the signed feed that announces the package, and checks it.
switch (args.FirstOrDefault())
{
    case "keygen" when args.Length == 2:
    {
        string path = args[1];
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        if (File.Exists(path))
            key.ImportFromPem(File.ReadAllText(path));
        else
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, key.ExportPkcs8PrivateKeyPem());
        }
        Console.WriteLine(key.ExportSubjectPublicKeyInfoPem());
        return 0;
    }
    case "pack" when args.Length == 3:
    {
        string folder = Path.GetFullPath(args[1]);
        if (!File.Exists(Path.Combine(folder, LauncherUpdates.Executable)))
            throw new FileNotFoundException($"No {LauncherUpdates.Executable} in the folder.", folder);
        File.Delete(args[2]);
        using var zip = ZipFile.Open(args[2], ZipArchiveMode.Create);
        int count = 0;
        foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(folder, file).Replace('\\', '/');
            string top = relative.Split('/')[0];
            if (LauncherUpdates.Preserved.Contains(top, StringComparer.OrdinalIgnoreCase) || relative.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
                continue;
            zip.CreateEntryFromFile(file, relative, CompressionLevel.Optimal);
            count++;
        }
        Console.WriteLine($"{count} files");
        return 0;
    }
    case "sign" when args.Length is 6 or 7:
    {
        byte[] package = File.ReadAllBytes(args[1]);
        var manifest = new UpdateManifest(LauncherUpdates.Product, args[2], args[3], Convert.ToHexString(SHA256.HashData(package)),
            package.LongLength, args.Length == 7 ? args[6] : "");
        using var key = ECDsa.Create();
        key.ImportFromPem(File.ReadAllText(args[4]));
        string feed = LauncherUpdates.Sign(manifest, key);
        // The feed must verify with the key the program embeds, or the release would never install.
        LauncherUpdates.Verify(feed, LauncherUpdates.EmbeddedPublicKey);
        File.WriteAllText(args[5], feed);
        Console.WriteLine($"{manifest.Version} {manifest.Size} {manifest.Sha256}");
        return 0;
    }
    default:
        Console.Error.WriteLine("usage: keygen <private.pem> | pack <folder> <package.zip> | sign <package.zip> <version> <package-url> <private.pem> <feed.json> [notes]");
        return 2;
}
