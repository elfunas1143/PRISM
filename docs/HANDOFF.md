# Traspaso entre agentes

Estado vivo para retomar el trabajo sin el historial de la conversación. Actualizar tras cada bloque significativo. El detalle histórico está en [PROGRESS](PROGRESS.md), las decisiones en [DECISIONS](DECISIONS.md) y los bloqueos en [TECHNICAL_PENDING](TECHNICAL_PENDING.md).

Última actualización: 2026-12-10 · Claude Code. **Etapa de rediseño visual: R0–R4 cerradas y aprobadas; R5 a R18 implementadas y pendientes de la revisión del usuario (R18, pruebas finales, terminada el 2026-12-10).** Con «Continúa con la siguiente fase» se avanza según el protocolo de [REDESIGN_MASTER](redesign/REDESIGN_MASTER.md), sección 2 ter; ya no quedan fases por implementar. Las fases originales 0–12 están cerradas (ver más abajo su estado final).

## Situación (rediseño)

- **Etapa:** rediseño visual, experiencia y optimización, fases R0–R18. Documentación en [redesign/](redesign/): empezar por [REDESIGN_MASTER](redesign/REDESIGN_MASTER.md), [REDESIGN_ROADMAP](redesign/REDESIGN_ROADMAP.md), [R1](redesign/R1.md) y [R2](redesign/R2.md).
- **Última tarea completada: R4** (objetos físicos e inspección 3D), detalle en [R4.md](redesign/R4.md).
  - Modelos: `PhysicalLooks.cs`, `ProfilesScreen.PhysicalParts.cs`, `ProfilesScreen.PhysicalModel.cs` (cajas huecas, jewel, cartón, discos, UMD, cartuchos, manual, portada provisional).
  - Inspección (`ProfilesScreen.Inspection.cs`): pantalla completa sobre la interfaz desenfocada, luz de estudio, suelo con reflejo (sonda solo para el suelo, capa 2) y sombra, panel plegable, indicaciones propias (`_inspectionHints` en `CurrentHints`), cierre secuenciado, manual extraíble, giro del objeto extraído.
  - Lector a doble página con paso animado (`ProfilesScreen.Manual.cs`). Librero con colores por consola.
  - Capturas: `scripts/PhysicalGallery.ps1` (modo `--physical-gallery`, carpeta desechable `build/physical-gallery-*`; necesita el arte de `GridGallery.ps1`) → `docs/redesign/screenshots/R4/` (20).
  - `Test.ps1 -Desktop` correcto (242/242 .NET, regresión sin ventana y en ventana real, Windows, WebView2). Portable `build/portable-0052abc7/ProjectLauncher.exe`.
  - La lista original de las 20 capturas se perdió con la conversación; se reconstruyó (D-R4-01). Pendientes P-R4-01 a P-R4-04.
- **R4.1** (revisión pedida por el usuario tras ver R4), detalle en [R4.1.md](redesign/R4.1.md): referencias reales de Commons, modelos fieles (hoja abatible multidisco con `PhysicalModel.Leaves`, `MediaLift` para cajas de cartón, bolsillos, UMD y cartuchos con `Prism`), materiales recalibrados, SSAO, botones e información de la inspección con estilo definitivo, región en el Librero (`PhysicalAssignment.Region`). Capturas: `scripts/PhysicalGallery.ps1` → `docs/redesign/screenshots/R4.1/` (66). `Test.ps1 -Desktop` correcto (242/242 .NET, regresión sin ventana y en ventana real, Windows, WebView2). Portable `build/portable-9000da47/ProjectLauncher.exe`.
- **R4.2 · PlayStation 1** (2026-12-09), detalle en [R4.2-PS1.md](redesign/R4.2-PS1.md): se retira el jewel PAL (migración 36 y `PhysicalFormats.Current`), long box de cartón con la jewel dentro, disco universal (`OpticalDisc`, reverso negro en PS1), manuales universales cuadrado/rectangular (`ManualSpec`), arte recortado sin deformar y **extracción universal** (la caja sale por la izquierda y el objeto queda en el centro, `InspectionHeld`). Capturas: `scripts/PhysicalGallery.ps1 -Set ps1` → `docs/redesign/screenshots/R4.2-PS1/`.
- **Última fase implementada: R5** · Librero 3D y habitación ([R5.md](redesign/R5.md), sección 12; resultados en REDESIGN_PROGRESS).
  - Habitación: `ProfilesScreen.ShelfRoom.cs`.
  - Presets: `ShelfRoomPresets.cs`.
  - Cámara, caja flotante, cartela y fundido: `ProfilesScreen.Shelf.cs`.
  - Migración 38: pósteres y `shelf_logos`.
  - Capturas: `scripts/PhysicalGallery.ps1 -Set shelf`.
  - Pendientes P-R5-01 a P-R5-04. Portable `build/portable-59af8024/ProjectLauncher.exe`.
