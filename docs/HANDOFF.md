# Traspaso entre agentes

Estado vivo para retomar el trabajo sin el historial de la conversación. Actualizar tras cada bloque significativo. El detalle histórico está en [PROGRESS](PROGRESS.md), las decisiones en [DECISIONS](DECISIONS.md) y los bloqueos en [TECHNICAL_PENDING](TECHNICAL_PENDING.md).

Última actualización: 2026-12-06 · Claude Code (cierre de sesión ordenado para continuar con Codex)

## Situación

- **Fase actual:** 5 ([PHASE_5.md](PHASE_5.md)), casi terminada. Fases 0 a 4 implementadas.
- **Completado y verificado:**
  - Fases 0 y 1, incluida la prueba física del mando.
  - Fase 2, salvo lo bloqueado (ver abajo).
  - Fase 3, salvo F3-10.
  - Fase 4 completa (F4-01 a F4-08).
  - F5-01 a F5-06: contrato de modelos, catálogo de formatos, asignación corregible, visor 3D compartido, multidisco, folleto digital y caja virtual.
  - F5-08: cargador de modelos GLB/glTF.
  - El usuario probó el visor en su pantalla y funciona.
- **Parcial:**
  - F5-07: manuales en imagen y CBZ funcionan. Falta PDF, zoom, pantalla completa, rueda y teclado completos, y recordar la última página.
  - F5-08: el cargador está hecho; faltan modelos artísticos con PBR y licencia compatible, y usar las animaciones incluidas en el archivo.
- **Pendiente:** F5-09, variantes regionales y de edición, medidas personalizadas y procedencia de las medidas. Está desbloqueado por la decisión del usuario.
- **Bloqueado:** F3-10 (RetroAchievements, requiere credenciales) y los puntos de fase 2 de abajo.
- **En desarrollo:** nada a medias. No hay código sin confirmar.
- **Decisiones pendientes del usuario:** ninguna.

## Decisiones del usuario del 2026-12-06

Están registradas en [DECISIONS.md](DECISIONS.md) y resumidas en `AGENTS.md`:
1. Confirmar lanza el juego directamente en las tres interfaces.
2. Medidas físicas:
   - Clasificación verificada, aproximada o personalizada, con su fuente; nunca se marca como verificada una aproximada.
   - Variantes regionales y de edición cuando el formato es físicamente distinto.
   - Medidas personalizadas del usuario.
   - Modelo base compartido por formato equivalente.
   - No bloquear el desarrollo por falta de mediciones.
3. PDF con `Windows.Data.Pdf` en un motor sustituible por PDFium:
   - Sin conexión, integrado y compatible con Windows 10 y 11, Godot, las pruebas y el portable.
   - Mando, teclado, ratón, zoom, pantalla completa y recordar la última página.
   - Si no es viable, PDFium, documentando el motivo y la licencia.

## Siguiente tarea exacta para Codex: lector de PDF (F5-07)

1. **Interfaz del motor.** Crear en `src/ProjectLauncher.Core/` una interfaz de motor de documentos paginados: `IManualRenderer` con `CanOpen(extension)` y `Open(Stream)`, que devuelve el número de páginas y `RenderPage(index, maxSide)` con PNG en un `PresentationImage`. `GameManual.Open` (hoy en `GameManual.cs` devuelve `Supported = false` para `.pdf`) delega en el motor registrado para PDF y sigue resolviendo imagen y CBZ como ahora. El núcleo sigue en `net10.0`, sin dependencias de Windows.
2. **Proyecto Windows.**
   - Crear `src/ProjectLauncher.Pdf.Windows/` con TFM `net10.0-windows10.0.17763.0` (Windows 10 1809 o posterior).
   - Implementación con `Windows.Data.Pdf.PdfDocument.LoadFromStreamAsync(stream.AsRandomAccessStream())` y `page.RenderToStreamAsync(InMemoryRandomAccessStream, new PdfPageRenderOptions { DestinationWidth = ... })`, codificando en PNG.
   - El PDF puede ser un objeto comprimido que no admite búsqueda: copiarlo antes a memoria o a un temporal, como hace ya `GameManual` con los CBZ.
