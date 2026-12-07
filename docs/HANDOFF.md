# Traspaso entre agentes

Estado vivo para retomar el trabajo sin el historial de la conversación. Actualizar tras cada bloque significativo. El detalle histórico está en [PROGRESS](PROGRESS.md), las decisiones en [DECISIONS](DECISIONS.md) y los bloqueos en [TECHNICAL_PENDING](TECHNICAL_PENDING.md).

Última actualización: 2026-12-07 · Claude Code. **Fase 7 cerrada.** La sesión se detuvo al terminarla; la fase 8 no se ha empezado.

## Situación

- **Fase actual:** 7 cerrada ([PHASE_7.md](PHASE_7.md)). Siguiente: fase 8, biblioteca musical.
- **Completado y verificado:**
  - Fases 0 y 1, incluida la prueba física del mando.
  - Fase 2, salvo lo bloqueado (ver abajo).
  - Fase 3, salvo F3-10.
  - Fases 4, 5 y 6. El usuario validó visualmente el Librero el 2026-12-07.
  - Fase 7, con F7-10 dependiente de las fases 8 y 9.
- **Última tarea completada:** XMB completa, F7-03 a F7-09.
- **En desarrollo:** nada.
- **Bloqueado:** F3-10 (RetroAchievements, requiere credenciales) y los puntos de fase 2 de abajo.
- **Dependencias abiertas:** F7-10, las categorías de música (con visualizadores) y de vídeo de la XMB, que se integran en las fases 8 y 9.
- **Decisiones pendientes del usuario:** ninguna.
- **Errores conocidos:** ninguno abierto.
- **Pendiente visual del usuario:** revisar la presentación 3D y las ondas de la XMB en pantalla completa.

## Siguiente tarea exacta: fase 8, biblioteca musical

1. Crear `docs/PHASE_8.md` desglosando el punto 8 de [ROADMAP.md](ROADMAP.md) y [MUSIC_LIBRARY.md](MUSIC_LIBRARY.md):
   - Biblioteca musical con archivos locales.
   - Categorías y estadísticas.
   - Vinilos y tornamesa: el mueble musical del Librero ya existe como geometría (`ShelfMusicCabinet` y `ShelfTurntable`).
   - Visualizadores.
   - Integraciones autorizadas según los prototipos.
2. Al tener reproducción, añadir:
   - FLAC, M4A y AAC a `XmbMusicStream` en `ProfilesScreen.Xmb.cs`; hoy quedan en silencio.
   - Las categorías de música de la XMB (F7-10).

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