- **Última fase implementada: R6** · XMB de PlayStation 3 ([R6.md](redesign/R6.md), sección 12; resultados en REDESIGN_PROGRESS; licencias en [LICENSING.md](redesign/LICENSING.md)).
  - Navegación, presentación y lanzamiento: `ProfilesScreen.Xmb.cs`.
  - Menú lateral (Triángulo) y diálogos: `ProfilesScreen.XmbOptions.cs`.
  - Tipografía, sonidos, shader de ondas y logotipos en blanco: `XmbKit.cs`.
  - Núcleo: `PlatformLogos.cs`, `XmbSounds.cs` y temas en `XmbStore.cs`.
  - Capturas: `scripts/PhysicalGallery.ps1 -Set xmb`.
  - Pendientes P-R6-01 a P-R6-05. El usuario debe aportar los sonidos originales (P-R6-01). Portable `build/portable-1bd26a3d/ProjectLauncher.exe`.
- **Última fase implementada: R7** · administrador de recursos y variantes físicas ([R7.md](redesign/R7.md), sección 12, con la evaluación de proveedores).
  - Ventana: `ProfilesScreen.ResourceManager.cs` (desde «Imágenes y modelo 3D» en las opciones del juego).
  - Núcleo: `ArtworkProviders.cs` (proveedores, ajustes, claves DPAPI en `credentials/providers.dat`, catálogo de pestañas), `ResourceStore.ImportAt` (una ranura por disco), `ShelfStore.SetDisplayPlatform` (estante de presentación).
  - Migraciones 39 (`artwork_providers`, `game_display_platforms`) y 40 (`game_artwork_locks`, procedencia en `game_media`).
  - Pruebas: `ResourceManagerTests`, `CheckResourceManagerR7` en la regresión, `scripts/ProvidersLive.ps1` (servicios reales). Capturas: `scripts/PhysicalGallery.ps1 -Set resources`.
  - **Revisión del usuario (2026-12-10):** vista a pantalla completa con el aspecto de su referencia, pestaña Conjuntos, bloqueo por juego y procedencia (migración 40, D-R7-08), LaunchBox desde su base descargada (`LaunchBoxArtwork.cs`, D-R7-06), Bing Imágenes por excepción del usuario (D-R7-07, también en AGENTS.md), Google bloqueado, The Cover Project descartado por el usuario. Proveedores y claves en Menú universal › Ajustes › Recursos gráficos › Proveedores de imágenes. La ventana a pantalla completa usa `OpenFullScreenWindow` y `_windowBack` (Atrás propio) en `ProfilesScreen.PreferenceDialogs.cs`.
  - Pendientes P-R7-01 a P-R7-08: SteamGridDB y Discogs sin probar con clave, ScreenScraper bloqueado, Bing depende de su página, la dirección de página de LaunchBox sin verificar, conjuntos reales sin aplicar en pruebas. Portable `build/portable-e2105f01/ProjectLauncher.exe`.
- **Última fase implementada: R8** · biblioteca musical ([R8.md](redesign/R8.md), sección 12).
  - Código: `ProfilesScreen.MusicLibrary.cs` (biblioteca, barra, reproductor completo), `ProfilesScreen.Toasts.cs` (aviso mínimo), `CoverPalette.cs` (colores de la portada); `ProfilesScreen.Music.cs` conserva diálogos, cola y menú rápido. Estilo `StyleScope.Music`. Migración 41 (imagen de playlist, origen de YouTube por canción).
  - Pruebas: MusicTests, YouTubeMusicTests, `CheckMusic` y `CheckYouTubeMusic` en la regresión, `scripts/YouTubeLive.ps1`. Capturas: `scripts/PhysicalGallery.ps1 -Set music`.
  - Pendientes P-R8-01 a P-R8-04 (el tráiler de la XMB falla en `YouTubeLive.ps1`, ajeno a R8). Portable `build/portable-63bda531/ProjectLauncher.exe`.