3. **Compilación.**
   - Cambiar `src/ProjectLauncher/ProjectLauncher.csproj` y `tests/ProjectLauncher.Tests/ProjectLauncher.Tests.csproj` al mismo TFM Windows para poder referenciar el proyecto.
   - Regenerar los `packages.lock.json` con `scripts/Build.ps1 -Restore`.
   - Comprobar `scripts/Test.ps1 -Desktop` y `scripts/Package.ps1`. El portable debe arrancar y pasar su regresión, que tarda unos 30 s.
   - Si Godot no exporta o el portable falla con el TFM Windows, pasar a PDFium y documentarlo en DECISIONS y DEPENDENCIES.
4. **Lector** (`src/ProjectLauncher/ProfilesScreen.Manual.cs`, `ShowManual`):
   - Zoom con gatillos, +/- y rueda, desplazamiento de la página ampliada y pantalla completa.
   - Teclado: flechas además de Re Pág y Av Pág.
   - Ratón: los botones ya funcionan; añadir la rueda.
   - Guardar la última página por perfil y juego con una migración 25, tabla `manual_positions(profile_id, game_id, page)`. Añadirla a `LauncherBackups.Reset` y a los DROP de las pruebas de esquema antiguo, en `MetadataTests` y `SettingsAndBackupTests`, antes de `game_physical_formats`.
5. **Pruebas.**
   - xUnit: un PDF mínimo de 2 páginas generado en la prueba. `%PDF-1.4` con dos objetos `/Page` vacíos es suficiente, y `Windows.Data.Pdf` lo abre.
   - Regresión de mando en `ProfilesScreen.Smoke.cs`, dentro de `CheckInspection`, que ya prueba un CBZ con «Leer manual»: abrir un PDF, pasar página, hacer zoom y volver a abrir en la última página.

## Después: F5-09, formatos y medidas

1. **Procedencia de las medidas.** En `src/ProjectLauncher.Core/PhysicalFormats.cs`, sustituir `bool Verified` por un enum `DimensionSource { Verified, Approximate, Custom }` más un texto de fuente (URL o nota). La interfaz (`FormatSummary` en `ProfilesScreen.Inspection.cs`) ya muestra «medidas aproximadas»; añadir «personalizadas». Actualizar `PhysicalFormatTests`.
2. **Medidas personalizadas por juego.** Migración `game_physical_dimensions(game_id PK → games ON DELETE CASCADE, width, height, depth)` en mm con CHECK de rango, por ejemplo de 10 a 600. Añadirla a `Reset` y a los DROP de las pruebas antiguas. `PhysicalFormats.Assign` devuelve las medidas efectivas. En el diálogo **Formato físico** del visor, añadir ancho, alto y grosor con teclado virtual (`TextEntry.KeyboardButton`) y la opción de restablecer. El modelo GLB valida contra las medidas efectivas.
3. **Formatos nuevos, aproximados, con fuente:** `ps1-longbox` (NTSC-U temprano), `pc-bigbox` (sobre todo con medidas personalizadas), `steelbook` y `pc-dvd` (equivale a `dvd-case`, que debe reutilizarse en lugar de duplicarlo).
4. **Asignación por región y edición** con `GameDetails.Region` y `GameEntry.Edition`. Solo cuando haya evidencia de un formato físico distinto, por ejemplo la long box de PS1 en NTSC-U o «SteelBook» en la edición. Si no la hay, se conserva el modelo compartido.
5. **Medidas de referencia en [PHASE_5.md](PHASE_5.md):**
   - Blu-ray 171,5 × 135 × 13 según Wikipedia. Hoy `bluray-game` usa 135 × 170 × 11 aproximado; corregir con fuente.
   - PS3 133 × 167 × 14 según un proveedor.
   - Cartucho de N64 de unos 117 × 89 × 20.

