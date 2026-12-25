# Tráiler de PRISM: compone la música, graba el programa real en movimiento y lo monta al ritmo.
# Salida: build/trailer/PRISM-trailer-<idioma>.mp4 (1080p, 60 fotogramas por segundo).
# Requiere ffmpeg (winget install Gyan.FFmpeg) y Python con numpy, opencv-python y pillow.
# Usa el arte público de build/grid-gallery-art (lo descarga GridGallery.ps1) y un perfil inventado en carpetas
# desechables build/physical-gallery-*; nunca user-data.
#   -Parts:       graba solo esas partes (grid, shelf, xmb, library, music); 'none' monta con lo ya grabado.
#   -Music:       pista propia de 82 s a 120 pulsos por minuto; si se omite, la de tools/trailer/music.py.
#   -Voice:       voz lejana que se desvanece en el logo final; -VoiceCut '12.4,13.8' usa solo ese trozo, en segundos.
#   -Tv:          momento de la toma del televisor en que corre su vídeo y velocidad ('3.3,0.5'); cambia con cada grabación.
#   -SoundOnly:   cambia solo el sonido del vídeo ya montado (segundos en vez de minutos).
#   -RecordOnly:  graba sin montar.
param(
    [ValidateSet('es', 'en')][string]$Language = 'es',
    [string[]]$Parts = @('grid', 'shelf', 'xmb', 'library', 'music'),
    [string]$Music = '',
    [string]$Voice = '',
    [string]$VoiceCut = '',
    [string]$Tv = '5.2',
    [switch]$RecordOnly,
    [switch]$SoundOnly,
    [switch]$NoBuild
)
# Common.ps1 cambia APPDATA, donde Python busca los paquetes instalados para el usuario.
if (!$env:PYTHONUSERBASE -and $env:APPDATA) { $env:PYTHONUSERBASE = Join-Path $env:APPDATA 'Python' }
. "$PSScriptRoot/Common.ps1"
if ($SoundOnly) { $Parts = @() }
$Parts = @($Parts -split ',' | Where-Object { $_ -and $_ -ne 'none' })
$work = Join-Path $BuildRoot 'trailer'
$takes = Join-Path $work "takes-$Language"
$art = Join-Path $BuildRoot 'grid-gallery-art'
$albums = Join-Path $work 'albums'
New-Item -ItemType Directory -Force $takes | Out-Null
foreach ($tool in 'ffmpeg', 'python') { if (!(Get-Command $tool -ErrorAction SilentlyContinue)) { throw "Falta $tool." } }
if (!(Test-Path -LiteralPath (Join-Path $art '367520/capsule.jpg'))) { throw "Falta el arte de prueba en $art. Ejecuta antes scripts/GridGallery.ps1, que lo descarga." }

$score = Join-Path $work 'music.wav'
if ($Music) { Invoke-Checked 'ffmpeg' @('-hide_banner', '-loglevel', 'error', '-y', '-i', (Resolve-Path $Music).Path, '-ar', '48000', '-ac', '2', $score) }
elseif (!(Test-Path -LiteralPath $score)) { Invoke-Checked 'python' @((Join-Path $ProjectRoot 'tools/trailer/music.py'), $score) }