- **Última fase implementada: R9** · vinilos y tornamesa ([R9.md](redesign/R9.md), sección 12).
  - Código: `ProfilesScreen.ShelfTurntables.cs` (tres modelos), `ProfilesScreen.ShelfRecords.cs` (funda flotante, colocación y retirada, brazo y aguja), `ProfilesScreen.Vinyl.cs` (colores de la portada, vistas de la inspección), panel de canciones en `ProfilesScreen.Shelf.cs`. Preferencia `MusicPreferences.Turntable`.
  - Pruebas: `CheckShelfRecords` (incluye la latencia), MusicTests. Capturas: `scripts/PhysicalGallery.ps1 -Set records`. La prueba con mando usa `--quit-after 12000` (D-R9-04).
  - Pendientes P-R9-01 a P-R9-03. Portable `build/portable-cfa37d60/ProjectLauncher.exe`.
- **Última fase implementada: R10** · música y visualizadores de la XMB ([R10.md](redesign/R10.md), sección 12).
  - Código: `ProfilesScreen.Xmb.cs` (categoría «Música» con carpetas y niveles, reproductor de PS3 `XmbMusicPlayer`), `ProfilesScreen.XmbMusic.cs` (claves de carpeta y shader con ocho visualizadores). `MusicVisualizer` suma `Swirl` y `Magnetosphere`.
  - Pruebas: `CheckXmbMusic` en la regresión, MusicTests. Capturas: `scripts/PhysicalGallery.ps1 -Set xmbmusic`. `Test.ps1` no tiene `-NoDotnet`: para la prueba con mando sola, `-Filter` con una clase pequeña.
  - Pendientes P-R10-01 a P-R10-03. Portable `build/portable-5afb20bc/ProjectLauncher.exe`.
- **Última fase implementada: R11** · televisor y tráilers ([R11.md](redesign/R11.md), sección 12).
  - Código: `ProfilesScreen.ShelfTelevision.cs` (cinco modelos, mueble, shader con encendido por tipo y efectos, diálogo), `ProfilesScreen.Videos.cs` (`VideoSurface.Background`, controles que se ocultan, se queda al terminar, selector con miniaturas), cámara y panel en `ProfilesScreen.Shelf.cs`, fondo en `ProfilesScreen.Xmb.cs`. Núcleo: `TelevisionStyle.CrtWide`, `TelevisionStyles`, `VideoPreferences` (Vignette, Sharpness, Reflection, Stand). `UniversalRow.Picture`. `SyntheticVideo.WriteAvi(paint:)`.
  - Pruebas: `CheckVideos`, VideoTests, `scripts/YouTubeLive.ps1` (vídeo real). Capturas: `scripts/PhysicalGallery.ps1 -Set tv`.
  - Pendientes P-R11-01 y P-R11-02. Portable `build/portable-e13dcfac/ProjectLauncher.exe`.
- **Última fase implementada: R12** · configuración y opciones ([R12.md](redesign/R12.md), sección 12, con el inventario de ajustes).
  - Código: `ProfilesScreen.Settings.cs` (pantalla de Ajustes, categorías y opciones, regreso con `_settingsReturn` y `_settingsExit`, `ShowGraphicsQuick`), `UniversalRow.Value`, menú en `ProfilesScreen.UniversalMenu.cs` (sin las páginas settings, users, startup, resources y system; `ReturnToLauncher` vuelve antes a Ajustes), F1 en `ProfilesScreen.cs`, limpieza en `BeginInterface`. Apariencia y Recursos desactivados como ventanas universales.
  - Pruebas: `CheckSettingsR12` en la regresión con mando; `MenuTo("UniversalUser", categoría, opción)` entra en Ajustes. Capturas: `scripts/PhysicalGallery.ps1 -Set settings`.
  - Pendientes P-R12-01 a P-R12-03 y P-R3-05 (a R18). Portable `build/portable-aa60d340/ProjectLauncher.exe`.
