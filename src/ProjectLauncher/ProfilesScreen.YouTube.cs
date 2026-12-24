using Godot;
using ProjectLauncher.Core;
using HttpClient = System.Net.Http.HttpClient;

/// <summary>
/// YouTube in the music library: playlists and albums are imported as albums that stream their audio without any
/// visible player, and songs or whole albums can be downloaded to play offline. yt-dlp does the work; the launcher
/// downloads its own copy on request and checks it against the published checksum.
/// </summary>
public partial class ProfilesScreen
{
    private static readonly HttpClient YouTubeHttp = CreateYouTubeHttp();
    private YouTubeMusic? _youtube;
    private IYouTubeBackend? _youtubeOverrideInUse;
    /// <summary>Replaces yt-dlp in the controller regression, which must not depend on the network.</summary>
    internal IYouTubeBackend? YouTubeBackendOverride { get; set; }
    private string? _youtubeTask;

    private static HttpClient CreateYouTubeHttp()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ProjectLauncher/1.0");
        return client;
    }

    private YouTubeMusic YouTube
    {
        get
        {
            var wanted = YouTubeBackendOverride;
            // Rebuilt whenever the override changes, including back to the launcher's own yt-dlp.
            if (_youtube is null || !ReferenceEquals(_youtubeOverrideInUse, wanted))
                _youtube = new YouTubeMusic(_database.Music, wanted ?? new YtDlpBackend(YtDlpBackend.ManagedPath(_dataDirectory), YouTubeHttp, YtDlpBackend.DenoPath(_dataDirectory)),
                    Path.Combine(_dataDirectory, "music-downloads"));
            _youtubeOverrideInUse = wanted;
            return _youtube;
        }
    }

    private void InitializeYouTubeMusic() => _music.Locate = (track, cancellation) => YouTube.LocationAsync(track, cancellation);

    /// <summary>The yt-dlp and Deno state with their install buttons; <paramref name="busy"/> disables the rest meanwhile.</summary>
    private (Button Install, Button Deno) AddYouTubeTool(Node dialog, Container body, Label status, Action<bool> busy, PrismUi? ui = null)
    {
        Label tool;
        Button install, deno;
        if (ui is null)
        {
            tool = new Label { Name = "MusicYouTubeTool", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            body.AddChild(tool);
            install = new Button { Name = "MusicYouTubeInstall" };
            body.AddChild(install);
            deno = new Button { Name = "MusicYouTubeDeno" };
            body.AddChild(deno);
        }
        else
        {
            // A strip of the violet windows: its state and, at the end, what updates it.
            var strip = ui.Panel(ui.CardOn, 14, padX: 20, padY: 12);
            body.AddChild(strip);
            var row = ui.Row(14);
            strip.AddChild(row);
            row.AddChild(ui.Icon("info", 24, ui.Soft));
            tool = ui.Label("", 17, 400, ui.Soft, 25, wrap: true, name: "MusicYouTubeTool");
            row.AddChild(tool);
            install = ui.Button("MusicYouTubeInstall", " ", "refresh", height: 46, size: 18);
            deno = ui.Button("MusicYouTubeDeno", " ", "refresh", height: 46, size: 18);
            foreach (var button in new[] { install, deno })
            {
                button.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                row.AddChild(button);
            }
        }

        void ShowTool()
        {
            bool ready = YouTube.Backend.Available;
            tool.Text = ready
                ? T("yt-dlp está listo. Si YouTube cambia y algo deja de funcionar, actualízalo.", "yt-dlp is ready. If YouTube changes and something stops working, update it.")
                : T("Hace falta yt-dlp (unos 18 MB). Se descarga de su página oficial en GitHub y se comprueba su suma SHA-256 antes de usarlo.",
                    "yt-dlp is needed (about 18 MB). It is downloaded from its official GitHub page and its SHA-256 sum is checked before use.");
            install.Text = ready ? T("Actualizar yt-dlp", "Update yt-dlp") : T("Descargar yt-dlp", "Download yt-dlp");
            install.Visible = YouTubeBackendOverride is null;
            bool hasDeno = File.Exists(YtDlpBackend.DenoPath(_dataDirectory));
            tool.Text += System.Environment.NewLine + (hasDeno
                ? T("Deno está instalado: yt-dlp lo usa para que YouTube ofrezca todos los formatos.", "Deno is installed: yt-dlp uses it so YouTube offers every format.")
                : T("Opcional: Deno (unos 45 MB, de su página oficial en GitHub, con la suma SHA-256 comprobada) evita que falten formatos cuando YouTube cambia.",
                    "Optional: Deno (about 45 MB, from its official GitHub page, SHA-256 checked) prevents missing formats when YouTube changes."));
            deno.Text = hasDeno ? T("Actualizar Deno", "Update Deno") : T("Descargar Deno (opcional)", "Download Deno (optional)");
            deno.Visible = YouTubeBackendOverride is null;
            if (ui is not null)
            {
                // The strip says only what matters now; the rest is in the tips of its buttons.
                (install.TooltipText, deno.TooltipText) = (tool.Text.Split(System.Environment.NewLine)[0], tool.Text.Split(System.Environment.NewLine)[^1]);
                tool.Text = ready ? T("yt-dlp está listo.", "yt-dlp is ready.") : T("Hace falta yt-dlp (unos 18 MB).", "yt-dlp is needed (about 18 MB).");
                install.Text = ready ? T("Actualizar", "Update") : T("Descargar", "Download");
                deno.Text = hasDeno ? T("Actualizar Deno", "Update Deno") : T("Añadir Deno", "Add Deno");
            }
        }
        ShowTool();

        install.Pressed += async () =>
        {
            install.Disabled = true;
            busy(true);
            status.Text = T("Descargando yt-dlp…", "Downloading yt-dlp…");
            try
            {
                string version = await YtDlpBackend.InstallAsync(YouTubeHttp, YtDlpBackend.ManagedPath(_dataDirectory));
                if (!IsInstanceValid(dialog))
                    return;
                status.Text = T($"yt-dlp {version} instalado y verificado.", $"yt-dlp {version} installed and verified.");
            }
            catch (Exception error) when (error is YouTubeException or HttpRequestException or IOException or UnauthorizedAccessException
                or System.Text.Json.JsonException or KeyNotFoundException or TaskCanceledException)
            {
                GD.Print($"yt-dlp install failed: {error.GetType().Name}: {error.Message}");
                if (IsInstanceValid(dialog))
                    status.Text = T($"No se pudo instalar yt-dlp: {error.Message}", $"yt-dlp could not be installed: {error.Message}");
            }
            if (!IsInstanceValid(dialog))
                return;
            install.Disabled = false;
            busy(false);
            ShowTool();
        };

        deno.Pressed += async () =>
        {
            install.Disabled = deno.Disabled = true;
            busy(true);
            status.Text = T("Descargando Deno…", "Downloading Deno…");
            try
            {
                string version = await YtDlpBackend.InstallDenoAsync(YouTubeHttp, YtDlpBackend.DenoPath(_dataDirectory));
                if (IsInstanceValid(dialog))
                    status.Text = T($"Deno {version} instalado y verificado.", $"Deno {version} installed and verified.");
            }
            catch (Exception error) when (error is YouTubeException or HttpRequestException or IOException or UnauthorizedAccessException
                or System.Text.Json.JsonException or KeyNotFoundException or TaskCanceledException or InvalidDataException)
            {
                GD.Print($"Deno install failed: {error.GetType().Name}: {error.Message}");
                if (IsInstanceValid(dialog))
                    status.Text = T($"No se pudo instalar Deno: {error.Message}", $"Deno could not be installed: {error.Message}");
            }
            if (!IsInstanceValid(dialog))
                return;
            install.Disabled = deno.Disabled = false;
            busy(false);
            ShowTool();
        };
        return (install, deno);
    }

    /// <summary>Downloads the streamed songs of an album, or one song, reporting progress in <paramref name="status"/>.</summary>
    private async void DownloadYouTube(MusicAlbum album, MusicTrack? track, Label status, Action finished)
    {
        if (_youtubeTask is not null)
        {
            status.Text = T($"Espera: ya se está descargando «{_youtubeTask}».", $"Please wait: \"{_youtubeTask}\" is already downloading.");
            return;
        }
        if (!YouTube.Backend.Available)
        {
            status.Text = T("Hace falta yt-dlp: instálalo desde Importar música › Música de YouTube", "yt-dlp is needed: install it from Import music › Music from YouTube");
            return;
        }
        _youtubeTask = track?.Title ?? album.Title;
        // R14: the download is listed (and can be cancelled) in Downloads too.
        using var cancellation = new CancellationTokenSource();
        var activity = _downloadActivity.Start(track is null ? "album" : "track", track?.Title ?? album.Title,
            track is null ? album.Artist : album.Title, cancellation);
        void Report(string text)
        {
            if (IsInstanceValid(status))
                status.Text = text;
        }
        try
        {
            if (track is not null)
            {
                Report(T($"Descargando «{track.Title}»…", $"Downloading \"{track.Title}\"…"));
                await YouTube.DownloadTrackAsync(track.Id, new Progress<double>(value =>
                {
                    activity.Report(value);
                    Report(T($"Descargando «{track.Title}»: {value:P0}", $"Downloading \"{track.Title}\": {value:P0}"));
                }), cancellation.Token);
                Report(T($"«{track.Title}» se guardó y ya suena sin conexión.", $"\"{track.Title}\" was saved and now plays offline."));
            }
            else
            {
                Report(T($"Descargando «{album.Title}»…", $"Downloading \"{album.Title}\"…"));
                int saved = await YouTube.DownloadAlbumAsync(album.Id, new Progress<(int Done, int Total, double Current)>(value =>
                {
                    activity.Report(value.Total == 0 ? 0 : (value.Done + value.Current) / value.Total,
                        T($"canción {Math.Min(value.Done + 1, value.Total)} de {value.Total}", $"song {Math.Min(value.Done + 1, value.Total)} of {value.Total}"));
                    Report(T($"Descargando «{album.Title}»: canción {Math.Min(value.Done + 1, value.Total)} de {value.Total} · {value.Current:P0}",
                        $"Downloading \"{album.Title}\": song {Math.Min(value.Done + 1, value.Total)} of {value.Total} · {value.Current:P0}"));
                }), cancellation.Token);
                Report(T($"«{album.Title}»: {saved} canción(es) guardadas; ya suenan sin conexión.", $"\"{album.Title}\": {saved} song(s) saved; they now play offline."));
            }
            activity.Complete();
            GD.Print($"YouTube download finished: {_youtubeTask}");
        }
        catch (Exception error) when (error is YouTubeException or IOException or UnauthorizedAccessException or InvalidOperationException
            or System.ComponentModel.Win32Exception or OperationCanceledException or Microsoft.Data.Sqlite.SqliteException)
        {
            GD.Print($"YouTube download failed: {error.Message}");
            bool cancelled = error is OperationCanceledException;
            activity.Fail(error.Message, cancelled);
            Report(cancelled ? T("Descarga cancelada.", "Download cancelled.") : T($"La descarga falló: {error.Message}", $"The download failed: {error.Message}"));
        }
        finally
        {
            _youtubeTask = null;
        }
        if (IsInstanceValid(status))
            finished();
    }
}
