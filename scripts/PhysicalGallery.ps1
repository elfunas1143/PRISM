param(
    [string]$Output = '',
    [int]$Width = 1920,
    [int]$Height = 1080,
    # ps1: los modelos de PlayStation (R4.2); formats: el resto de consolas (R4.2); shelf: la habitación del librero (R5, cinco capturas);
    # xmb: la XMB (R6, cinco capturas; descarga los logotipos originales de Wikimedia Commons a la carpeta desechable).
    # resources: el administrador de recursos (R7, cinco capturas; las búsquedas responden con el arte de prueba, sin red).
    # music: la biblioteca musical (R8, diez capturas: biblioteca, lista, ficha, «Más…», ventanas, información, arte y playlists; álbumes de prueba con el arte de Hades y tonos generados, sin red).
    # records: el mueble de vinilos y las tres tornamesas del Librero (R9, cinco capturas; los mismos álbumes de prueba).
    # xmbmusic: la categoría Música de la XMB, su reproductor y los visualizadores (R10, cinco capturas; los mismos álbumes).
    # tv: el televisor del Librero y los tráilers en las tres interfaces (R11, cinco capturas; un tráiler generado con el arte de prueba).
    # settings: la pantalla de Ajustes, una ventana y una confirmación sobre ella y los ajustes rápidos (R12, cinco capturas).
    # library: el buscador global, el teclado, la biblioteca en lista y en cuadrícula y la ficha con la caja 3D (R13, cinco capturas).
    # downloads: descargas en tarjetas, almacenamiento con su gráfica y estadísticas de juegos y de música (R14, cinco capturas; datos de prueba).
    # profiles: el selector de perfiles, el selector de avatar, los cuatro pasos del asistente y un tutorial interactivo (R15, siete capturas; perfiles de prueba).
    # sounds: el logotipo de arranque, las notificaciones, los volúmenes por categoría y los estados vacíos del Librero y la XMB (R16, cinco capturas).
    # graphics: el Librero con los perfiles gráficos bajo, medio, alto y ultra, y las opciones gráficas en Ajustes (R17, cinco capturas).
    # final: el explorador de archivos propio (abrir y guardar), la XMB, la Cuadrícula y el Librero vacío (R18, cinco capturas).
    # editpanels: «Editar interfaz» de la XMB y del Librero (dos capturas).
    # menus: el menú lateral con el aspecto del Librero y de la XMB (cinco capturas; volumen simulado).
    # wall: pósteres llevados a los límites de la pared, vistos desde el televisor, el librero, los vinilos y la tornamesa con el zoom más lejano (cinco capturas).
    # clocks: los relojes del Librero encima del librero y en la pared, su editor y una lámina grande que se queda dentro de la base (cinco capturas).
    # widgets: «Último juego» y «Tiempo jugado» del Librero: el expositor con las tres últimas cajas, los contadores, el periódico en la pared, las placas de latón y el editor (cinco capturas).
    # panel: el Panel X, la interfaz al estilo de la primera Xbox: menú, Juegos, biblioteca, opciones y buscador (cinco capturas).
    # panelmedia: la música, el reproductor, los vídeos, el tráiler y Personalizar en azul (cinco capturas).
    # panelmenus: Ajustes del Panel X, y el menú lateral y las opciones del juego con su aspecto (tres capturas).
    # panelsearch: el buscador general y su teclado sobre el Panel X, el emblema de PRISM y el visualizador (cinco capturas).
    # paneltravel: tres momentos del viaje entre esferas y el giro del álbum al reproductor (cuatro capturas).
    # wii: el Menú Wii: menú, dos canales, disco y ficha del juego (seis capturas).
    # wiichannels: editar el icono, la presentación y el logo de un juego, y cada opción de qué se muestra (quince). wiimedia: música, vídeos, colecciones y tablón (cinco).
    # wiimenus: opciones, ajustes, menú lateral al estilo HOME, buscador y elección de interfaces (siete).
    # spiral: Espiral: menú, juegos, opciones del juego, Archivo y la tarjeta en grande (cinco). spiralmedia: música, playlists, tráileres y pantalla completa (cuatro).
    # spiralmenus: ajustes, fondo en espiral, noche, menú lateral y elección de interfaces (cinco).
    # console-spectrum, console-towers, console-cube, console-plaza, console-ship y console-bubbles: las interfaces de consola (trece o catorce cada una).
    # console-players-1, -2 y -3: los reproductores de música de las interfaces de consola y la ventana de R3 sobre cada una (se pueden generar a la vez).
    # console-paths-1 a -5: recorre con mando y flechas todas las páginas de las interfaces de consola y anota a dónde lleva cada dirección (tools/paths.py lo analiza).
    # Todos con el arte de prueba de Hades.
    [string]$Set = '',
    # Con el launcher ya compilado: permite varias galerías a la vez.
    [switch]$NoBuild
)
# R4: capturas de las cajas, discos, cartuchos y manuales con una biblioteca de prueba aislada.
# Reutiliza el arte promocional público de Steam que descarga GridGallery.ps1 en build/grid-gallery-art (fuera de Git);
# si falta, ejecuta primero ese script. Nunca se usa ni se modifica user-data: el launcher trabaja en una carpeta
# desechable build/physical-gallery-*, y el modo --physical-gallery se niega a ejecutarse con otra carpeta de datos.
. "$PSScriptRoot/Common.ps1"
if (!$NoBuild) { & "$PSScriptRoot/Build.ps1" }
if (!$Output) { $Output = Join-Path $ProjectRoot "build/screenshots/$(if ($Set) { $Set } else { 'physical' })" }
New-Item -ItemType Directory -Force $Output | Out-Null
$art = Join-Path $BuildRoot 'grid-gallery-art'
if (!(Test-Path -LiteralPath (Join-Path $art '1145360/capsule.jpg'))) {
    throw "Falta el arte de prueba en $art. Ejecuta antes scripts/GridGallery.ps1, que lo descarga."
}
$oldData = $env:PROJECT_LAUNCHER_DATA
try {
    $env:PROJECT_LAUNCHER_DATA = Join-Path $BuildRoot ('physical-gallery-' + [Guid]::NewGuid().ToString('N'))
    $log = Join-Path $BuildRoot "physical-gallery$(if ($Set) { "-$Set" }).log"
    $env:PROJECT_LAUNCHER_GALLERY_SIZE = "${Width}x$Height"
    $arguments = @('--path', $LauncherRoot, '--resolution', "${Width}x$Height", '--log-file', $log, '--', '--physical-gallery', $art, $Output)
    if ($Set) { $arguments += $Set }
    Invoke-Checked $Godot $arguments
    if (!(Select-String -LiteralPath $log -SimpleMatch 'PROJECT_LAUNCHER_GALLERY_OK' -Quiet)) { throw 'No se generaron las capturas de R4.' }
    Write-Output "Capturas en $Output"
}
finally { $env:PROJECT_LAUNCHER_DATA = $oldData }
