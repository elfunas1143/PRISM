param(
    [string]$Output = '',
    [int]$Width = 1920,
    [int]$Height = 1080,
    # ps1: los modelos de PlayStation (R4.2); formats: el resto de consolas (R4.2); shelf: la habitación del librero (R5, cinco capturas);
    # xmb: la XMB (R6, cinco capturas; descarga los logotipos originales de Wikimedia Commons a la carpeta desechable).
    # resources: el administrador de recursos (R7, cinco capturas; las búsquedas responden con el arte de prueba, sin red).
    # music: la biblioteca musical (R8, cinco capturas; álbumes de prueba con el arte de Hades y tonos generados, sin red).
    # records: el mueble de vinilos y las tres tornamesas del Librero (R9, cinco capturas; los mismos álbumes de prueba).
    # xmbmusic: la categoría Música de la XMB, su reproductor y los visualizadores (R10, cinco capturas; los mismos álbumes).
    # tv: el televisor del Librero y los tráilers en las tres interfaces (R11, cinco capturas; un tráiler generado con el arte de prueba).
    # settings: la pantalla de Ajustes, una ventana y una confirmación sobre ella y los ajustes rápidos (R12, cinco capturas).
    # library: el buscador global, el teclado, la biblioteca en lista y en cuadrícula y la ficha con la caja 3D (R13, cinco capturas).
    # downloads: descargas en tarjetas, almacenamiento con su gráfica y estadísticas de juegos y de música (R14, cinco capturas; datos de prueba).
    # profiles: el selector de perfiles, el selector de avatar, el asistente y un tutorial interactivo (R15, cinco capturas; perfiles de prueba).
    # sounds: el logotipo de arranque, las notificaciones, los volúmenes por categoría y los estados vacíos del Librero y la XMB (R16, cinco capturas).
    # graphics: el Librero con los perfiles gráficos bajo, medio, alto y ultra, y las opciones gráficas en Ajustes (R17, cinco capturas).
    # final: el explorador de archivos propio (abrir y guardar), la XMB, la Cuadrícula y el Librero vacío (R18, cinco capturas).
    # Todos con el arte de prueba de Hades.
    [string]$Set = ''
)
# R4: capturas de las cajas, discos, cartuchos y manuales con una biblioteca de prueba aislada.
# Reutiliza el arte promocional público de Steam que descarga GridGallery.ps1 en build/grid-gallery-art (fuera de Git);
# si falta, ejecuta primero ese script. Nunca se usa ni se modifica user-data: el launcher trabaja en una carpeta
# desechable build/physical-gallery-*, y el modo --physical-gallery se niega a ejecutarse con otra carpeta de datos.
. "$PSScriptRoot/Common.ps1"
& "$PSScriptRoot/Build.ps1"
if (!$Output) { $Output = Join-Path $ProjectRoot $(if ($Set -eq 'ps1') { 'docs/redesign/screenshots/R4.2-PS1' } elseif ($Set -eq 'formats') { 'docs/redesign/screenshots/R4.2-formats' } elseif ($Set -eq 'shelf') { 'docs/redesign/screenshots/R5' } elseif ($Set -eq 'xmb') { 'docs/redesign/screenshots/R6' } elseif ($Set -eq 'resources') { 'docs/redesign/screenshots/R7' } elseif ($Set -eq 'music') { 'docs/redesign/screenshots/R8' } elseif ($Set -eq 'records') { 'docs/redesign/screenshots/R9' } elseif ($Set -eq 'xmbmusic') { 'docs/redesign/screenshots/R10' } elseif ($Set -eq 'tv') { 'docs/redesign/screenshots/R11' } elseif ($Set -eq 'settings') { 'docs/redesign/screenshots/R12' } elseif ($Set -eq 'library') { 'docs/redesign/screenshots/R13' } elseif ($Set -eq 'downloads') { 'docs/redesign/screenshots/R14' } elseif ($Set -eq 'profiles') { 'docs/redesign/screenshots/R15' } elseif ($Set -eq 'sounds') { 'docs/redesign/screenshots/R16' } elseif ($Set -eq 'graphics') { 'docs/redesign/screenshots/R17' } elseif ($Set -eq 'final') { 'docs/redesign/screenshots/R18' } else { 'docs/redesign/screenshots/R4.1' }) }
New-Item -ItemType Directory -Force $Output | Out-Null
$art = Join-Path $BuildRoot 'grid-gallery-art'
if (!(Test-Path -LiteralPath (Join-Path $art '1145360/capsule.jpg'))) {
    throw "Falta el arte de prueba en $art. Ejecuta antes scripts/GridGallery.ps1, que lo descarga."
}
$oldData = $env:PROJECT_LAUNCHER_DATA
try {
    $env:PROJECT_LAUNCHER_DATA = Join-Path $BuildRoot ('physical-gallery-' + [Guid]::NewGuid().ToString('N'))
    $log = Join-Path $BuildRoot 'physical-gallery.log'
    $arguments = @('--path', $LauncherRoot, '--resolution', "${Width}x$Height", '--log-file', $log, '--', '--physical-gallery', $art, $Output)
    if ($Set) { $arguments += $Set }
    Invoke-Checked $Godot $arguments
    if (!(Select-String -LiteralPath $log -SimpleMatch 'PROJECT_LAUNCHER_GALLERY_OK' -Quiet)) { throw 'No se generaron las capturas de R4.' }
    Write-Output "Capturas en $Output"
}
finally { $env:PROJECT_LAUNCHER_DATA = $oldData }
