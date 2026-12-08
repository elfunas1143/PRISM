# Traspaso entre agentes

Estado vivo para retomar el trabajo sin el historial de la conversación. Actualizar tras cada bloque significativo. El detalle histórico está en [PROGRESS](PROGRESS.md), las decisiones en [DECISIONS](DECISIONS.md) y los bloqueos en [TECHNICAL_PENDING](TECHNICAL_PENDING.md).

Última actualización: 2026-12-07 · Claude Code. **Fase 12 cerrada.** Con ella termina la hoja de ruta de [ROADMAP.md](ROADMAP.md). El usuario pidió detenerse al terminarla.

## Situación

- **Fases completadas y verificadas (Windows 11):**
  - 0 y 1;
  - 2, salvo lo bloqueado;
  - 3, salvo F3-10;
  - 4 a 12.
- **Última tarea completada:** F12-11, las pruebas finales:
  - `Test.ps1 -Desktop`: 223/223;
  - portable `build/portable-90c015fc`;
  - instalador `build/ProjectLauncher-Setup-0.12.0.exe`, con `InstallerTest.ps1` real 5/5;
  - `ConsoleLive.ps1` real 5/5;
  - `Benchmark.ps1` con 500 y 5000 juegos.
- **Tarea en desarrollo:** ninguna.
- **Siguiente tarea exacta:** no hay fase pendiente en la hoja de ruta. Lo siguiente depende del usuario:
  1. su revisión visual (lista abajo);
  2. la decisión de publicar o no, de la que dependen la licencia, la firma, las actualizaciones, la revisión legal de YouTube y el inventario de plugins GPL de LibVLC;
  3. las mejoras medidas que quedan:
     - carga asíncrona de carátulas al cambiar de estante en el Librero (peor caso, 237 ms con 5000 juegos);
     - la apertura del Librero con 5000 juegos (1,3 s);
     - el cambio de página de la Cuadrícula (~40 ms).
- **Bloqueado:**
  - F3-10, RetroAchievements: requiere credenciales.
  - Los catálogos poseídos de Steam y Epic: requieren claves de API.
  - La clave y el canal de actualizaciones: dependen de la decisión de publicar.
- **Validación pendiente:**
  - Windows 10 y Windows 10 1809.
  - Otras GPU y gráficos integrados.
  - Una unidad exFAT.
  - El volumen por aplicación en Windows estable.
  - Narrador o NVDA con una persona.
  - La pregunta interactiva al desinstalar.
  - La revisión visual del usuario: TV (F9-10), propuestas de las fases 7 y 8, modelos y widgets de las fases 11 y 12. Los modelos se pueden ver con `--render-official-models <carpeta>`.
  - Detalle en TECHNICAL_PENDING.
- **Errores conocidos:**
  - El controlador AMD hace que Godot termine con 0xC0000409 al cerrar, después de terminar bien. En el portable ocurre siempre. `Test.ps1`, `Package.ps1` y `Benchmark.ps1` lo advierten.
  - La restauración de un respaldo falló una vez en el portable (ver TECHNICAL_PENDING).

## Notas técnicas de la fase 12

- **Atajos:**
  - `ControlShortcuts` (núcleo) define las acciones, la asignación automática, los conflictos y `ShortcutStore` (`control_shortcuts`, esquema 34).
  - `LauncherInput.Configure(settings, custom)` reconstruye las acciones `launcher_*`. `ShortcutHint(action)` da el texto de ayuda con la asignación real.
- **Accesibilidad:** `NameForAccessibility` se conecta a `NodeAdded`. La regresión audita con `CheckAccessibility` y vigila todos los diálogos.
- **Librero:**
  - La cámara se desliza con `cameraMove`; `Project()` usa el encuadre de destino.
  - Caché de carátulas: `spines` (materiales) con `artUse` y `TrimArt()` al final de `Render()`. `ReleaseArt()` al recargar.
  - Las cajas visibles se reutilizan (metadatos `game` y `art`).
