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
            taken.Add(best.Image.AbsoluteUri);
            if (art == MusicArt.Cover)
                coverEdition = best.Page;
            string label = CandidateLabel(best);
            // Already in use: nothing is downloaded again.
            if (before?.Image == best.Image.AbsoluteUri && _database.Music.Album(albumId) is { } now
                && (art switch { MusicArt.Cover => now.Cover, MusicArt.Back => now.Back, _ => now.Vinyl }) is not null)
            {
                lines.Add(T($"{part}: sin cambios ({label}).", $"{part}: unchanged ({label})."));
                continue;
            }
            try
            {
                var (bytes, extension) = _artworkFetchOverride is { } fetch ? fetch(best, false)
                    : await ArtworkProviders.DownloadAsync(DownloadClient, best, cancellation: cancellation);
                // The user may have chosen this part while the search ran.
                if (!_database.Music.AutomaticMay(albumId, art))
                {
                    lines.Add(T($"{part}: se conserva tu elección.", $"{part}: your choice is kept."));
                    continue;
                }
                string file = Path.Combine(_dataDirectory, "cache", "artwork", Guid.NewGuid().ToString("N") + extension);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                await File.WriteAllBytesAsync(file, bytes, cancellation);
                try { _database.Music.SetArt(albumId, art, file, new MusicArtOrigin(false, best.Provider, best.Image.AbsoluteUri, label)); }
                finally { File.Delete(file); }
                changedAny = true;
                string provider = ArtworkProviders.Find(best.Provider)?.Name ?? best.Provider;
                lines.Add(T($"{part}: {label}, de {provider}.", $"{part}: {label}, from {provider}."));
            }
            catch (Exception error) when (error is HttpRequestException or InvalidDataException or ArgumentException or IOException
                or UnauthorizedAccessException or MetadataThrottledException or Microsoft.Data.Sqlite.SqliteException
                or OperationCanceledException && !cancellation.IsCancellationRequested)
            {
                GD.PushWarning($"Album art: the {art} download failed ({error.GetType().Name}).");
                lines.Add(T($"{part}: no se pudo descargar la imagen elegida; prueba más tarde.", $"{part}: the chosen image could not be downloaded; try later."));
            }
        }
        if (changedAny)
            PlayingAlbumChanged(albumId);
        GD.Print($"Album art: automatic search for album {albumId} ({string.Join(", ", parts)}) done.");
        return string.Join(" ", lines);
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
            : kinds.Overlaps([ProviderOutcomeKind.Throttled, ProviderOutcomeKind.Unavailable, ProviderOutcomeKind.Offline])
                ? T("proveedores no disponibles ahora; se podrá reintentar.", "providers unavailable now; it can be retried.")
            : kinds.Count == 0 || kinds.All(kind => kind == ProviderOutcomeKind.NeedsCredential)
                ? T("ningún proveedor activo ofrece esta imagen.", "no active provider offers this image.")
            : T("ningún proveedor conoce el álbum.", "no provider knows the album.");
        return reason + fallback;
    }
}
