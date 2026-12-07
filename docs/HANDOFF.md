# Traspaso entre agentes

Estado vivo para retomar el trabajo sin el historial de la conversación. Actualizar tras cada bloque significativo. El detalle histórico está en [PROGRESS](PROGRESS.md), las decisiones en [DECISIONS](DECISIONS.md) y los bloqueos en [TECHNICAL_PENDING](TECHNICAL_PENDING.md).

Última actualización: 2026-12-07 · Claude Code. **Fase 5 cerrada.** Por indicación del usuario, la sesión se detuvo al terminar la fase 5; la fase 6 no se ha empezado.

## Situación

- **Fase actual:** 5 cerrada ([PHASE_5.md](PHASE_5.md)). Siguiente: fase 6, Librero.
- **Completado y verificado:**
  - Fases 0 y 1, incluida la prueba física del mando.
  - Fase 2, salvo lo bloqueado (ver abajo).
  - Fase 3, salvo F3-10.
  - Fase 4 completa.
  - Fase 5 completa: F5-01 a F5-09.
- **Última tarea completada:** F5-09 (variantes, procedencia de medidas y medidas personalizadas) y las animaciones y el PBR de los GLB de F5-08.
- **En desarrollo:** nada.
- **Bloqueado:** F3-10 (RetroAchievements, requiere credenciales) y los puntos de fase 2 de abajo.
- **Decisiones pendientes del usuario:** ninguna.
- **Errores conocidos:** ninguno abierto.

## Siguiente tarea exacta: fase 6, Librero

1. Crear `docs/PHASE_6.md` desglosando [INTERFACE_SHELF.md](INTERFACE_SHELF.md):
   - F6-01 y F6-02 ya están hechos (adelantados en F1-13).
   - Pendientes:
     - Dimensiones reales por formato en las fichas del estante con `PhysicalFormats.Assign`, incluidas las medidas personalizadas. La altura común del estante debe bastar para el formato más alto admitido (hoy, la Big Box de PC con 225 mm).
     - Juegos físicos que se lanzan solo abriendo la caja y eligiendo el disco o cartucho (reutilizar el visor de `ProfilesScreen.Inspection.cs`). Los digitales usan el folleto.
     - Colecciones manuales y automáticas como estantes.
     - Orden manual y automático, y presets de zoom.
     - Cámara limitada a la habitación, con paredes y suelo en los extremos.
     - Nombre del estante grabado en la madera y panel flotante de información.
     - Personalización de color, material y textura del mueble, las paredes y el suelo.
     - Iluminación personalizable con ciclo de día y noche.
     - Base decorativa como lienzo de stickers, imágenes, GIF y widgets.
     - Carga solo de los recursos próximos.
2. Revisar si «Confirmar lanza directamente» (decisión del 2026-12-06) choca con «los juegos físicos se lanzan solo abriendo la caja» en el Librero. Si choca, consultar al usuario antes de implementar.
3. Después, fase 7, XMB ([INTERFACE_XMB.md](INTERFACE_XMB.md)).

## Últimos resultados (2026-12-07, Claude Code, Windows local)

- `Build.ps1 -Restore`: sin avisos.
- `Test.ps1 -Desktop`: 93/93 pruebas .NET. Regresión de mando sin ventana y en escritorio, Windows y WebView2 correctos.
- `Package.ps1`: `build/portable-3bca9232/ProjectLauncher.exe` verificado.
- Esquema 26.
- Detalle en la última entrada de [PROGRESS.md](PROGRESS.md).
- Pruebas manuales del usuario pendientes: un emulador real, instalar un juego de Epic no instalado y el PDF en Windows 10 1809.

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

Ninguno al cierre de la fase 5. Revisar `git status` al empezar.

## Cómo retomar

1. `git status` y `git log --oneline -10`. Si hay cambios ajenos, verificarlos antes de confirmarlos en un commit separado.
2. `scripts/Build.ps1 -Restore` y `scripts/Test.ps1 -Desktop`. Al cerrar un incremento, `scripts/Package.ps1`.
3. Seguir la siguiente tarea exacta de arriba.
4. Toda interfaz nueva necesita textos en español e inglés, acceso desde Cuadrícula, Librero y XMB y su paso en la regresión de `src/ProjectLauncher/ProfilesScreen.Smoke.cs`.
5. Commits con `git -c user.name="Project Launcher" -c user.email="project-launcher@local.invalid" commit`.

## Archivos clave

- Núcleo, en `src/ProjectLauncher.Core/`:
  - `LauncherDatabase.cs`: migraciones (esquema 26).
  - `LauncherBackups.cs`: Reset y respaldos.
  - `LibraryStore.cs`: biblioteca.
  - `ResourceStore.cs`: recursos y `OpenManual`.
  - `GameManual.cs`: páginas de manuales.
  - `PhysicalFormats.cs`: catálogo con clasificación y fuente de las medidas, propuesta por plataforma, región y edición, elección de formato y medidas personalizadas.
  - `GameLauncher.cs`, `GameSessions.cs`, `ProcessObserver.cs` y `EmulatorStore.cs`: lanzamiento y sesiones.
  - `GameCollections.cs`, `GridLayouts.cs`, `GridMedia.cs` y `GifDecoder.cs`: Cuadrícula.
- Inspección y manuales: `src/ProjectLauncher/ProfilesScreen.Inspection.cs` (visor, modelos procedurales, `LoadPhysicalModel` y validación GLB) y `ProfilesScreen.Manual.cs` (lector). La acción `launcher_inspect` está en `LauncherInput.cs` y `_inspect` se asigna en Grid, Shelf y Xmb.
- Cuadrícula: `ProfilesScreen.Grid.cs`, `ProfilesScreen.Folders.cs`, `ProfilesScreen.Widgets.cs`, `ProfilesScreen.Collections.cs`, `GridSurface.cs` y `GridTileButton.cs`.
- Lanzamiento en la interfaz: `ProfilesScreen.Launch.cs`.
- Regresión: `ProfilesScreen.Smoke.cs`.
  - Tope: 2400 fotogramas.
  - Si termina con «Object was deleted while awaiting a callback» repetido y señal 11, se bloqueó hasta el tope: buscar un bucle (por ejemplo, de tamaño) y no el cierre.
  - Con PowerShell 5.1 cualquier `GD.PushWarning` hace fallar `Test.ps1`. Los rechazos previstos se registran con `GD.Print`.
  - Los diálogos se liberan al ocultarse: comprobar con `!IsInstanceValid(x) || !x.Visible`.
  - `ProfilesScreen` es un `CenterContainer`: los paneles a pantalla completa fijan `CustomMinimumSize` en `RefreshFormSize`.
- Pruebas: `tests/ProjectLauncher.Tests/`. Las de formatos están en `PhysicalFormatTests.cs` y las de manuales, en `ResourceStoreTests.cs`.