# Bandas sonoras y discos reales: portada, canciones y duración, del catálogo público de iTunes.
if (!(Test-Path -LiteralPath $albums)) { Invoke-Checked 'python' @((Join-Path $ProjectRoot 'tools/trailer/albums.py'), $albums) }
if ($Parts.Count) {
    if (!$NoBuild) { Invoke-Checked $Dotnet @('build', (Join-Path $LauncherRoot 'ProjectLauncher.csproj'), '--no-restore', '-v', 'q') }
    # La música que suena dentro del programa (en silencio: la grabación no usa los altavoces) y el vídeo del televisor.
    $song = Join-Path $work 'song.mp3'
    Invoke-Checked 'ffmpeg' @('-hide_banner', '-loglevel', 'error', '-y', '-ss', '8', '-i', $score, '-b:a', '160k', $song)
    $film = Join-Path $work 'Hollow Knight.mp4'
    if (!(Test-Path -LiteralPath $film)) {
        $inputs = @(); $chain = @(); $n = 0
        foreach ($id in '367520', '367520', '367520') {
            $inputs += '-i', (Join-Path $art "$id/hero.jpg")
            $chain += "[${n}]scale=3840:-2,zoompan=z='$(1.15 + 0.35 * $n)+0.0012*on':x='(iw-iw/zoom)*($(0.15 + 0.3 * $n)+on/600)':y='(ih-ih/zoom)/2':d=100:s=1280x720:fps=30,setsar=1[v$n]"; $n++
        }
        Invoke-Checked 'ffmpeg' (@('-hide_banner', '-loglevel', 'error', '-y') + $inputs + @('-filter_complex', (($chain -join ';') + ';[v0][v1][v2]concat=n=3,loop=3:300[v]'), '-map', '[v]', '-pix_fmt', 'yuv420p', $film))
    }
    # Los juegos de consola salen de la biblioteca del usuario, que solo se lee: tienen contraportada, lomo y disco.
    $consoles = Join-Path $work 'console-art'
    if (!(Test-Path -LiteralPath $consoles)) { Invoke-Checked 'python' @((Join-Path $ProjectRoot 'tools/trailer/console_art.py'), (Join-Path $ProjectRoot 'user-data'), $consoles) }
    $env:PRISM_TRAILER_CONSOLE = $consoles
    $env:PRISM_TRAILER_ALBUMS = $albums
    $env:PRISM_GALLERY_LANGUAGE = $Language
    $env:PRISM_GALLERY_SIZE = '1920x1080'
    $env:PRISM_TRAILER_MUSIC = $song
    $env:PRISM_TRAILER_VIDEO = $film
    $oldData = $env:PROJECT_LAUNCHER_DATA
    $runs = @()
    # El grabador de Godot toma el tamaño y la calidad de los ajustes del proyecto, no de --resolution.
    $override = Join-Path $LauncherRoot 'override.cfg'
    if (Test-Path -LiteralPath $override) { throw "Ya existe $override; retíralo antes de grabar." }
    try {
        [IO.File]::WriteAllText($override, "[display]`nwindow/size/viewport_width=1920`nwindow/size/viewport_height=1080`n[editor]`nmovie_writer/video_quality=0.93`n")
        # Cada parte es un proceso con sus propios datos; como mucho tres a la vez, para que ninguno pierda el paso.
        foreach ($part in $Parts) {
            while (@($runs | Where-Object { !$_.Process.HasExited }).Count -ge 3) { Start-Sleep -Milliseconds 300 }
            $env:PROJECT_LAUNCHER_DATA = Join-Path $BuildRoot ('physical-gallery-' + [Guid]::NewGuid().ToString('N'))
            $log = Join-Path $takes "$part.log"
            $line = "--path `"$LauncherRoot`" --resolution 1920x1080 --fixed-fps 60 --write-movie `"$(Join-Path $takes "$part.avi")`" --log-file `"$log`" -- --physical-gallery `"$art`" `"$takes`" prisma-trailer-$part"
            $process = Start-Process -FilePath $Godot -ArgumentList $line -PassThru -WindowStyle Hidden
            $null = $process.Handle
            $runs += @{ Part = $part; Log = $log; Process = $process }
        }
        foreach ($run in $runs) {
            $run.Process.WaitForExit()
            if (!(Select-String -LiteralPath $run.Log -SimpleMatch 'PROJECT_LAUNCHER_GALLERY_OK' -Quiet)) { throw "La parte $($run.Part) no terminó; mira $($run.Log)." }
            Write-Output "Grabada: $($run.Part)"
        }
    }
    finally {
        $env:PROJECT_LAUNCHER_DATA = $oldData
        Remove-Item -LiteralPath $override -ErrorAction SilentlyContinue
    }
}
if ($RecordOnly) { return }
$video = Join-Path $work "PRISM-trailer-$Language.mp4"
$compose = @((Join-Path $ProjectRoot 'tools/trailer/compose.py'), '--takes', $takes, '--music', $score, '--art', $art, '--albums', $albums, '--language', $Language, '--tv', $Tv, '--output', $video)
if ($Voice) { $compose += '--voice', (Resolve-Path $Voice).Path }
if ($VoiceCut) { $compose += '--voice-cut', $VoiceCut }
if ($SoundOnly) { $compose += '--sound-only' }
Invoke-Checked 'python' $compose
Write-Output "Tráiler: $video"
