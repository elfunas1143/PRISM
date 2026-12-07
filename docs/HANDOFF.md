# Traspaso entre agentes

Estado vivo para retomar el trabajo sin el historial de la conversación. Actualizar tras cada bloque significativo. El detalle histórico está en [PROGRESS](PROGRESS.md), las decisiones en [DECISIONS](DECISIONS.md) y los bloqueos en [TECHNICAL_PENDING](TECHNICAL_PENDING.md).

Última actualización: 2026-12-06 · Claude Code

## Situación

- **Fase actual:** 3, lanzamiento y sesiones. Matriz y estado por criterio en [PHASE_3.md](PHASE_3.md).
- **Fases 0 y 1:** completas y validadas, incluida la prueba física del mando.
- **Fase 2:** implementada salvo lo bloqueado por credenciales o hardware (ver abajo).
- **Última funcionalidad completada:** primer incremento de fase 3: Jugar en la ficha, EXE/LNK/cloud/Steam/Epic, sesiones observadas (esquema 18), registro técnico, suspensión del renderizado y retorno.
- **En desarrollo:** nada a medias.
- **Siguiente tarea recomendada:** F3-04 y F3-05, emuladores (tabla de emuladores por plataforma con uno predeterminado, plantilla de argumentos con la ROM sin pasar por shell, argumentos por juego, pantalla de configuración bilingüe accesible desde Perfiles locales y paso en la regresión). Después F3-09 (estadísticas).
- **Decisión pendiente del usuario:** F3-08, si Confirmar en Cuadrícula, Librero y XMB debe lanzar el juego directamente (los requisitos de XMB y Librero lo piden) y la ficha pasar a Opciones, o mantener la ficha con Jugar como primera acción.

## Pendientes de fase 2

Bloqueados (no pedir credenciales al usuario hasta que él lo indique):
- Catálogo poseído de Steam: requiere clave de API y SteamID. Catálogo poseído de Epic: sin vía autorizada documentada para enumerar la biblioteca.
- IGDB (Twitch Client ID/Secret), ScreenScraper, TheGamesDB, RAWG, MobyGames y RetroAchievements: requieren cuenta o clave.
- GOG, Xbox, Ubisoft, Battle.net, EA, Amazon e itch.io: el equipo no tiene instalaciones de prueba.
- Validación de compresión portátil en una unidad exFAT real.

Independientes, sin credenciales, pendientes de priorizar:
- Prioridad regional del arte fuera de Steam. Recompresión PNG sin pérdida conservando ICC y metadatos.

## Últimos resultados (2026-12-06, Claude Code, Windows local)

- `Test.ps1 -Desktop`: compilación sin avisos; 72/72 pruebas .NET; regresión de mando sin ventana y en escritorio (incluye lanzamiento real desde XMB); Windows y WebView2 correctos.
- `Package.ps1`: `build/portable-83afd2d9/ProjectLauncher.exe` verificado. Migración de una copia del esquema 17 al 18 sin pérdida.
- Prueba manual pendiente: lanzar juegos reales de Steam y Epic y observar la suspensión del renderizado. Ver [TECHNICAL_PENDING](TECHNICAL_PENDING.md).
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

- Núcleo: `src/ProjectLauncher.Core/` (`LauncherDatabase.cs` contiene las migraciones; `LibraryStore.cs`, la biblioteca; `GameLauncher.cs`, `GameSessions.cs` y `ProcessObserver.cs`, el lanzamiento y las sesiones).
- Lanzamiento en la interfaz: `src/ProjectLauncher/ProfilesScreen.Launch.cs`; la regresión usa `_sessionPoll` corto para no agotar sus 1200 fotogramas.
- Interfaz Godot: `src/ProjectLauncher/ProfilesScreen.*.cs` (clase parcial por pantalla); regresión en `ProfilesScreen.Smoke.cs`.
- Pruebas: `tests/ProjectLauncher.Tests/`.