- **Última fase implementada: R13** · buscador, teclado virtual y gestión de biblioteca ([R13.md](redesign/R13.md), sección 12).
  - Código: `ProfilesScreen.Search.cs` (buscador global, `ShowInterfaceAt`, `AppIconTexture`), `ProfilesScreen.Keyboard.cs` + `TextEntry.cs` (teclado universal; `TextEntry.Host`, `OpenOnFocus`, `SetSuggestions`), `ProfilesScreen.Library.cs` (`ShowLibraryScreen`, `LibraryState`), `ProfilesScreen.Metadata.cs` + `ProfilesScreen.Details.cs` (ficha con pestañas y caja 3D; `_detailsSelectTab`). Núcleo: `LibraryBrowsing.cs` (`SearchText`, `LibraryQuery`, `LibraryBrowsing`), `AppIcons.cs`.
  - Pruebas: `LibraryBrowsingTests`; en la regresión, `SmokeScreen`, `Reveal`, `LibraryRows` y `CheckGlobalSearchR13`. Capturas: `scripts/PhysicalGallery.ps1 -Set library`.
  - Pendientes P-R13-01 a P-R13-04. Portable `build/portable-1469c04b/ProjectLauncher.exe`.
- **Última fase implementada: R14** · descargas, almacenamiento y estadísticas ([R14.md](redesign/R14.md), sección 12).
  - Código: `ProfilesScreen.Downloads.cs` (tarjetas, `DownloadCards`, `_downloadActivity`), `ShowStorage` en `ProfilesScreen.Resources.cs`, `ProfilesScreen.Statistics.cs`, `UniversalChart.cs`; YouTube informa en `ProfilesScreen.YouTube.cs` y `ProfilesScreen.Videos.cs`. Núcleo: `DownloadProgress.cs` (`TransferMeter`, `DownloadActivity`), `ResourceDownloads` (`Active`, `BytesPerSecond`, `Remaining`, `Completed`), `ResourceStore.UsageByKind`/`Largest`, `GameSessions.ByMonth`.
  - Pruebas: `DownloadsStorageStatisticsTests`; `ResourceQueueLiveTests` con `scripts/ProvidersLive.ps1 -Filter ResourceQueueLiveTests`; en la regresión, `CheckDownloadsStorageR14`. Capturas: `scripts/PhysicalGallery.ps1 -Set downloads`.
  - Pendientes P-R14-01 a P-R14-04. Portable `build/portable-40fc6628/ProjectLauncher.exe`.
- **Última fase implementada: R15** · perfiles, asistente y tutoriales ([R15.md](redesign/R15.md), sección 12).
  - Código: `ProfilesScreen.ProfileSelector.cs` (selector, `ProfileCard`), `ProfilesScreen.Avatars.cs` (`AvatarPresets`, `AvatarTexture`, `ShowAvatarPicker`), `ProfilesScreen.Wizard.cs` (`ShowEditor` por pasos, `_wizardShowPage`), `InterfaceSketch.cs`, `ProfilesScreen.Tutorial.cs` (`StartTutorial`, `TutorialInput` desde `_Input`, `UpdateTutorial` desde `_Process`, `_tutorialRequest`); filas «Tutorial de …» en Ajustes › Interfaces. Núcleo: `ProfileAvatar`, `ProfileStore.GetAvatar`/`SetAvatar`, migración nueva de `profiles`.
  - Pruebas: `ProfileStoreTests`; en la regresión, `CheckWizardR15`, `FinishTutorial`, `Reveal` también para `WizardPage`. Capturas: `scripts/PhysicalGallery.ps1 -Set profiles`.
  - Pendientes P-R15-01 a P-R15-04. Portable `build/portable-d87d62f5/ProjectLauncher.exe`.
