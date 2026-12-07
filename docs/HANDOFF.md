# Traspaso entre agentes

Estado vivo para retomar el trabajo sin el historial de la conversación. Actualizar tras cada bloque significativo. El detalle histórico está en [PROGRESS](PROGRESS.md), las decisiones en [DECISIONS](DECISIONS.md) y los bloqueos en [TECHNICAL_PENDING](TECHNICAL_PENDING.md).

Última actualización: 2026-12-06 · Claude Code

## Situación

- **Fase actual:** 5 en curso ([PHASE_5.md](PHASE_5.md)): F5-01 a F5-06 verificados, F5-07 verificado salvo PDF y el cargador de F5-08 verificado (faltan modelos artísticos con licencia). Queda F5-09 (variantes regionales y formatos pendientes). Las fases 3 y 4 están implementadas; F3-10 sigue bloqueado.
- **Fases 0 y 1:** completas y validadas, incluida la prueba física del mando.
- **Fase 2:** implementada salvo lo bloqueado por credenciales o hardware (ver abajo).
- **Última funcionalidad completada:** F5-08, carga de modelos GLB/glTF que cumplen el contrato (`LoadPhysicalModel` en `ProfilesScreen.Inspection.cs`), con respaldo procedural. Antes: manuales en imagen y CBZ (F5-07).
- **En desarrollo:** nada a medias.
- **Siguiente tarea recomendada:** F5-09. Añadir variantes y formatos pendientes al catálogo de `PhysicalFormats.cs`: long box de PS1, Big Box de PC, SteelBook y variantes regionales de GameCube, DS y Switch, más la asignación por región o edición usando `GameDetails.Region` y `GameEntry.Edition`. Solo se marcan como verificadas las medidas comprobadas con una fuente fiable. Después, el renderizador de PDF ([TECHNICAL_PENDING.md](TECHNICAL_PENDING.md)) y la fase 6 (Librero).
- **Decisiones pendientes del usuario:** ninguna.

## Pendientes de fase 2

Bloqueados (no pedir credenciales al usuario hasta que él lo indique):
- Catálogo poseído de Steam: requiere clave de API y SteamID. Catálogo poseído de Epic: sin vía autorizada documentada para enumerar la biblioteca.
- IGDB (Twitch Client ID/Secret), ScreenScraper, TheGamesDB, RAWG, MobyGames y RetroAchievements: requieren cuenta o clave.
- GOG, Xbox, Ubisoft, Battle.net, EA, Amazon e itch.io: el equipo no tiene instalaciones de prueba.
- Validación de compresión portátil en una unidad exFAT real.

Independientes, sin credenciales, pendientes de priorizar:
- Prioridad regional del arte fuera de Steam. Recompresión PNG sin pérdida conservando ICC y metadatos.

## Últimos resultados (2026-12-06, Claude Code, Windows local)

- `Test.ps1 -Desktop`: compilación sin avisos; 90/90 pruebas .NET; regresión de mando sin ventana y en escritorio (lanzamiento, emuladores, estadísticas, toda la Cuadrícula, inspección 3D desde XMB, Librero, Cuadrícula y ficha, y manual CBZ); Windows y WebView2 correctos.
- `Package.ps1`: `build/portable-b64ad9f7/ProjectLauncher.exe` verificado. El límite de la regresión del portable subió de 30 s a 120 s porque la regresión completa ya tarda unos 30 s; el límite solo sirve para detectar bloqueos.
- Prueba manual del usuario: lanzamiento real de Steam y Epic, suspensión y retorno, correctos. Pendiente: un emulador real y la instalación de un juego de Epic no instalado.
- Errores conocidos: ninguno abierto. Lección: nunca pedir a Windows que ejecute el EXE sintético de la regresión (muestra un diálogo modal que bloquea el portable); `GameLauncher` valida la cabecera PE antes de lanzar.

## Cambios sin confirmar

Ninguno tras el último commit. Comprobar con `git status`.

## Cómo retomar

1. `git status` y `git log --oneline -10`. Si hay cambios ajenos, verificarlos antes de confirmarlos en un commit separado.
2. `scripts/Build.ps1 -Restore` y `scripts/Test.ps1 -Desktop`. Al cerrar un incremento, `scripts/Package.ps1`.
3. Seguir la tabla de [PHASE_3.md](PHASE_3.md) en orden, salvo dependencias justificadas.
4. Toda interfaz nueva necesita textos en español e inglés, acceso desde Cuadrícula, Librero y XMB y su paso en la regresión de `src/ProjectLauncher/ProfilesScreen.Smoke.cs`.
5. Commits con `git -c user.name="Project Launcher" -c user.email="project-launcher@local.invalid" commit`.

## Archivos clave

- Núcleo: `src/ProjectLauncher.Core/` (`LauncherDatabase.cs` contiene las migraciones; `LibraryStore.cs`, la biblioteca; `GameLauncher.cs`, `GameSessions.cs`, `ProcessObserver.cs` y `EmulatorStore.cs` `GameCollections.cs`, `GridLayouts.cs`, `GridMedia.cs`, `GifDecoder.cs` `PhysicalFormats.cs` y `GameManual.cs`: lanzamiento, sesiones, emuladores, colecciones y diseño de Cuadrícula). Cuadrícula: `ProfilesScreen.Grid.cs`, `ProfilesScreen.Folders.cs`, `ProfilesScreen.Widgets.cs`, `ProfilesScreen.Inspection.cs`, `ProfilesScreen.Manual.cs`, `ProfilesScreen.Collections.cs` (también el editor de filtros reutilizable), `GridSurface.cs` y `GridTileButton.cs`.
- Lanzamiento en la interfaz: `src/ProjectLauncher/ProfilesScreen.Launch.cs`; la regresión usa `_sessionPoll` corto y sustituye `_startGame` para registrar enlaces y URI sin abrirlos. Tope de la regresión: 2400 fotogramas. Si la regresión termina con «Object was deleted while awaiting a callback» repetido y señal 11, es que se bloqueó hasta el tope: buscar un bucle (por ejemplo, de tamaño) y no el cierre. Con PowerShell 5.1 cualquier `GD.PushWarning` durante la regresión hace fallar `Test.ps1`: no emitir avisos para errores de validación previstos.
- Interfaz Godot: `src/ProjectLauncher/ProfilesScreen.*.cs` (clase parcial por pantalla); regresión en `ProfilesScreen.Smoke.cs`.
- Pruebas: `tests/ProjectLauncher.Tests/`.
