# Arquitectura

Descripción compacta para localizar el código. Las decisiones de diseño están en [DESIGN_SPEC.md](DESIGN_SPEC.md); el estado, en [PROJECT_STATUS.md](PROJECT_STATUS.md).

## Tecnología

- **Godot 4.8 .NET** (Forward+, Vulkan por defecto; `--rendering-driver d3d12` y OpenGL de compatibilidad con `scripts/Run.ps1 -Compatibility`).
- **.NET 10** (`global.json`, SDK 10.0.404 fijado), C#; proyectos `net10.0-windows10.0.17763.0`.
- **SQLite** (`Microsoft.Data.Sqlite`), **LibVLC** (`LibVLCSharp`, `VideoLAN.LibVLC.Windows`) para audio y vídeo, **Windows.Data.Pdf** para manuales, **ValveKeyValue** para Steam, **xUnit** para pruebas, **Inno Setup** para el instalador.
- yt-dlp y Deno no se incluyen: se descargan a petición desde sus repositorios oficiales y se verifican con SHA-256.
- Herramientas, SDK y paquetes NuGet viven en `.tools/` (`scripts/Common.ps1`); nunca se usa un `dotnet` o Godot del sistema.

## Estructura

| Carpeta | Contenido |
| --- | --- |
| `src/ProjectLauncher/` | Proyecto Godot: escena `Main.tscn`, la pantalla `ProfilesScreen` (clase parcial repartida en `ProfilesScreen.<Sistema>.cs`) y componentes de interfaz. |
| `src/ProjectLauncher.Core/` | Núcleo sin Godot: datos, biblioteca, recursos, música, formatos físicos, proveedores, preferencias. Probado por `tests/`. |
| `src/ProjectLauncher.Windows/` | Windows: modo consola y barra de tareas (`ConsoleShell`), audio del sistema (`SystemAudio`), monitores, energía y procesos (`WindowsSystem`). |
| `src/ProjectLauncher.Media.Windows/` | LibVLC: decodificadores de audio y vídeo, proxy local para streaming (`LocalStreamProxy`, `RangedHttpStream`). |
| `src/ProjectLauncher.Pdf.Windows/` | `WindowsPdfRenderer` (implementa `IManualRenderer`, sustituible por PDFium). |
| `tests/ProjectLauncher.Tests/` | Pruebas xUnit del núcleo (una clase por sistema, ver [TESTING.md](TESTING.md)). |
| `tools/WindowsProbe/` | Comprobación real de Windows y WebView2 que usa `Test.ps1 -Desktop`. |
| `scripts/` | Setup, Build, Test, Package, Installer y pruebas reales (ver [TESTING.md](TESTING.md)). |
| `installer/` | `ProjectLauncher.iss` (Inno Setup, por usuario). |
| `avatars/` | Avatares de personajes incluidos: `catalog.json` (categorías en orden y cada avatar con id, nombre, categorías, imagen y origen) e `images/<id>.webp`. Se copia junto al ejecutable (`Package.ps1`); en desarrollo se lee desde la raíz. |
| `tools/avatars/` | `build_avatars.py`: descarga (URL directa o API de MediaWiki), recorta (encuadre individual en la fuente o detector de caras), comprime a WebP y escribe el catálogo a partir de `sources.json`. Solo para desarrollo (Python 3, Pillow, numpy, opencv-python-headless 4.x). |
| `licenses/`, `THIRD_PARTY_NOTICES.md` | Licencias de terceros (se copian al portable). |

`ProfilesScreen` es el nodo raíz que construye todas las pantallas por código (no hay escenas por pantalla). Cada interfaz se construye con `BeginInterface` y vuelve con `_back`; las ventanas pasan por la capa común `WindowLayer`.

## Datos y persistencia

