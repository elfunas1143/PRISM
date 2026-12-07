# Traspaso entre agentes

Estado vivo para retomar el trabajo sin el historial de la conversación. Actualizar tras cada bloque significativo. El detalle histórico está en [PROGRESS](PROGRESS.md), las decisiones en [DECISIONS](DECISIONS.md) y los bloqueos en [TECHNICAL_PENDING](TECHNICAL_PENDING.md).

Última actualización: 2026-12-06 · Claude Code

## Situación

- **Fase actual:** 3, lanzamiento y sesiones. Matriz en [PHASE_3.md](PHASE_3.md).
- **Fases 0 y 1:** completas y validadas, incluida la prueba física del mando.
- **Fase 2:** implementada salvo lo bloqueado por credenciales o hardware (ver abajo). Queda abierta solo por esos bloqueos y por proveedores adicionales opcionales.
- **Última funcionalidad completada:** F2-23, compresión portátil Brotli (commit `d3557cf`).
- **En desarrollo:** preparación de la fase 3.
- **Siguiente tarea recomendada:** F3-01, lanzamiento de EXE y accesos directos con registro técnico y error básico.

## Pendientes de fase 2

Bloqueados (no pedir credenciales al usuario hasta que él lo indique):
- Catálogo poseído de Steam: requiere clave de API y SteamID. Catálogo poseído de Epic: sin vía autorizada documentada para enumerar la biblioteca.
- IGDB (Twitch Client ID/Secret), ScreenScraper, TheGamesDB, RAWG, MobyGames y RetroAchievements: requieren cuenta o clave.
- GOG, Xbox, Ubisoft, Battle.net, EA, Amazon e itch.io: el equipo no tiene instalaciones de prueba.
- Validación de compresión portátil en una unidad exFAT real.

Independientes, sin credenciales, pendientes de priorizar:
- Prioridad regional del arte fuera de Steam. Recompresión PNG sin pérdida conservando ICC y metadatos.

## Últimos resultados (2026-12-06, Claude Code, Windows local)

- `Build.ps1 -Restore`: sin avisos ni errores.
- `Test.ps1 -Desktop`: 64/64 pruebas .NET; regresión de mando sin ventana y en escritorio; Forward+, Windows y WebView2 correctos.
- `Package.ps1`: `build/portable-f85d7db3/ProjectLauncher.exe` verificado. Migración de una copia del esquema 16 al 17 conservando filas, integridad y claves foráneas.
- Errores conocidos: ninguno abierto.

## Cambios sin confirmar

Ninguno tras el último commit. Comprobar con `git status`.

## Cómo retomar

1. `git status` y `git log --oneline -10`. Si hay cambios ajenos, verificarlos antes de confirmarlos en un commit separado.
2. `scripts/Build.ps1 -Restore` y `scripts/Test.ps1 -Desktop`. Al cerrar un incremento, `scripts/Package.ps1`.
3. Seguir la tabla de [PHASE_3.md](PHASE_3.md) en orden, salvo dependencias justificadas.
4. Toda interfaz nueva necesita textos en español e inglés, acceso desde Cuadrícula, Librero y XMB y su paso en la regresión de `src/ProjectLauncher/ProfilesScreen.Smoke.cs`.
5. Commits con `git -c user.name="Project Launcher" -c user.email="project-launcher@local.invalid" commit`.

## Archivos clave

- Núcleo: `src/ProjectLauncher.Core/` (`LauncherDatabase.cs` contiene las migraciones; `LibraryStore.cs`, la biblioteca).
- Interfaz Godot: `src/ProjectLauncher/ProfilesScreen.*.cs` (clase parcial por pantalla); regresión en `ProfilesScreen.Smoke.cs`.
- Pruebas: `tests/ProjectLauncher.Tests/`.
