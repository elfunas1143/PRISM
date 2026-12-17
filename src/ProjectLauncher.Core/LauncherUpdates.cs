using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProjectLauncher.Core;

/// <summary>What a release offers: its version, its package and the SHA-256 of that package.</summary>
public sealed record UpdateManifest(
    [property: JsonPropertyName("product")] string Product,
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("package")] string Package,
    [property: JsonPropertyName("sha256")] string Sha256,
    [property: JsonPropertyName("size")] long Size,
    [property: JsonPropertyName("notes")] string Notes = "");

public sealed class UpdateRejectedException(string reason) : Exception(reason);

/// <summary>
/// Updates are announced by a signed feed: the manifest's bytes and an ECDSA P-256 signature over them. The launcher
/// trusts only its release key, checks the package's size and SHA-256 before extracting it, and extracts it safely.
/// </summary>
public static class LauncherUpdates
{
    public const string Product = "ProjectLauncher";
    public const string KeyFileName = "update-public-key.pem";

    /// <summary>The program inside a package: an update without it is refused.</summary>
    public const string Executable = "PRISM.exe";
    private const long FeedLimit = 64 * 1024, PackageLimit = 2L << 30;

    /// <summary>
    /// The public half of the PRISM release key. Its private half signs every release (scripts/Release.ps1) and never
    /// enters the repository.
    /// </summary>
    public const string EmbeddedPublicKey = """
        -----BEGIN PUBLIC KEY-----
        MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE5YGpAdU0LApojl57ft9/UNRc1hPH
        oukqHJkigQi0F847NfziQ/ZuiLmiJLU1xd4hWx4HLplVtKM78X/n9HqBBA==
        -----END PUBLIC KEY-----
        """;

    /// <summary>The GitHub repository whose releases publish PRISM.</summary>
    public const string OfficialRepository = "elfunas1143/PRISM";

    /// <summary>The official channel: the signed feed attached to the latest GitHub release.</summary>
    public const string OfficialFeed = $"https://github.com/{OfficialRepository}/releases/latest/download/update-feed.json";

    /// <summary>Signs a manifest: the tool a release uses, and the tests.</summary>
    public static string Sign(UpdateManifest manifest, ECDsa key)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(manifest);
        byte[] signature = key.SignData(bytes, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return JsonSerializer.Serialize(new { manifest = Convert.ToBase64String(bytes), signature = Convert.ToBase64String(signature) });
    }