- **Ubicación** (`DataLocations.cs`): desarrollo → `user-data/` en la raíz del repositorio (marcador `.project-launcher-dev-root`); portable → `data` junto al ejecutable; instalado → `%LOCALAPPDATA%\Project Launcher\data` (marcador `project-launcher-install.ini`, traslado desde instalaciones anteriores). Las pruebas exigen `PROJECT_LAUNCHER_DATA` y se niegan a abrir `user-data` (código 2).
- **Base de datos** `launcher.sqlite` (`LauncherDatabase.cs`): migraciones en el array `Migrations` (la versión del esquema es su número); los almacenes (`LibraryStore`, `MusicStore`, `ShelfStore`, `XmbStore`, `ProfileStore`, `MetadataStore`, `ResourceStore`, `GameSessions`, `UserCollections`, `EmulatorStore`…) cuelgan de ella.
- **Carpetas junto a la base:** `media/` (recursos importados, deduplicados por SHA-256, `ResourceStore`), `cache/` (`PresentationCache` con tamaño máximo, descargas parciales, base de LaunchBox en `cache/launchbox/`), `models/` (GLB del usuario), `credentials/providers.dat` (claves de proveedores cifradas con DPAPI, fuera de los respaldos), `packages/` (contenido comunitario, suspendido).
- **Avatares de perfil:** `ProfileAvatar(Preset, Image)` en `profiles`. Un avatar de personaje se guarda como clave `c-<id>` del catálogo (sin cambio de esquema); si deja de existir se muestra la inicial. Las imágenes no se copian a los datos ni a los respaldos.
- **Respaldos** (`LauncherBackups.cs`, extensión `.plbackup`): copia en línea de SQLite y medios; `CopyWhenFree` reintenta si otra conexión lee. Interfaz en `ProfilesScreen.Backups.cs`.
- **Preferencias:** por perfil (`ProfileSettings`, preferencias de música, Librero, XMB, vídeo, sonido) y del equipo (`graphics_preferences`, `GraphicsSettings.cs`; Windows en `WindowsIntegration.cs`).

## Componentes compartidos de interfaz

| Sistema | Archivos |
| --- | --- |
| Raíz, arranque, atajos globales | `ProfilesScreen.cs` (`_UnhandledInput`, `_Ready`), `Main.cs`, `ProfilesScreen.Shell.cs` |
| Capa de ventanas (orden, foco, entrada) | `WindowLayer.cs` |
| Estilo universal | `LauncherStyles.cs` (`UniversalTheme`, `StyleScope`), `UniversalKit.cs` (iconos SVG, fondo desenfocado, selección), `UniversalRow.cs`; aspecto Prisma en `PrismUi.cs`, `ProfilesScreen.Prism.cs` y `PrismPages.cs`; aspecto propio del Librero y la XMB en `EditKit.cs` y `CreateOwnWindow` (`ProfilesScreen.EditPanel.cs`), y de la Cuadrícula en `GridKit.cs` |
| Ventanas universales | `ProfilesScreen.PreferenceDialogs.cs` (`CreateUniversalWindow`, `OpenFullScreenWindow`, `_windowBack`), `ProfilesScreen.Notices.cs` (`ShowConfirm`, `ShowNotice`); `ProfilesScreen.EditPanel.cs` (motor común de los paneles «Editar interfaz» del Librero y la XMB) y `EditKit.cs` (sus aspectos) |
| Colores de las ventanas de la Cuadrícula | `GridPalette.cs` (paleta a partir del aspecto; `Usual` para Nube y alto contraste). `ShowGrid` la asigna a `GridKit.Palette`; las ventanas usan los colores de `GridKit`, y las barras, `GridPalette.Usual` |
| Panel de música (R3) de todas las interfaces | `ProfilesScreen.GridMusic.cs` y `GridMusicKit.cs` (colores, barras y vinilo); `ProfilesScreen.MusicStyles.cs` (`MusicStyleOf`: colores, letra, disco y dibujo de cada interfaz). `OpenMusicControls` lo abre |
| Reproductores de Canales, Espiral y las seis de consola | `ProfilesScreen.MusicRoom.cs` (`MusicRoom`: secciones, discos, canciones, cola, menús y mando; `IMusicHost`, lo que pide a cada interfaz; `IMusicPage`; `MusicSpot`, dónde se abre). Cada interfaz solo dibuja: `MusicRooms.cs` (`ConsoleMusic`, `SpectrumRoom`, `TowersRoom`, `CubeRoom`) y `MusicRoomsMore.cs` (`PlazaRoom`, `ShipRoom`, `BubblesRoom`, `SpiralRoom`, `WiiRoom`). El Panel X tiene el suyo |
| Botones de la Cuadrícula | `GridBarButton.cs` (botón dibujado y barras de sonido) y `ProfilesScreen.GridChrome.cs`; cada distribución los coloca en `ProfilesScreen.Grid.cs` |
| Menú universal | `ProfilesScreen.UniversalMenu.cs`, `ProfilesScreen.UniversalMenuHome.cs` (portada), `ProfilesScreen.UniversalMenuQuick.cs` y `QuickGauge.cs` (ajustes rápidos); aspecto por interfaz (`UniversalMenu.Skin`): `GridKit.MenuTheme` y `EditKit.MenuTheme` |
| Ajustes | `ProfilesScreen.Settings.cs`; `Appearance.cs`, `Controls.cs`, `Graphics.cs`, `Audio.cs` |
| Opciones del juego | `ProfilesScreen.GameOptions.cs` |
| Buscador y teclado | `ProfilesScreen.Search.cs`, `ProfilesScreen.Keyboard.cs`, `TextEntry.cs` |
| Explorador de archivos | `ProfilesScreen.FileBrowser.cs` (`ShowFileBrowser`), núcleo `FileBrowsing.cs` |
| Notificaciones | `ProfilesScreen.Toasts.cs` |
| Perfiles, avatares, asistente, tutoriales | `ProfilesScreen.ProfileSelector.cs`, `Avatars.cs`, `Wizard.cs`, `Tutorial.cs`, `InterfaceSketch.cs`; núcleo `ProfileStore.cs`, `Profile.cs` |
| Sonidos e interfaz de audio | `InterfaceAudio.cs`, `ProfilesScreen.Audio.cs`; núcleo `LauncherAudio.cs` (`AudioPriority`, buses), `XmbSounds.cs` |
| Calidad gráfica | `ProfilesScreen.Graphics.cs` (`ApplyGraphicsTo` vía `SceneTree.NodeAdded`) |
| Entrada y controles | `LauncherInput.cs`, `ProfilesScreen.Controls.cs`; núcleo `ControlShortcuts.cs` |
| Funciones suspendidas | `LauncherFeatures.cs` (`CommunityContent`, `PerformanceMonitor` en falso) |