- **Última fase implementada: R17** · calidad gráfica y optimización ([R17.md](redesign/R17.md), sección 12, con las mediciones).
  - Código: `ProfilesScreen.Graphics.cs` (`InitializeGraphics`, `ApplyGraphics`, `ApplyGraphicsTo` vía `SceneTree.NodeAdded`, `WantShadow`/`WantOcclusion` para el Librero, `CurrentGraphics` estático), Librero `Art`/`AttachArt` asíncronos, filas `Graphics*` y `StorageCacheLimit` en Ajustes, `GraphicsQuality` en los ajustes rápidos. Núcleo: `GraphicsSettings.cs` (`GraphicsPreferences`, tabla `graphics_preferences`), `PresentationCache.Trim`.
  - Pruebas: `GraphicsSettingsTests`; en la regresión, `CheckGraphicsR17`. Medición: `scripts/Benchmark.ps1 -Quality High|Low|…` (informes `build/benchmark-<juegos>-<calidad>.json`; línea base en `build/r17-baseline/`). Capturas: `scripts/PhysicalGallery.ps1 -Set graphics`.
  - Pendientes P-R17-01 a P-R17-04. Portable `build/portable-4efb3dac/ProjectLauncher.exe`.
- **Última fase implementada: R18** · pruebas finales y correcciones visuales ([R18.md](redesign/R18.md), sección 12: revisión visual, tabla de la auditoría R0, 0xC0000409, clasificación de pruebas y lista de comprobación física).
  - Código: `ProfilesScreen.FileBrowser.cs` (`ShowFileBrowser`, explorador propio no emergente, D-R18-01) y `FileBrowsing.cs` (núcleo); lo usan `BrowseBackup`, `SelectPath` y el selector de avatar. Librero vacío encuadrado en `ProfilesScreen.Shelf.cs`.
  - Pruebas: `FileBrowsingTests`; en la regresión, `CheckFileBrowserR18`. Capturas: `scripts/PhysicalGallery.ps1 -Set final`.
  - Pendientes finales P-R18-01 a P-R18-07. Portable `build/portable-391b7270/ProjectLauncher.exe`.
- **Siguiente tarea exacta:** esperar la revisión del usuario de R5 a R18 y aplicar sus correcciones. Si lo pide, ejecutar la verificación final que no se hizo (P-R18-02): `Test.ps1 -Desktop`, la batería .NET completa, `InstallerTest.ps1`, `YouTubeLive.ps1` y `Benchmark.ps1`. Máximo cinco capturas por fase; solo las pruebas de lo tocado (D-PLAN-03).
- **Recuperación tras interrupciones:** los commits no tienen identidad global de Git; usar `git -c user.name="Project Launcher" -c user.email="project-launcher@local.invalid" commit …`. En PowerShell 5.1 no redirigir la salida de error de los scripts (`2>&1`, `*>`) cuando se quiera su código de salida: los avisos de Godot por stderr los convierten en error.
- **Datos reales del usuario:**
  - Viven en **`user-data/`**, en la raíz del repositorio y fuera de Git. Todas las compilaciones de `build/` la usan (`DataLocations`, marcador `.project-launcher-dev-root`).
  - Versión instalada: `%LOCALAPPDATA%\Project Launcher\data` (marcador `project-launcher-install.ini`). Portable de distribución: `data` junto al ejecutable.
  - **Conservar sin borrar** (decisión D-R2-09): `build/portable-90c015fc/data`, `build/portable-d036bd01/data`, `backups/R0-pre-redesign-20261208/`, `backups/R1-pre-migration-20261208/` y cualquier otro respaldo. No limpiar `build/` en general. No usar nunca las copias antiguas para sobrescribir `user-data`.
  - **Nunca** se lanza una prueba automática sin `PROJECT_LAUNCHER_DATA`: el programa se niega con el código 2.
  - No ejecutes dos instancias sobre `user-data`.
- **Arquitectura universal de R2** (detalle en R2.md):
  - `UniversalKit.cs`: iconos SVG, duraciones, fondo desenfocado único (CanvasLayer 45) e indicador de selección.
  - `UniversalRow.cs`: la fila de menús y ventanas. Su altura se pasa a `CustomMinimumSize`, porque un `Button` no consulta `_GetMinimumSize`.
  - `ProfilesScreen.UniversalMenu.cs`: el panel lateral, con `MenuEntry` y `MenuStep` y una pila de páginas. `ReturnToLauncher` y `_menuReturn` devuelven las pantallas completas al menú.
  - `ProfilesScreen.GameOptions.cs`, `ProfilesScreen.Notices.cs` (`ShowConfirm`, `ShowNotice`) y `ProfilesScreen.ProfileSelector.cs`.
  - `CreateUniversalWindow` y `CreatePreferencesDialog` en `ProfilesScreen.PreferenceDialogs.cs`: una ventana nueva se anida sola sobre la activa.
  - Cada interfaz declara sus opciones en `InterfaceContext.InterfaceActions`.