- **Medición:** `--benchmark <informe> [--games N]` solo se ejecuta si la carpeta de datos empieza por `benchmark-`. Úsese `scripts/Benchmark.ps1`.
- **Modelos oficiales:** `RoundedBox` (SurfaceTool) y texturas procedurales en `ProfilesScreen.OfficialPackage.cs`. Cambiar los modelos exige subir la versión del paquete (hoy 1.1.0) para que se actualice solo.
- **Instalador:**
  - `installer/ProjectLauncher.iss`, `scripts/Setup.ps1 -Installer` (Inno Setup 6.7.4 verificado), `scripts/Installer.ps1` y `scripts/InstallerTest.ps1`.
  - La versión sale de `LauncherVersion.Current` (0.12.0).
- **Licencias:** `THIRD_PARTY_NOTICES.md`, `licenses/` y `--write-godot-licenses <ruta>` (lo usa `Package.ps1`).

## Notas técnicas de la fase 11

- `PackageStore` (`_database.Packages`):
  - `Inspect`, `Install(path, official)`, `SetEnabled`, `Uninstall`.
  - `Choose(slot, (id, file))`, `Chosen(slot)` y `Resolve("package:<id>/<archivo>")`.
  - `StoreMedia` copia las imágenes y conserva las referencias de los widgets.
- Ranuras: `model:<formato>`, `tv`, `turntable`, `template:virtual-case` y `template:booklet`.
- `LoadGridMedia` reconoce `package:`. Los widgets JSON se dibujan con `RenderPackageWidget`, que guarda los `SubViewport` en `_packageWidgets`; `ClearPackageWidgets()` los descarta tras cambiar paquetes.
- `InstallOfficialPackages()` se ejecuta en `_Ready` tras `InitializeWindows()` y busca `<exe>/packages/*.plpack`.
- `--build-official-package <ruta>` genera el paquete y cierra el programa antes de abrir la base de datos.
- En el Librero, `ShelfTelevision` acepta un modelo opcional y `ShelfRecords.BuildModelTurntable` monta el plato y el brazo sobre pivotes propios.

## Notas técnicas de la fase 10

- `InitializeWindows()` (en `_Ready`, tras `InitializeVideos`):
  - Recupera la barra si quedó oculta.
  - Aplica el monitor y la salida de audio.
  - Entra en modo consola si está configurado o con `--console`.
- En las pruebas (`--controller-smoke`, `--youtube-live-check`, `--startup-smoke`) o sin ventana se usa `HeldTaskbar`, que nunca toca la barra real.
- Para la regresión hay sustitutos inyectables:
  - `_windows` (`IWindowsSystem`), `_systemAudio` (`ISystemAudio`), `_startApp` y `_openPage`.
  - `_updateKey` y `_updateFolder`.
- Acción de entrada `launcher_universal`: botón guía y F6.
- `scripts/ConsoleLive.ps1 -Portable <exe>` oculta de verdad la barra de este equipo unos segundos. No forma parte de `Test.ps1`.

## Notas técnicas de la fase 9

- **Reproductor:** `LauncherVideo` es un nodo hijo de `ProfilesScreen` (`_video`).
  - Usa `VlcVideoEngine.Instance`, separado de `VlcEngine.Instance` (solo audio).
  - Fotogramas RGBA en una `ImageTexture`; sonido por `AudioStreamGenerator` en el bus `Video`.
  - Los eventos `Started` y `Stopped` llaman a `_music.SuspendForVideo()` y `ResumeAfterVideo()`.
- **YouTube:**
  - `YtDlpBackend.ResolveVideoAsync` y `DownloadVideoAsync`; los enlaces pasan por `LocalStreamProxy` (127.0.0.1).
  - La calidad automática usa `VideoPreferences.MeasuredBitsPerSecond`, guardado al cerrar el reproductor.
