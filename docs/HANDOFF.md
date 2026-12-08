# Traspaso entre agentes

Estado vivo para retomar el trabajo sin el historial de la conversación. Actualizar tras cada bloque significativo. El detalle histórico está en [PROGRESS](PROGRESS.md), las decisiones en [DECISIONS](DECISIONS.md) y los bloqueos en [TECHNICAL_PENDING](TECHNICAL_PENDING.md).

Última actualización: 2026-12-07 · Claude Code. **Fase 9 (vídeos) cerrada: verificada con pruebas automáticas, con la regresión de mando y contra YouTube real.** El usuario pidió detenerse al terminarla; la fase 10 no se ha empezado.

## Situación

- **Fase actual:** 9 cerrada ([PHASE_9.md](PHASE_9.md)). Siguiente: fase 10, Windows: modo consola reversible, audio, energía, monitores, apps y actualizaciones (punto 10 de [ROADMAP.md](ROADMAP.md)).
- **Completado y verificado:**
  - Fases 0 y 1, incluida la prueba física del mando.
  - Fase 2, salvo lo bloqueado (ver abajo).
  - Fase 3, salvo F3-10.
  - Fases 4, 5 y 6. El usuario validó visualmente el Librero el 2026-12-07.
  - Fase 7, con F7-10 completo (vídeos de la XMB).
  - Fase 8, incluidos F8-13 y F8-14.
  - Fase 9, F9-01 a F9-12.
- **Última tarea completada:** verificación real de los vídeos, más cobertura del reproductor en la regresión y portable (commits a637c5f, 96d59c4 y 40cb8e1, más el de documentación).
- **En desarrollo:** nada.
- **Bloqueado:**
  - F3-10, RetroAchievements: requiere credenciales.
  - Los puntos de la fase 2 de abajo.
- **Decisiones pendientes del usuario:** ninguna. Se registró en DECISIONS (2026-12-07, fase 9) que los vídeos usan un reproductor propio y no el oficial; se revisará antes de distribuir.
- **Validación pendiente:**
  - Visual, del usuario en pantalla completa: los estilos y efectos del TV (F9-10) y el reproductor en ventana e integrado en la XMB.
  - Windows 10.
  - Detalle en TECHNICAL_PENDING.
- **Errores conocidos:**
  - El controlador AMD falla a veces al cerrar Godot tras la regresión (0xC0000409 en `amdxx64.dll`). Es anterior a la fase 9.
  - `Test.ps1` lo muestra como advertencia.
- **Pendiente visual del usuario (fases anteriores):**
  - De la fase 7: la presentación 3D y las ondas de la XMB.
  - De la fase 8: el mueble de vinilos, la tornamesa animada y los visualizadores en pantalla completa.

## Siguiente tarea exacta: fase 10, integración con Windows

1. Crear `docs/PHASE_10.md` a partir del punto 10 de [ROADMAP.md](ROADMAP.md) y de los documentos de Windows y del modo consola que enlaza.
2. Prototipar sin alterar Windows de forma permanente (ver TECHNICAL_PENDING): ocultar y restaurar el escritorio, notificaciones, audio por aplicación, monitores y actualización segura. La ventana auxiliar de la fase 0 ya ocultaba y restauraba su propio HWND.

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

## Últimos resultados (2026-12-07, Claude Code, Windows local, fase 9)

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

Ninguno al cierre de la fase 9. Revisar `git status` al empezar.

## Cómo retomar

1. `git status` y `git log --oneline -10`. Si hay cambios ajenos, verificarlos antes de confirmarlos en un commit separado.
2. `scripts/Build.ps1 -Restore` y `scripts/Test.ps1 -Desktop`. Al cerrar un incremento, `scripts/Package.ps1`.
3. Seguir la siguiente tarea exacta de arriba.
4. Toda interfaz nueva necesita textos en español e inglés, acceso desde Cuadrícula, Librero y XMB y su paso en la regresión de `src/ProjectLauncher/ProfilesScreen.Smoke.cs`.
5. Commits con `git -c user.name="Project Launcher" -c user.email="project-launcher@local.invalid" commit`.

## Archivos clave

- Núcleo, en `src/ProjectLauncher.Core/`:
  - `LauncherDatabase.cs`: migraciones (esquema 31).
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