    /// <summary>Returns the manifest of a feed only when the trusted key signed it and it describes this product.</summary>
    public static UpdateManifest Verify(string feed, string publicKeyPem)
    {
        if (string.IsNullOrWhiteSpace(publicKeyPem))
            throw new UpdateRejectedException("no release key");
        if (feed.Length > FeedLimit)
            throw new UpdateRejectedException("the feed is too large");
        byte[] bytes, signature;
        try
        {
            using var document = JsonDocument.Parse(feed);
            bytes = Convert.FromBase64String(document.RootElement.GetProperty("manifest").GetString() ?? "");
            signature = Convert.FromBase64String(document.RootElement.GetProperty("signature").GetString() ?? "");
        }
        catch (Exception error) when (error is JsonException or FormatException or KeyNotFoundException or InvalidOperationException)
        {
            throw new UpdateRejectedException("the feed is not valid");
        }
        using var key = ECDsa.Create();
        try
        {
            key.ImportFromPem(publicKeyPem);
        }
        catch (Exception error) when (error is ArgumentException or CryptographicException)
        {
            throw new UpdateRejectedException("the release key is not valid");
        }
        if (!key.VerifyData(bytes, signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            throw new UpdateRejectedException("the signature does not match the release key");
        UpdateManifest? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<UpdateManifest>(bytes);
        }
        catch (JsonException)
        {
            throw new UpdateRejectedException("the manifest is not valid");
        }
        if (manifest is null || manifest.Product != Product || !System.Version.TryParse(manifest.Version, out _)
            || manifest.Sha256.Length != 64 || !manifest.Sha256.All(Uri.IsHexDigit) || manifest.Size is <= 0 or > PackageLimit
            || manifest.Package.Length is 0 or > 300 || manifest.Package.Contains("..", StringComparison.Ordinal))
            throw new UpdateRejectedException("the manifest is not valid");
        return manifest;
    }

    /// <summary>The trusted key: the embedded one, or the key file shipped next to the executable.</summary>
    public static string TrustedKey(string applicationFolder)
    {
        if (EmbeddedPublicKey.Length > 0)
            return EmbeddedPublicKey;
        string path = Path.Combine(applicationFolder, KeyFileName);
        return File.Exists(path) && new FileInfo(path).Length < 4096 ? File.ReadAllText(path) : "";
    }

    /// <summary>The package's location: relative to the feed, an absolute HTTPS address or a file.</summary>
    public static string PackageLocation(string feed, UpdateManifest manifest)
    {
        if (Uri.TryCreate(manifest.Package, UriKind.Absolute, out var absolute) && absolute.Scheme == Uri.UriSchemeHttps)
            return absolute.ToString();
        if (Uri.TryCreate(feed, UriKind.Absolute, out var feedUri) && feedUri.Scheme == Uri.UriSchemeHttps)
            return new Uri(feedUri, manifest.Package).ToString();
        string folder = Path.GetDirectoryName(Path.GetFullPath(feed.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ? new Uri(feed).LocalPath : feed))!;
        return Path.Combine(folder, Path.GetFileName(manifest.Package));
    }

    /// <summary>Reads a feed or a package from HTTPS or from a local file; plain HTTP is refused.</summary>
    public static async Task<byte[]> FetchAsync(string location, long limit, HttpClient http, CancellationToken cancellation)
    {
        if (Uri.TryCreate(location, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
        {
            if (uri.Scheme != Uri.UriSchemeHttps)
                throw new UpdateRejectedException("updates need HTTPS");
            using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellation);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > limit)
                throw new UpdateRejectedException("the download is too large");
            await using var stream = await response.Content.ReadAsStreamAsync(cancellation);
            using var memory = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(buffer, cancellation)) > 0)
            {
                if (memory.Length + read > limit)
                    throw new UpdateRejectedException("the download is too large");
                memory.Write(buffer, 0, read);
            }
            return memory.ToArray();
        }
        string path = uri is { IsFile: true } ? uri.LocalPath : location;
        var file = new FileInfo(path);
        if (!file.Exists)
            throw new FileNotFoundException("The update was not found.", path);
        if (file.Length > limit)
            throw new UpdateRejectedException("the download is too large");
        return await File.ReadAllBytesAsync(path, cancellation);
    }

    public static async Task<UpdateManifest?> CheckAsync(string feed, string publicKeyPem, HttpClient http, CancellationToken cancellation)
    {
        byte[] bytes = await FetchAsync(feed, FeedLimit, http, cancellation);
        var manifest = Verify(Encoding.UTF8.GetString(bytes), publicKeyPem);
        return LauncherVersion.IsNewer(manifest.Version) ? manifest : null;
    }

    /// <summary>Checks the package against the manifest and extracts it into <paramref name="stagingFolder"/>.</summary>
    public static string Stage(byte[] package, UpdateManifest manifest, string stagingFolder)
    {
        if (package.LongLength != manifest.Size)
            throw new UpdateRejectedException("the package size does not match");
        string hash = Convert.ToHexString(SHA256.HashData(package));
        if (!hash.Equals(manifest.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new UpdateRejectedException("the package does not match its SHA-256");
        string target = Path.Combine(stagingFolder, manifest.Version);
        if (Directory.Exists(target))
            Directory.Delete(target, recursive: true);
        using var archive = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read);
        var files = SafeArchive.Extract(archive, target, ArchiveLimits.Update);
        if (!files.Any(file => file.Equals(Executable, StringComparison.OrdinalIgnoreCase)))
        {
            Directory.Delete(target, recursive: true);
            throw new UpdateRejectedException($"the package has no {Executable}");
        }
        return target;
    }

    /// <summary>Folders an update never replaces: the data, the backups and the updates themselves.</summary>
    public static readonly string[] Preserved = ["data", "backups", "updates"];

    /// <summary>
    /// The PowerShell script that applies a staged update once the launcher has closed: it moves the replaced files to
    /// a backup, copies the new ones, rolls back if anything fails and starts the launcher again.
    /// </summary>
    public static string ApplyScript() => """
        param([int]$LauncherProcess, [string]$Application, [string]$Staged, [string]$Restart)
        $ErrorActionPreference = 'Stop'
        $log = Join-Path $Application 'updates\apply.log'
        function Write-Log([string]$text) { Add-Content -LiteralPath $log -Value ("{0:o} {1}" -f (Get-Date), $text) }
        try { Wait-Process -Id $LauncherProcess -Timeout 120 -ErrorAction SilentlyContinue } catch { }
        $preserved = @('data', 'backups', 'updates')
        $backup = Join-Path $Application ('updates\previous-' + (Get-Date -Format 'yyyyMMddHHmmss'))
        New-Item -ItemType Directory -Force -Path $backup | Out-Null
        $moved = @()
        $copied = @()
        try {
            foreach ($item in Get-ChildItem -LiteralPath $Staged -Force) {
                if ($preserved -contains $item.Name) { continue }
                $destination = Join-Path $Application $item.Name
                if (Test-Path -LiteralPath $destination) {
                    Move-Item -LiteralPath $destination -Destination (Join-Path $backup $item.Name)
                    $moved += $item.Name
                }
                Copy-Item -LiteralPath $item.FullName -Destination $destination -Recurse -Force
                $copied += $item.Name
            }
            Write-Log "applied $Staged"
            Remove-Item -LiteralPath $Staged -Recurse -Force -ErrorAction SilentlyContinue
            $result = 0
        }
        catch {
            Write-Log ("failed: " + $_.Exception.Message)
            foreach ($name in $copied) { Remove-Item -LiteralPath (Join-Path $Application $name) -Recurse -Force -ErrorAction SilentlyContinue }
            foreach ($name in $moved) { Move-Item -LiteralPath (Join-Path $backup $name) -Destination (Join-Path $Application $name) -Force }
            Write-Log "rolled back"
            $result = 1
        }
        if ($Restart -and (Test-Path -LiteralPath $Restart)) { Start-Process -FilePath $Restart }
        exit $result
        """;
}
