# Traspaso entre agentes

Estado vivo para retomar el trabajo sin el historial de la conversación. Actualizar tras cada bloque significativo. El detalle histórico está en [PROGRESS](PROGRESS.md), las decisiones en [DECISIONS](DECISIONS.md) y los bloqueos en [TECHNICAL_PENDING](TECHNICAL_PENDING.md).

Última actualización: 2026-12-07 · Claude Code. **Fase 6 cerrada.** Por indicación del usuario («continúa hasta la fase 6»), la sesión se detuvo al terminarla; la fase 7 no se ha empezado.

## Situación

- **Fase actual:** 6 cerrada ([PHASE_6.md](PHASE_6.md)). Siguiente: fase 7, XMB.
- **Completado y verificado:**
  - Fases 0 y 1, incluida la prueba física del mando.
  - Fase 2, salvo lo bloqueado (ver abajo).
  - Fase 3, salvo F3-10.
  - Fases 4, 5 y 6 completas.
- **Última tarea completada:** Librero completo, F6-03 a F6-13.
- **En desarrollo:** nada.
- **Bloqueado:** F3-10 (RetroAchievements, requiere credenciales) y los puntos de fase 2 de abajo.
- **Decisiones pendientes del usuario:** ninguna.
- **Errores conocidos:** ninguno abierto.
- **Pendiente visual del usuario:** revisar el Librero en pantalla completa. Las capturas automáticas son de la ventana de prueba de 640 × 360. La ejecución manual de Godot con `--resolution 1600x900` no llegó a lanzar la regresión: el registro solo tenía la cabecera.

## Siguiente tarea exacta: fase 7, XMB

1. Crear `docs/PHASE_7.md` desglosando [INTERFACE_XMB.md](INTERFACE_XMB.md):
   - F7-01 y F7-02 ya están hechos (adelantados en F1-13).
   - Pendientes:
     - Iconos de consola o colección con el nombre debajo.
     - Colecciones manuales y automáticas como categorías: reutilizar `UserCollections` y la vista `ShelfStore.Rows`, que ya combina plataformas y colecciones.
     - Tras exactamente 3 segundos en un juego: entrada animada de la caja o el folleto 3D, rotación automática lenta hasta la inspección y música opcional del juego (silencio si no hay).
     - Representación global con excepciones por juego.
     - Personalización solo de colores y fondo de las ondas.
     - Reducir movimiento debe afectar a las animaciones sin impedir la navegación.
     - Lanzamiento directo desde la lista o la inspección, que ya existe.
     - Las categorías de música y vídeo dependen de las fases 8 y 9.
2. Para la caja 3D de la presentación, reutilizar los modelos de `ProfilesScreen.Inspection.cs`: conviene extraer la construcción del modelo a una función compartida en lugar de duplicarla.

## Últimos resultados (2026-12-07, Claude Code, Windows local)

- `Test.ps1 -Desktop`: sin avisos; 99/99 pruebas .NET; regresión de mando sin ventana y en escritorio; Windows y WebView2 correctos.
- `Package.ps1`: `build/portable-55991a1c/ProjectLauncher.exe` verificado.
- Esquema 27.
- Capturas opcionales: definir `PROJECT_LAUNCHER_CAPTURE_DIR` antes de `Test.ps1 -Desktop` guarda `shelf-start.png`, `shelf-night-metal.png` y `shelf-decorate.png`.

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

Ninguno al cierre de la fase 6. Revisar `git status` al empezar.

## Cómo retomar

1. `git status` y `git log --oneline -10`. Si hay cambios ajenos, verificarlos antes de confirmarlos en un commit separado.
2. `scripts/Build.ps1 -Restore` y `scripts/Test.ps1 -Desktop`. Al cerrar un incremento, `scripts/Package.ps1`.
3. Seguir la siguiente tarea exacta de arriba.
4. Toda interfaz nueva necesita textos en español e inglés, acceso desde Cuadrícula, Librero y XMB y su paso en la regresión de `src/ProjectLauncher/ProfilesScreen.Smoke.cs`.
5. Commits con `git -c user.name="Project Launcher" -c user.email="project-launcher@local.invalid" commit`.

## Archivos clave

- Núcleo, en `src/ProjectLauncher.Core/`:
  - `LauncherDatabase.cs`: migraciones (esquema 27).
  - `LauncherBackups.cs`: Reset y respaldos.
  - `LibraryStore.cs`: biblioteca.
  - `ResourceStore.cs`: recursos y `OpenManual`.
  - `GameManual.cs`: páginas de manuales.
  - `PhysicalFormats.cs`: catálogo con clasificación y fuente de las medidas, propuesta por plataforma, región y edición, elección de formato y medidas personalizadas.
  - `GameLauncher.cs`, `GameSessions.cs`, `ProcessObserver.cs` y `EmulatorStore.cs`: lanzamiento y sesiones.
  - `GameCollections.cs`, `GridLayouts.cs`, `GridMedia.cs` y `GifDecoder.cs`: Cuadrícula.
  - `ShelfStore.cs`, `ShelfLayout.cs` y `UserCollections.cs`: Librero y colecciones con nombre, compartidas con la XMB.
- Inspección y manuales: `src/ProjectLauncher/ProfilesScreen.Inspection.cs` (visor, modelos procedurales, `LoadPhysicalModel` y validación GLB) y `ProfilesScreen.Manual.cs` (lector). La acción `launcher_inspect` está en `LauncherInput.cs` y `_inspect` se asigna en Grid, Shelf y Xmb.
- Cuadrícula: `ProfilesScreen.Grid.cs`, `ProfilesScreen.Folders.cs`, `ProfilesScreen.Widgets.cs`, `ProfilesScreen.Collections.cs`, `GridSurface.cs` y `GridTileButton.cs`.
- Lanzamiento en la interfaz: `ProfilesScreen.Launch.cs`.
- Librero: `ProfilesScreen.Shelf.cs`. Contiene la escena, la navegación, los modos de mover y decorar, los diálogos de Opciones y `ShelfLighting`.
- Regresión: `ProfilesScreen.Smoke.cs`.
  - Tope: 2400 fotogramas.
  - Si termina con «Object was deleted while awaiting a callback» repetido y señal 11, se bloqueó hasta el tope: buscar un bucle (por ejemplo, de tamaño) y no el cierre.
  - Con PowerShell 5.1 cualquier `GD.PushWarning` hace fallar `Test.ps1`. Los rechazos previstos se registran con `GD.Print`.
  - Los diálogos se liberan al ocultarse: comprobar con `!IsInstanceValid(x) || !x.Visible`.
  - `ProfilesScreen` es un `CenterContainer`: los paneles a pantalla completa fijan `CustomMinimumSize` en `RefreshFormSize`.
- Pruebas: `tests/ProjectLauncher.Tests/`. Las de formatos están en `PhysicalFormatTests.cs` y las de manuales, en `ResourceStoreTests.cs`.