- **Interfaz:**
  - `PlayVideo(active, video, surface, opener, region, television, closed, rememberGrid)` crea la capa `VideoPlayerLayer` y sustituye `_back`, `_inspect` y `_viewOptions` mientras dura.
  - Superficies: `Window`, `FullScreen`, `Embedded` (zona de presentación de la XMB) y `Television` (la textura va a `ShelfTelevisionScreen` y la cámara mira al TV).
  - Categoría XMB `video:games`.
  - Botones `GameVideos` (ficha) y `ShelfVideos` (panel del Librero).
- **Regresión:**
  - `CheckVideos` en `ProfilesScreen.Smoke.cs` usa AVI y WAV sintéticos (`SyntheticVideo`) servidos por `SmokeYouTube`.
  - La verificación real (`CheckLiveVideos` en `ProfilesScreen.YouTubeLive.cs`) usa el tráiler de Sintel (`HOfdboHvshg`), de Blender, CC BY.
  - En headless la ventana mide 64 px de ancho: las comprobaciones de diseño comparan con la zona de presentación, no con la ventana.

## Últimos resultados (2026-12-07, Claude Code, Windows local, fase 11)

- `Test.ps1 -Desktop`: sin avisos; 220/220 .NET; regresión de mando correcta sin ventana y en escritorio, con `CheckCommunityPackages`.
- `Package.ps1`: `build/portable-dfb71b9c`, que incluye `packages/projectlauncher-official.plpack`; comprobaciones de motor, arranque y mando correctas.
- Esquema 33.

## Resultados de la fase 10

- `Test.ps1 -Desktop`: sin avisos; 208/208 .NET; regresión de mando correcta sin ventana y en escritorio, con `CheckWindowsIntegration`.
- `Package.ps1`: `build/portable-45e04943`, con las comprobaciones de motor, arranque y mando correctas. `ConsoleLive.ps1` correcto.
- Esquema 32.

## Resultados de la fase 9

- `Test.ps1 -Desktop`: sin avisos; 187/187 pruebas .NET (35 en `VideoTests`); regresión de mando correcta sin ventana y en escritorio, con `CheckVideos`; Windows correcto.
- `scripts/YouTubeLive.ps1`: correcta sin ventana contra YouTube real, fases 8 y 9 (unos 8 min), y con `-Portable build/portable-be1fae28/ProjectLauncher.exe`.
- `Package.ps1`: `build/portable-be1fae28/ProjectLauncher.exe` (318 MB), con las comprobaciones de motor, arranque y mando correctas.
- Esquema 31.

## Notas técnicas de la fase 8

- `LauncherMusic` es un nodo hijo de `ProfilesScreen` (`_music`):
  - Decodifica con LibVLC (`VlcAudioDecoder`, 44,1 kHz estéreo) hacia un `AudioStreamGenerator` en el bus `Music`, que lleva un analizador de espectro.
  - Al cambiar de perfil se detiene y carga las preferencias del nuevo perfil.
- `VlcStreamPlayer` reproduce la música propia de un juego en la XMB cuando Godot no puede decodificarla (FLAC, M4A, AAC). La copia se guarda en `cache/music-v1`.
- Atajo del menú rápido: F5, o `LauncherInput.MusicButton`. Es R3, salvo que R3 inspeccione; entonces L3, y si también está ocupado, el botón extra.
- El botón `InterfaceMusic` (♪) va después de Ficha en la barra de las tres interfaces. El título de la barra se recorta para no ensanchar la interfaz.
- El mueble de vinilos del Librero está en `ProfilesScreen.ShelfRecords.cs` (`ShelfRecords`):
  - Filas 0 (tornamesa), 1 (bandas sonoras) y 2 (álbumes).
  - Sigue a `LauncherMusic.Changed` para colocar el disco, mover el brazo y girar el plato.
- XMB:
  - Las categorías de música usan las claves `music:soundtracks` y `music:albums`, con `GameEntry` sintéticos cuyo `Id` es el del álbum o la canción.
  - El código de juego se protege con `InMusic()`.
  - Los visualizadores están en `ProfilesScreen.XmbMusic.cs`.
