using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The automatic search of album art (front, back and record, each on its own). Every album is shown as a vinyl
/// record: the front and back dress the sleeve whatever the edition (vinyl first, then CD, other, digital) and the
/// record only takes a picture of a real vinyl record; without one it keeps its generated label. The user's own
/// choices are never replaced: only empty parts, or parts the automatic search set itself, are filled.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>The regression replaces the network with this (it never reaches a real provider).</summary>
    private Func<ArtworkQuery, MusicArt, MusicArtChoice>? _musicAutoOverride;

    private static readonly MusicArt[] AlbumParts = [MusicArt.Cover, MusicArt.Back, MusicArt.Vinyl];

    /// <summary>
    /// Fills the parts of an album automatically and says what happened. With <paramref name="restore"/>, the parts stop
    /// being the user's choice first («restore the automatic choice»).
    /// </summary>
    private async Task<string> CompleteAlbumArt(long albumId, IReadOnlyList<MusicArt> parts, CancellationToken cancellation, bool restore)
    {
        if (_database.Music.Album(albumId) is not { } album)
            return T("El álbum ya no existe.", "The album no longer exists.");
        var query = new ArtworkQuery(album.Title, Artist: album.Artist);
        var lines = new List<string>();
        var taken = new HashSet<string>(StringComparer.Ordinal);
        Uri? coverEdition = null;
        bool changedAny = false;
        foreach (var art in AlbumParts.Where(parts.Contains))
        {
            string part = PartName(art);
            if (restore)
                _database.Music.ReleaseArt(albumId, art);
            var before = _database.Music.ArtOrigin(albumId, art);
            if (!_database.Music.AutomaticMay(albumId, art))
            {
                lines.Add(T($"{part}: se conserva tu elección.", $"{part}: your choice is kept."));
                if (before?.Image is { } kept)
                    taken.Add(kept);
                continue;
            }
            // The record: cut out of the photos of the vinyl editions, applied only with high confidence.
            if (art == MusicArt.Vinyl)
            {
                try
                {
                    var (line, applied) = await CompleteVinylArt(album, before, cancellation);
                    lines.Add(line);
                    changedAny |= applied;
                }
                catch (Exception error) when (error is HttpRequestException or IOException or UnauthorizedAccessException or InvalidDataException
                    or Microsoft.Data.Sqlite.SqliteException || error is OperationCanceledException && !cancellation.IsCancellationRequested)
                {
                    GD.PushWarning($"Album art: the record search failed ({error.GetType().Name}).");
                    lines.Add(T($"{part}: los proveedores no respondieron; se podrá reintentar.", $"{part}: the providers did not answer; it can be retried."));
                }
                continue;
            }
            MusicArtChoice choice;
            try
            {
                choice = _musicAutoOverride is { } fake ? fake(query, art)
                    : await MusicArtworkAutomatic.FindAsync(DownloadClient, _database.Providers.MusicOrder(art), query, art,
                        _database.Credentials.Get, cancellation, taken, coverEdition);
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
            {
                lines.Add(T($"{part}: los proveedores no respondieron a tiempo.", $"{part}: the providers did not answer in time."));
                continue;
            }
            if (choice.Candidate is not { } best)
            {
                lines.Add(T($"{part}: ", $"{part}: ") + NothingFound(art, choice));
                continue;
            }
            string? outcome = null;
            // The best result first; when its file cannot be used (download error, too small), the next ones.
            foreach (var candidate in new[] { best }.Concat(choice.Alternatives).Take(4))
            {
                string label = CandidateLabel(candidate);
                // Already in use: nothing is downloaded again.
                if (before?.Image == candidate.Image.AbsoluteUri && _database.Music.Album(albumId) is { } now
                    && (art switch { MusicArt.Cover => now.Cover, MusicArt.Back => now.Back, _ => now.Vinyl }) is not null)
                {
                    taken.Add(candidate.Image.AbsoluteUri);
                    if (art == MusicArt.Cover)
                        coverEdition = candidate.Page;
                    outcome = T($"{part}: sin cambios ({label}).", $"{part}: unchanged ({label}).");
                    break;
                }
                try
                {
                    var (bytes, extension) = _artworkFetchOverride is { } fetch ? fetch(candidate, false)
                        : await ArtworkProviders.DownloadAsync(DownloadClient, candidate, cancellation: cancellation);
                    // The real size, when the search could not read it: a small image is not applied.
                    if (MusicImageSize.Parse(bytes) is { } size && MusicImageSize.TooSmall(size.Width, size.Height))
                    {
                        GD.Print($"Album art: a {art} of {size.Width}×{size.Height} was skipped as low quality.");
                        outcome = T($"{part}: solo se encontraron imágenes de baja calidad.", $"{part}: only low quality images were found.");
                        continue;
                    }
                    // The user may have chosen this part while the search ran.
                    if (!_database.Music.AutomaticMay(albumId, art))
                    {
                        outcome = T($"{part}: se conserva tu elección.", $"{part}: your choice is kept.");
                        break;
                    }
                    string file = Path.Combine(_dataDirectory, "cache", "artwork", Guid.NewGuid().ToString("N") + extension);
                    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                    await File.WriteAllBytesAsync(file, bytes, cancellation);
                    try { _database.Music.SetArt(albumId, art, file, new MusicArtOrigin(false, candidate.Provider, candidate.Image.AbsoluteUri, label)); }
                    finally { File.Delete(file); }
                    changedAny = true;
                    taken.Add(candidate.Image.AbsoluteUri);
                    if (art == MusicArt.Cover)
                        coverEdition = candidate.Page;
                    string provider = ArtworkProviders.Find(candidate.Provider)?.Name ?? candidate.Provider;
                    outcome = T($"{part}: {label}, de {provider}.", $"{part}: {label}, from {provider}.");
                    break;
                }
                catch (Exception error) when (error is HttpRequestException or InvalidDataException or ArgumentException or IOException
                    or UnauthorizedAccessException or MetadataThrottledException or Microsoft.Data.Sqlite.SqliteException
                    or OperationCanceledException && !cancellation.IsCancellationRequested)
                {
                    GD.PushWarning($"Album art: the {art} download failed ({error.GetType().Name}).");
                    outcome = T($"{part}: no se pudo descargar la imagen elegida; prueba más tarde.", $"{part}: the chosen image could not be downloaded; try later.");
                }
            }
            if (outcome is not null)
                lines.Add(outcome);
        }
        if (changedAny)
            PlayingAlbumChanged(albumId);
        GD.Print($"Album art: automatic search for album {albumId} ({string.Join(", ", parts)}) done.");
        return string.Join(" ", lines);
    }

    /// <summary>The description and original kept with an applied record go when the record changes or is removed.</summary>
    private void ForgetVinylArchive(long albumId)
    {
        try
        {
            string folder = VinylArchive.Folder(_dataDirectory, albumId);
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Album art: the record's description could not be removed ({error.GetType().Name}).");
        }
    }

    private string PartName(MusicArt art) => art switch
    {
        MusicArt.Back => T("Contraportada", "Back cover"),
        MusicArt.Vinyl => T("Vinilo", "Record"),
        _ => T("Portada", "Front cover")
    };

    /// <summary>Why nothing was applied: the real cause, from the providers' answers.</summary>
    private string NothingFound(MusicArt art, MusicArtChoice choice)
    {
        if (choice.Reviewable > 0)
            return T($"{choice.Reviewable} {(choice.Reviewable == 1 ? "imagen dudosa" : "imágenes dudosas")} para revisar a mano en «Buscar»; no se aplica sola.",
                $"{choice.Reviewable} doubtful {(choice.Reviewable == 1 ? "image" : "images")} to review by hand in «Search»; not applied by itself.");
        var kinds = choice.Outcomes.Select(outcome => outcome.Kind).ToHashSet();
        string fallback = art == MusicArt.Vinyl ? T(" El disco conserva su diseño predeterminado.", " The record keeps its default design.")
            : T(" La funda conserva su aspecto predeterminado.", " The sleeve keeps its default look.");
        string reason = kinds.Contains(ProviderOutcomeKind.NoImages)
            ? art == MusicArt.Vinyl ? T("ninguna edición en vinilo con foto del disco.", "no vinyl edition with a photo of the record.")
                : T("el álbum existe, pero sin esta imagen.", "the album exists, but without this image.")
            : kinds.Contains(ProviderOutcomeKind.Found) ? T("solo imágenes ya usadas en otra parte.", "only images already used for another part.")
            : kinds.Contains(ProviderOutcomeKind.LowQuality) ? T("solo imágenes de baja calidad.", "only low quality images.")
            : kinds.Overlaps([ProviderOutcomeKind.Throttled, ProviderOutcomeKind.Unavailable, ProviderOutcomeKind.Offline])
                ? T("proveedores no disponibles ahora; se podrá reintentar.", "providers unavailable now; it can be retried.")
            : kinds.Count == 0 || kinds.All(kind => kind == ProviderOutcomeKind.NeedsCredential)
                ? T("ningún proveedor activo ofrece esta imagen.", "no active provider offers this image.")
            : T("ningún proveedor conoce el álbum.", "no provider knows the album.");
        return reason + fallback;
    }
}
