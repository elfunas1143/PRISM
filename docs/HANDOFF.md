# Traspaso entre agentes

Estado vivo para retomar el trabajo sin el historial de la conversación. Actualizar tras cada bloque significativo. El detalle histórico está en [PROGRESS](PROGRESS.md), las decisiones en [DECISIONS](DECISIONS.md) y los bloqueos en [TECHNICAL_PENDING](TECHNICAL_PENDING.md).

Última actualización: 2026-12-07 · Claude Code. **Fase 8 en desarrollo.** El usuario pidió avanzar hasta cerrar la fase 8 y detenerse.

## Situación

- **Fase actual:** 8, biblioteca musical ([PHASE_8.md](PHASE_8.md)).
- **Completado y verificado:**
  - Fases 0 y 1, incluida la prueba física del mando.
  - Fase 2, salvo lo bloqueado (ver abajo).
  - Fase 3, salvo F3-10.
  - Fases 4, 5 y 6. El usuario validó visualmente el Librero el 2026-12-07.
  - Fase 7, con F7-10 dependiente de las fases 8 y 9.
  - Fase 8: núcleo (90d667c); sección Música, reproductor global, menú rápido y vinilo inspeccionable (65f16b0).
- **Última tarea completada:** sección Música (F8-01 a F8-10).
- **En desarrollo:** F8-11, mueble de vinilos y tornamesa del Librero.
- **Bloqueado:** F3-10 (RetroAchievements, requiere credenciales), los puntos de fase 2 de abajo y F8-13 (YouTube).
- **Decisiones pendientes del usuario:** F8-13, YouTube (ver TECHNICAL_PENDING).
- **Errores conocidos:** ninguno abierto.
- **Pendiente visual del usuario:** la presentación 3D y las ondas de la XMB en pantalla completa.

## Siguiente tarea exacta

1. F8-11, Librero:
   - `ShelfMusicCabinet` con dos compartimentos (bandas sonoras y álbumes) y fundas reales, con material de `MusicPreferences.Cabinet`.
   - Seleccionar un álbum: inspeccionar o reproducir.
   - Reproducir: animación de extraer el vinilo y colocarlo en `ShelfTurntable`, con plato que gira, brazo y controles flotantes.
2. F8-12, XMB:
   - Categorías Bandas sonoras y Álbumes tras las de juegos.
   - Reproductor de estilo PS3.
   - Visualizadores con `LauncherMusic.Spectrum()`.
   - Diálogo de preferencias de música, que incluya la pausa al jugar.
3. Cerrar la fase:
   - Documentación: PHASE_8, MUSIC_LIBRARY, DECISIONS, TECHNICAL_PENDING y PROGRESS.
   - `Test.ps1 -Desktop` y `Package.ps1`.
   - Comprobar que la carpeta `libvlc` está en el portable.

## Notas técnicas de la fase 8

- `LauncherMusic` es un nodo hijo de `ProfilesScreen` (`_music`):
  - Decodifica con LibVLC (`VlcAudioDecoder`, 44,1 kHz estéreo) hacia un `AudioStreamGenerator` en el bus `Music`, que lleva un analizador de espectro.
  - Al cambiar de perfil se detiene y carga las preferencias del nuevo perfil.
- `VlcStreamPlayer` reproduce la música propia de un juego en la XMB cuando Godot no puede decodificarla (FLAC, M4A, AAC). La copia se guarda en `cache/music-v1`.
- Atajo del menú rápido: F5, o `LauncherInput.MusicButton`. Es R3, salvo que R3 inspeccione; entonces L3, y si también está ocupado, el botón extra.
- El botón `InterfaceMusic` va después de Ficha en la barra de las tres interfaces. El título de la barra se recorta para no ensanchar la interfaz.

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

Ninguno al cierre de la fase 7. Revisar `git status` al empezar.

## Cómo retomar

1. `git status` y `git log --oneline -10`. Si hay cambios ajenos, verificarlos antes de confirmarlos en un commit separado.
2. `scripts/Build.ps1 -Restore` y `scripts/Test.ps1 -Desktop`. Al cerrar un incremento, `scripts/Package.ps1`.
3. Seguir la siguiente tarea exacta de arriba.
4. Toda interfaz nueva necesita textos en español e inglés, acceso desde Cuadrícula, Librero y XMB y su paso en la regresión de `src/ProjectLauncher/ProfilesScreen.Smoke.cs`.
5. Commits con `git -c user.name="Project Launcher" -c user.email="project-launcher@local.invalid" commit`.

## Archivos clave

- Núcleo, en `src/ProjectLauncher.Core/`:
  - `LauncherDatabase.cs`: migraciones (esquema 28).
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