- YouTube (`ProfilesScreen.YouTube.cs` y `YouTubeMusic.cs`):
  - Las canciones en streaming tienen la ruta `youtube:<id>`. `LauncherMusic.Locate` obtiene el enlace de audio de forma asíncrona y, mientras tanto, `Loading` es verdadero.
  - Al descargar, `MusicStore.SetTrackPath` apunta la canción al archivo.
  - La regresión sustituye yt-dlp con `YouTubeBackendOverride` (`SmokeYouTube`). El servicio `YouTube` se reconstruye cuando cambia ese sustituto.
  - Deno es opcional: `<datos>/tools/deno/deno.exe`, con el botón `MusicYouTubeDeno` del diálogo de YouTube.
  - Los enlaces HTTPS llegan a LibVLC a través de `RangedHttpStream` y `RangedMediaInput` (`ProjectLauncher.Media.Windows`), no con su acceso HTTP propio.
  - La verificación real está en `ProfilesScreen.YouTubeLive.cs`. Solo se ejecuta con `--youtube-live-check` y una carpeta de datos `youtube-live-*` (`scripts/YouTubeLive.ps1`).
- Bandas sonoras por juego (`SoundtrackSearch.cs` y `ProfilesScreen.Soundtracks.cs`):
  - Botón `GameSoundtracks` en la ficha.
  - Pantallas `ShowGameSoundtracks` (asociaciones) y `ShowSoundtrackSearch` (búsqueda).
  - Proveedores `ISoundtrackProvider`; el actual es `YouTubeSoundtrackProvider`.
  - Asociaciones en `game_soundtracks` (`MusicStore.LinkGame`, `UnlinkGame`, `MoveGameLink`, `GameAlbums`).
  - `music_albums.source` evita importar dos veces la misma lista.
  - En la fase 9, los vídeos de YouTube pueden reutilizar `YtDlpBackend`.
- La regresión genera tonos WAV de 2 s, así que pone la repetición en «todo» antes de comprobar estados que duran varios segundos.

## Últimos resultados (2026-12-07, Claude Code, Windows local)

- `Test.ps1 -Desktop`: sin avisos; 103/103 pruebas .NET; regresión de mando sin ventana y en escritorio; Windows y WebView2 correctos.
- `Package.ps1`: `build/portable-4b22b3a6/ProjectLauncher.exe` verificado.
- Esquema 28.
- La regresión de mando tiene un límite de 6000 fotogramas y dura unos 42 s.
- Capturas opcionales: definir `PROJECT_LAUNCHER_CAPTURE_DIR` antes de `Test.ps1 -Desktop` guarda capturas del Librero y de la XMB (`xmb-presentation.png`, `xmb-appearance.png`).

## Pendientes de fase 2

Bloqueados (no pedir credenciales al usuario hasta que él lo indique):
- Catálogo poseído de Steam: requiere clave de API y SteamID. Catálogo poseído de Epic: sin vía autorizada documentada para enumerar la biblioteca.
- IGDB (Twitch Client ID/Secret), ScreenScraper, TheGamesDB, RAWG, MobyGames y RetroAchievements: requieren cuenta o clave.
- GOG, Xbox, Ubisoft, Battle.net, EA, Amazon e itch.io: el equipo no tiene instalaciones de prueba.
- Validación de compresión portátil en una unidad exFAT real.

Independientes, sin credenciales, pendientes de priorizar:
- Prioridad regional del arte fuera de Steam. Recompresión PNG sin pérdida conservando ICC y metadatos.

## Lecciones

- Nunca pedir a Windows que ejecute el EXE sintético de la regresión: muestra un diálogo modal que bloquea el portable. `GameLauncher` valida la cabecera PE antes de lanzar.
- `Package.ps1` no tiene BOM, así que PowerShell 5.1 muestra los acentos de sus mensajes mal codificados. Es cosmético.

## Cambios sin confirmar

Ninguno al cierre de la fase 11. Revisar `git status` al empezar.

## Cómo retomar