- **Atajos** (D-R1-02 y R2):
  - A jugar · X / I inspeccionar · Y / O opciones del juego · View / F3 buscar · Menu / F6 menú universal · B volver (sin acción en el nivel principal);
  - F1 y paleta 1: menú en Usuario y configuración; F2 y paleta 2: menú en Cambiar de interfaz; F5: música.
- **«Perfiles locales» eliminada.** Sus funciones están en el menú (tabla en R2.md, apartado 4).
- **Punto de restauración:** etiqueta local `pre-redesign-r0` → `3818753`.
- **Suspendidos por el usuario** (D-R0-01, D-R0-02): contenido comunitario y monitorización de rendimiento, mediante `LauncherFeatures`. Siguen ocultos tras R2; el menú solo añade sus entradas si se reactivan.
- **Problemas abiertos:** [REDESIGN_PENDING](redesign/REDESIGN_PENDING.md):
  - 0xC0000409 del controlador AMD al cerrar (P-R0-05);
  - escalado solo del texto (P-R1-04);
  - encuadre del Librero (P-R1-05);
  - diálogos de Godot restantes (P-R2-02);
  - sin prueba con mando físico ni monitores mayores (P-R1-03, P-R2-05);
  - bloqueo único de la prueba base en ventana real, sin causa identificada (P-R2-06). `Test.ps1` lo corta a los 30 minutos.
  - La restauración intermitente (P-R0-06) quedó corregida en R2.
- **Lecciones:**
  - En Windows PowerShell 5.1, redirigir dentro de PowerShell (`*>`, `2>&1`) la salida de `Test.ps1` o `Package.ps1` convierte los avisos de Godot en errores. Redirigir desde fuera: `powershell -NoProfile -File scripts/Test.ps1 -Desktop > log 2>&1`.
  - Comprueba siempre que `Build.ps1` terminó sin errores. Si la compilación falla, las pruebas siguientes usan el ejecutable anterior.
  - La regresión en escritorio genera las capturas si se define `PROJECT_LAUNCHER_CAPTURE_DIR`. También escribe ahí capturas antiguas (r1-*, shelf-*, xmb-*); en `screenshots/R2` solo se guardan las `r2-*`.
  - Revisa las capturas: los textos de las filas solapadas no hacían fallar ninguna prueba hasta que se añadió la comprobación de apilado.
  - La regresión deja el perfil de prueba en alto contraste con símbolos Nintendo; las capturas cambian temporalmente a la apariencia normal y a los símbolos Xbox.

## Estado final de las fases originales (al cerrar la fase 12)

- Fases 0 a 12 completadas y verificadas en Windows 11, salvo lo bloqueado (F3-10 RetroAchievements, catálogos poseídos de Steam y Epic, canal de actualizaciones).
- Instalador `build/ProjectLauncher-Setup-0.12.0.exe` (`InstallerTest.ps1` 5/5), `ConsoleLive.ps1` 5/5, `Benchmark.ps1` con 500 y 5000 juegos.
- Validaciones pendientes y errores conocidos: [TECHNICAL_PENDING](TECHNICAL_PENDING.md) y [REDESIGN_PENDING](redesign/REDESIGN_PENDING.md).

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
- `InstallOfficialPackages()` se ejecuta en `_Ready` tras `InitializeWindows()` y busca `<exe>/packages/*.plpack`. Desde R0 no hace nada mientras `LauncherFeatures.CommunityContent` sea falso.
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

Ninguno al cierre de R2. Revisar `git status` al empezar.

## Cómo retomar

1. `git status` y `git log --oneline -10`. Si hay cambios ajenos, verificarlos antes de confirmarlos en un commit separado.
2. `scripts/Build.ps1 -Restore` y `scripts/Test.ps1 -Desktop`. Al cerrar un incremento, `scripts/Package.ps1`.
3. Seguir la siguiente tarea exacta de arriba. En la etapa de rediseño, leer `docs/redesign/` y registrar allí el progreso de cada fase R.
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