## Interfaces principales

| Interfaz | Archivos |
| --- | --- |
| Cuadrícula | `ProfilesScreen.Grid.cs`, `GridEditPanel.cs` (panel «Editar interfaz» por categorías), `GridWindows.cs` (ventanas y selector HEX), `GridWidgetEditor.cs` (editor de widgets con vista previa), `GridAnalogEditor.cs` y `GridClockThemeEditor.cs` (opciones de reloj), `GridOptions.cs`, `GridArt.cs`, `Folders.cs`, `Widgets.cs`, `Collections.cs`. Dibujo y controles en `GridKit.cs`, `GridSurface.cs`, `GridTile.cs` (`GridTile.Shuffle.cs`: barajado y confeti de Juego aleatorio), `GridVisuals.cs`, `GridClockFace.cs`, `GridAnalogFace*.cs` y `GridClockThemeArt*.cs`. Persistencia y modelos en `GridLayouts.cs`, `GridGeometry.cs`, `GridAppearance.cs`, `GridMedia.cs`, `GridClock.cs`, `GridAnalogClock.cs`, `GridClockThemes.cs` y `GameCollections.cs`. |
| Tiempo jugado en Cuadrícula | `GridPlayTime.cs` guarda los ajustes del widget a través de `GridLayouts.cs`. `GameSessions.cs` suma intervalos observados. `ProfilesScreen.GridPlayTime*.cs` contiene los selectores, el enlace a los recursos locales y la galería de prueba. `GridPlayTimeFace*.cs` dibuja la misma composición en la Cuadrícula, el editor y las muestras del selector. |
| Librero 3D | `ProfilesScreen.Shelf.cs` (cámara, caja flotante, panel; `WallViews` limita los pósteres a la pared que muestran las vistas; `Fits`/`Fit` mantienen cada decoración en su superficie), `ShelfClocks.cs` y `ShelfClockDial.cs` (relojes 3D con la esfera de la Cuadrícula), `ShelfWidgets.cs` y `ShelfPlayTimeDial.cs` (último juego y tiempo jugado: placa de latón, expositor con las cajas reales, contadores con la cara de la Cuadrícula y periódico; `ShelfWidgetLook` en el núcleo), `ShelfEditPanel.cs` (panel «Editar interfaz»), `ShelfDecorationEditor.cs` (editor de decoraciones) y `ShelfDecorationLook.cs` (acabados sticker y enmarcada, GIF y pegado), `ShelfRoom.cs` (habitación), `ShelfTextures.cs` (texturas incluidas: mosaicos sin costuras de madera, piedra, tela y tablas), `ShelfRecords.cs` (vinilos), `ShelfTurntables.cs`, `ShelfTelevision.cs`; núcleo `ShelfStore.cs`, `ShelfLayout.cs`, `ShelfRoomPresets.cs`; logotipos de las placas incluidos en `PlatformLogos/` (recursos incrustados, `PlatformLogoAssets.cs`; se regeneran con `scripts/PlatformLogoAssets.ps1`) |
| XMB | `ProfilesScreen.Xmb.cs` (navegación, presentación, listas), `XmbOptions.cs` (banda de opciones por niveles), `XmbPlayer.cs` (reproductor de música, cola y visualizadores), `XmbVideo.cs` (reproductor de tráileres), `XmbParts.cs` (piezas dibujadas), `XmbGallery.cs` (capturas), `XmbEditPanel.cs` (panel «Editar interfaz»), `XmbMusic.cs` (visualizadores), `XmbKit.cs` (tipografía, sonidos, ondas); núcleo `XmbStore.cs`, `PlatformLogos.cs` |
| Panel X | `ProfilesScreen.Panel.cs` (`PanelDeck`: pila de pantallas, entrada y arte; Principal, Juegos, Biblioteca y Opciones), `PanelMedia.cs` (Música, reproductor, Vídeos, Ajustes, Personalizar y tráiler), `PanelTravel.cs` (`PanelTrip`, el viaje entre esferas y el giro al reproductor; visualizador), `PanelPlate.cs` (placa del buscador general y de su teclado), `PanelCanvas.cs` (dibujo en las unidades del lienzo, perspectiva y zonas del ratón), `PanelKit.cs` (piezas SVG rasterizadas en segundo plano, letras de bloque, tonos, malla y `PanelSounds`), `PanelStore.cs`, `PanelGallery.cs`. Las piezas están en `Branding/panel.svgs`, que genera `python tools/panel/build.py` (`far` prolonga los trazos que salen de la pantalla; `PanelKit.Page` es lo que se dibuja alrededor del marco 16:9): no se edita a mano |
| Canales (`Wii` en el código) | `ProfilesScreen.Wii.cs` (`WiiDeck`: pila de pantallas, entrada y arte; menú y canal), `WiiArt.cs` (dibujo de canales, presentaciones y logo), `WiiGame.cs` (opciones del juego y `WiiAdjust`, editar canal), `WiiMedia.cs` (Colecciones, Música, Vídeos, Tablón, Opciones y Ajustes), `WiiHome.cs` (menú lateral), `WiiPictures.cs` (capturas); `WiiCanvas.cs` (dibujo en 1440×810, zonas y navegación), `WiiPointer.cs` (manita), `WiiSounds.cs`. Núcleo: `WiiStore.cs` (ajustes, orden, notas y aspecto de cada canal; las columnas `media` y `provider` de `wii_channels` son de las animaciones retiradas y ya no se usan) |
| Espiral (`Spiral` en el código) | `ProfilesScreen.Spiral.cs` (`SpiralDeck`: pila de pantallas, entrada, arte y tarjeta de la esquina; menú, juegos y hoja de opciones), `SpiralMedia.cs` (Música, Tráileres, Archivo, tarjeta en grande y Ajustes), `SpiralCard.cs` (la tarjeta y su pantalla de 48×32, `SpiralInk` con los colores y `SpiralSky`, el fondo con shader), `SpiralSounds.cs`, `SpiralPictures.cs` (capturas). Dibuja sobre `WiiCanvas` y usa `WiiCue`, los de Canales. Iconos en `Branding/spiral.svgs`. Núcleo: `SpiralStore.cs` (ajustes, modo de la tarjeta y récord) |
| Interfaces de consola: Espectro, Torres, Cubo, Plaza, Nave y Burbujas (`Spectrum`, `Towers`, `Cube`, `Plaza`, `Ship`, `Bubbles`; `LauncherInterfaces.Consoles`) | Base común en `ProfilesScreen.Console.cs` (`ConsoleDeck`, la pila de pantallas; `ConsoleSkin`, colores, letra, fondo y botones de cada una; `ConsolePage`, `ConsoleList`, `ConsoleGames`, `ConsoleCards`, `ConsoleSheet`, `ConsoleSettings`) y `ProfilesScreen.ConsoleMedia.cs` (`ConsoleFilms`; la música, en `MusicRoom`). Cada una solo dibuja, en `ProfilesScreen.Console<Nombre>.cs`. `ConsoleSounds.cs` (originales de `personal-<nombre>` y tonos propios), `ConsolePictures.cs` (capturas). El campo es `_consoleDeck`. Dibujos en `Branding/consoles.svgs`. Núcleo: `ConsoleStore.cs` (`Tone`, `Scene` y `Detail` son posiciones en las listas de cada `ConsoleSkin`) |
| Animaciones de inicio de las consolas | `ProfilesScreen.Intros.cs`: `ArriveAt` decide si toca al registrarse la interfaz; `IntroLayer` lleva el tiempo, que sigue al sonido, y se destapa. `IntroKit.cs`: `ConsoleIntro` (una animación es un dibujo en función del tiempo), `IntroPen` e `IntroLetters`. Las diez, en `IntroScenes.cs` e `IntroScenesMore.cs`. Ajuste: `ProfileSettings.Intros` |
| Presentación 3D | `PresentationTurntable.cs` (iluminación, entrada y giro de las cajas en Cuadrícula y XMB), `ProfilesScreen.PhysicalModel.cs` (modelos físicos) |