1. `git status` y `git log --oneline -10`. Si hay cambios ajenos, verificarlos antes de confirmarlos en un commit separado.
2. `scripts/Build.ps1 -Restore` y `scripts/Test.ps1 -Desktop`. Al cerrar un incremento, `scripts/Package.ps1`.
3. Seguir la siguiente tarea exacta de arriba.
4. Toda interfaz nueva necesita textos en español e inglés, acceso desde Cuadrícula, Librero y XMB y su paso en la regresión de `src/ProjectLauncher/ProfilesScreen.Smoke.cs`.
5. Commits con `git -c user.name="Project Launcher" -c user.email="project-launcher@local.invalid" commit`.

## Archivos clave

- Núcleo, en `src/ProjectLauncher.Core/`:
  - `LauncherDatabase.cs`: migraciones (esquema 33).
  - `CommunityPackages.cs`: paquetes, recursos y widgets declarativos (fase 11).
  - `WindowsIntegration.cs`, `SafeArchive.cs` y `LauncherUpdates.cs`: Windows, ZIP seguro y actualizaciones (fase 10).
  - `GameVideos.cs`: vídeos por juego, clasificador, búsqueda, calidad y preferencias de vídeo.
  - `LauncherBackups.cs`: Reset y respaldos.
  - `LibraryStore.cs`: biblioteca.
  - `ResourceStore.cs`: recursos y `OpenManual`.
  - `GameManual.cs`: páginas de manuales.
  - `PhysicalFormats.cs`: catálogo con clasificación y fuente de las medidas, propuesta por plataforma, región y edición, elección de formato y medidas personalizadas.
  - `GameLauncher.cs`, `GameSessions.cs`, `ProcessObserver.cs` y `EmulatorStore.cs`: lanzamiento y sesiones.
  - `GameCollections.cs`, `GridLayouts.cs`, `GridMedia.cs` y `GifDecoder.cs`: Cuadrícula.
  - `ShelfStore.cs`, `ShelfLayout.cs` y `UserCollections.cs`: Librero y colecciones con nombre, compartidas con la XMB.
  - `XmbStore.cs`: apariencia, representación y categorías de la XMB.
- Inspección y manuales: `src/ProjectLauncher/ProfilesScreen.Inspection.cs` (visor, modelos procedurales, `LoadPhysicalModel` y validación GLB) y `ProfilesScreen.Manual.cs` (lector). La acción `launcher_inspect` está en `LauncherInput.cs` y `_inspect` se asigna en Grid, Shelf y Xmb.
- Cuadrícula: `ProfilesScreen.Grid.cs`, `ProfilesScreen.Folders.cs`, `ProfilesScreen.Widgets.cs`, `ProfilesScreen.Collections.cs`, `GridSurface.cs` y `GridTileButton.cs`.
- Lanzamiento en la interfaz: `ProfilesScreen.Launch.cs`.
- XMB: `ProfilesScreen.Xmb.cs`, con categorías, presentación, música, opciones e iconos.
- Modelo 3D compartido entre la inspección y la XMB: `ProfilesScreen.PhysicalModel.cs`.
- Librero: `ProfilesScreen.Shelf.cs`. Contiene la escena, la navegación, los modos de mover y decorar, los diálogos de Opciones y `ShelfLighting`.
- Regresión: `ProfilesScreen.Smoke.cs`.
  - Tope: 2400 fotogramas.
  - Si termina con «Object was deleted while awaiting a callback» repetido y señal 11, se bloqueó hasta el tope: buscar un bucle (por ejemplo, de tamaño) y no el cierre.
  - Con PowerShell 5.1 cualquier `GD.PushWarning` hace fallar `Test.ps1`. Los rechazos previstos se registran con `GD.Print`.
  - Los diálogos se liberan al ocultarse: comprobar con `!IsInstanceValid(x) || !x.Visible`.
  - `ProfilesScreen` es un `CenterContainer`: los paneles a pantalla completa fijan `CustomMinimumSize` en `RefreshFormSize`.
- Pruebas: `tests/ProjectLauncher.Tests/`. Las de formatos están en `PhysicalFormatTests.cs` y las de manuales, en `ResourceStoreTests.cs`.