## Orden recomendado

1. F5-07 PDF y mejoras del lector.
2. F5-09.
3. Cerrar la fase 5 en PHASE_5, PROGRESS y HANDOFF.
4. Fase 6, Librero ([ROADMAP.md](ROADMAP.md), [INTERFACE_SHELF.md](INTERFACE_SHELF.md)): dimensiones reales por formato con `PhysicalFormats`, apertura de cajas y lanzamiento desde el disco (reutilizar el visor), cámara, personalización e iluminación.
5. Fase 7, XMB.

## Pendientes de fase 2

Bloqueados (no pedir credenciales al usuario hasta que él lo indique):
- Catálogo poseído de Steam: requiere clave de API y SteamID. Catálogo poseído de Epic: sin vía autorizada documentada para enumerar la biblioteca.
- IGDB (Twitch Client ID/Secret), ScreenScraper, TheGamesDB, RAWG, MobyGames y RetroAchievements: requieren cuenta o clave.
- GOG, Xbox, Ubisoft, Battle.net, EA, Amazon e itch.io: el equipo no tiene instalaciones de prueba.
- Validación de compresión portátil en una unidad exFAT real.

Independientes, sin credenciales, pendientes de priorizar:
- Prioridad regional del arte fuera de Steam. Recompresión PNG sin pérdida conservando ICC y metadatos.

## Últimos resultados (2026-12-06, Claude Code, Windows local)

Ver la entrada de cierre en [PROGRESS.md](PROGRESS.md).
- `Test.ps1 -Desktop`: compilación sin avisos; 90/90 pruebas .NET. Regresión de mando sin ventana y en escritorio, que cubre:
  - Lanzamiento, emuladores y estadísticas.
  - Toda la Cuadrícula.
  - Inspección 3D desde XMB, Librero, Cuadrícula y ficha.
  - Manual CBZ y GLB.
  - Windows y WebView2 correctos.
- `Package.ps1`: `build/portable-b64ad9f7/ProjectLauncher.exe` verificado. La regresión del portable tarda unos 30 s; su límite es de 120 s.
- Pruebas manuales del usuario: lanzamiento real de Steam y Epic, suspensión y retorno, e inspección 3D en su pantalla, todas correctas. Pendiente: un emulador real y la instalación de un juego de Epic no instalado.
- Errores conocidos: ninguno abierto.
- Lecciones:
  - Nunca pedir a Windows que ejecute el EXE sintético de la regresión: muestra un diálogo modal que bloquea el portable. `GameLauncher` valida la cabecera PE antes de lanzar.
  - `Package.ps1` no tiene BOM, así que PowerShell 5.1 muestra los acentos de sus mensajes mal codificados. Es cosmético.

## Cambios sin confirmar

Ninguno tras el commit de cierre. Comprobar con `git status`.

## Cómo retomar

1. `git status` y `git log --oneline -10`. Si hay cambios ajenos, verificarlos antes de confirmarlos en un commit separado.
2. `scripts/Build.ps1 -Restore` y `scripts/Test.ps1 -Desktop`. Al cerrar un incremento, `scripts/Package.ps1`.
3. Seguir el orden recomendado de arriba.
4. Toda interfaz nueva necesita textos en español e inglés, acceso desde Cuadrícula, Librero y XMB y su paso en la regresión de `src/ProjectLauncher/ProfilesScreen.Smoke.cs`.
5. Commits con `git -c user.name="Project Launcher" -c user.email="project-launcher@local.invalid" commit`.

## Archivos clave

- Núcleo, en `src/ProjectLauncher.Core/`:
  - `LauncherDatabase.cs`: migraciones (esquema 24).
  - `LauncherBackups.cs`: Reset y respaldos.
  - `LibraryStore.cs`: biblioteca.
  - `ResourceStore.cs`: recursos y `OpenManual`.
  - `GameManual.cs`: páginas de manuales.
  - `PhysicalFormats.cs`: catálogo, propuesta y elección de formato.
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