## Sistemas funcionales

| Sistema | Archivos |
| --- | --- |
| Biblioteca de juegos | `ProfilesScreen.Library.cs`, `Details.cs`, `Metadata.cs`, `MetadataBatch.cs`, `PersonalGames.cs`; núcleo `LibraryStore.cs`, `LibraryBrowsing.cs`, `MetadataStore.cs`, `WikidataGameProvider.cs` |
| Importación de tiendas | `ProfilesScreen.Steam.cs`; núcleo `SteamScanner.cs`, `SteamLibrary.cs`, `EpicScanner.cs`, `EpicLibrary.cs` |
| Ejecución y sesiones | `ProfilesScreen.Launch.cs`; núcleo `GameLauncher.cs`, `ProcessObserver.cs`, `GameSessions.cs`, `EmulatorStore.cs`, `RomPlatforms.cs` (consolas de ROM y perfiles de emulador); `ProfilesScreen.Emulators.cs` |
| Recursos gráficos | `ProfilesScreen.ResourceManager.cs` (administrador a pantalla completa), `Resources.cs` (almacenamiento), `ImageEditor.cs`, `CoverSplit.cs`, `ArtworkRegion.cs`, `SteamArtwork.cs`; núcleo `ResourceStore.cs`, `ResourceDownloads.cs`, `ArtworkProviders.cs` (proveedores, claves y páginas), `GameTitleMatch.cs` (coincidencia de títulos), `ManualArtwork.cs` (manuales de Internet Archive), `LaunchBoxArtwork.cs`, `CommonsArtwork.cs`, `SteamArtwork.cs`, `ResourceFileCompression.cs`, `PresentationCache.cs` |
| Descargas y estadísticas | `ProfilesScreen.Downloads.cs`, `Statistics.cs`; núcleo `DownloadProgress.cs` |
| Modelos físicos e inspección | `ProfilesScreen.PhysicalModel.cs`, `PhysicalParts.cs`, `Inspection.cs`, `Manual.cs` (lector); núcleo `PhysicalFormats.cs` (formatos, medidas y su clasificación), `PhysicalLooks.cs` (aspecto por consola), `GameManual.cs` |
| Música | `ProfilesScreen.MusicLibrary.cs` (biblioteca y reproductor), `Music.cs` (diálogos, cola, menú rápido), `Vinyl.cs`, `MusicArtwork.cs` (búsqueda automática del arte del álbum), `Soundtracks.cs`, `ThemeMusic.cs` (música al enfocar desde YouTube), `YouTube.cs`; `LauncherMusic.cs`; núcleo `MusicArtwork.cs` (proveedores de arte musical, MusicBrainz, formatos, coincidencia de títulos, estado de los proveedores, prioridades), `MusicStore.cs` (también el origen manual o automático de cada imagen), `MusicQueue.cs`, `YouTubeMusic.cs`, `SoundtrackSearch.cs` (búsqueda por juego y consola, y de música), `GameThemeMusic.cs` (canción de YouTube de cada juego y su elección), `GameReleases.cs` (sugerencias de juegos por consola, Wikidata), `CoverPalette.cs`; búsqueda y recorte de vinilos (`docs/VINYL_SEARCH.md`): `ProfilesScreen.VinylSearch.cs` (pestaña «Arte del vinilo» y completado automático), `ProfilesScreen.ProviderSettings.cs` (pantalla de proveedores de imágenes: Juegos y Álbumes › Portada, Contraportada y Vinilo), `VinylSourceRow.cs`, núcleo `VinylImaging.cs` (imagen RGBA, PNG y huellas), `VinylDetection.cs` (detección, corrección y evaluación del disco), `VinylCatalog.cs` (Discogs, MusicBrainz/CAA y relevancia), `VinylSources.cs` (fuentes, ajustes, descargas seguras de la web) y `VinylArtworkSearch.cs` (orquestador y `VinylArchive`) |
| Vídeo y tráilers | `ProfilesScreen.Videos.cs` (`VideoSurface`), `LauncherVideo.cs`, `VlcStreamPlayer.cs`; núcleo `GameVideos.cs` (`VideoPreferences`, `TelevisionStyles`) |
| Integración con Windows | `ProfilesScreen.Windows.cs`, proyecto `ProjectLauncher.Windows`; núcleo `WindowsIntegration.cs`, `AppIcons.cs` (iconos del shell), `LauncherUpdates.cs` |
| Avatares de personajes | `ProfilesScreen.CharacterAvatars.cs` (pantalla de filas por categoría, texturas, carpeta), `Avatars.cs` (resuelve las claves `c-<id>`); núcleo `CharacterAvatars.cs` (`CharacterAvatarCatalog`); datos `avatars/catalog.json` + `avatars/images/*.webp`; generador `tools/avatars/build_avatars.py` con `sources.json` |
| Acerca de y licencias | `ProfilesScreen.About.cs` |
| Contenido comunitario (suspendido, se conserva) | `ProfilesScreen.Packages.cs`, `WidgetEditor.cs`, `OfficialPackage.cs`; núcleo `CommunityPackages.cs`, `SafeArchive.cs` |

## Modos de ejecución especiales

Argumentos tras `--` (ver `ProfilesScreen.cs`): `--controller-smoke` (regresión, `ProfilesScreen.Smoke.cs`), `--startup-smoke`, `--engine-smoke`, `--physical-gallery <arte> <salida> [conjunto]` (`ProfilesScreen.PhysicalGallery*.cs`), galería de la Cuadrícula (`ProfilesScreen.Gallery.cs`), `--benchmark` (`ProfilesScreen.Benchmark.cs`), `--youtube-live-check` (`ProfilesScreen.YouTubeLive.cs`), `--build-official-package`, `--write-godot-licenses`, `--console`.

## Contrato de los modelos GLB/glTF

Un modelo que no cumple su contrato se ignora con un aviso en el registro y se usa el procedural; sus materiales PBR se conservan.

- **Caja por formato** (`data/models/<formato>.glb|.gltf` del usuario, o `models/` junto al ejecutable): unidades del modelo procedural, 1 unidad = 100 mm; origen en el centro del modelo cerrado, frente a +Z, arriba +Y, lomo en −X. Tapa en `CaseHinge` (eje Y, borde del lomo, −165° abierta) o `BoxFlap` (eje X, borde superior trasero, −115°). Soportes `Medium1…N` según la capacidad del formato. Superficies opcionales `FrontCover`, `BackCover`, `Spine`, `Interior`, `DiscLabel`, `CartridgeLabel` (UV 0–1; sin recurso quedan vacías). Medidas exteriores dentro del 15 % del formato. Animaciones opcionales `Open` y `Medium<N>Extract` (0,35 s las procedurales). *Nota: el documento de la fase 11 indicaba «metros» para la caja; la comprobación que aplica el código es la del 15 % sobre las medidas (`LoadPhysicalModel` en `ProfilesScreen.Inspection.cs`).*
- **Televisor** (`tv-model`): cualquier escala, frente a +Z, base en su punto más bajo; malla `Screen` con UV 0–1. Se escala a 12,2 unidades de ancho.
- **Tornamesa** (`turntable-model`): `Platter` (origen en el centro de la superficie, gira en Y) y `Tonearm` (origen en el pivote, apunta a +Z en reposo, gira −30°). Se escala a 450 mm de ancho.
- **Modelos universales** procedurales: disco óptico (`OpticalDisc`), manuales cuadrado y rectangular (`ManualSpec`), caja de cartón (`CardboardShell`), caja exterior (`OuterBox`) y extracción universal (`InspectionHeld`).
