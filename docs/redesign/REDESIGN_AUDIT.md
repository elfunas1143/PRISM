# Auditoría funcional y técnica previa al rediseño (R0)

Fecha: 2026-12-08 · Claude Code · Windows 11 Insider 26300, Ryzen 7 5700X, Radeon RX 6600.
Base auditada: commit `3818753` (etiqueta `pre-redesign-r0`), cierre de la fase 12, esquema de base de datos 34.

## Método

- Lectura de AGENTS.md, CLAUDE.md, README, HANDOFF, PROGRESS, DECISIONS, TECHNICAL_PENDING, ROADMAP, REQUIREMENTS, las especificaciones por área y PHASE_0 a PHASE_12.
- Inspección del código (`src/`), de las pruebas (`tests/`), de los scripts (`scripts/`) y del historial de Git.
- Contraste de cada función documentada con su código y con la evidencia de pruebas registrada: pruebas .NET (`tests/ProjectLauncher.Tests`, 223) y regresión con mando simulado (`ProfilesScreen.Smoke.cs`, unas 590 comprobaciones `Require`).
- Ejecución de compilación y pruebas en esta fase (ver [R0.md](R0.md)).

Un botón o un documento no bastan para marcar una función como verificada: hace falta una prueba automática que la recorra o una verificación real registrada.

## Estados

| Estado | Significado |
| --- | --- |
| **Verificada** | Implementada y verificada con pruebas automáticas en Windows y, cuando aplica, con una verificación real registrada. |
| **Pend. verificación** | Implementada, pero falta una verificación (visual del usuario, hardware o entorno real). |
| **Parcial** | Una parte del requisito funciona; otra no existe. |
| **Provisional** | Funciona, pero con una solución visual o técnica provisional que el rediseño sustituirá. |
| **No implementada** | No existe. |
| **Bloqueada** | Depende de credenciales, claves, instalaciones o decisiones externas. |
| **Desactivada** | Desactivada por decisión del usuario. |

## Clasificación de funcionalidades

| # | Funcionalidad | Estado | Evidencia y observaciones | Archivos principales |
| --- | --- | --- | --- | --- |
| 1 | Cuadrícula (función) | Verificada | Páginas, desplazamiento horizontal y vertical, tamaños, diseño libre, carpetas, colecciones, widgets básicos, presentación superior. Regresión `CheckGrid*`. Aspecto visual provisional (ver 44). | `ProfilesScreen.Grid.cs`, `Folders.cs`, `Widgets.cs`, `Collections.cs`, `GridSurface.cs`, `GridTileButton.cs`; núcleo `GridLayouts.cs`, `GameCollections.cs`, `GridMedia.cs` |
| 2 | Librero 3D (función) | Verificada | Validado por el usuario a pantalla completa el 2026-12-07. Regresión `CheckShelf*`. | `ProfilesScreen.Shelf.cs`, `ShelfRecords.cs`, `ShelfTelevision.cs`; núcleo `ShelfStore.cs`, `ShelfLayout.cs` |
| 3 | XMB (función) | Pend. verificación | Navegación circular, temporizador de 3 s, presentación 3D, colecciones, música y vídeo verificados en la regresión. Falta la validación visual del usuario a pantalla completa (capturas de 640 × 360). | `ProfilesScreen.Xmb.cs`, `XmbMusic.cs`; núcleo `XmbStore.cs` |
| 4 | Biblioteca de videojuegos | Verificada | `LibraryStoreTests`, regresión de biblioteca, edición de títulos y registros ausentes. | `ProfilesScreen.Library.cs`; núcleo `LibraryStore.cs` |
| 5 | Importación Steam y Epic instalados | Verificada | Verificada con juegos reales del usuario (fase 2). | `SteamScanner.cs`, `SteamLibrary.cs`, `EpicScanner.cs`, `EpicLibrary.cs`, `ProfilesScreen.Steam.cs` |
| 6 | Catálogo poseído de Steam y Epic | Bloqueada | Requiere clave de API y SteamID; Epic no documenta una vía autorizada. | — |
| 7 | Otras tiendas (GOG, Xbox, Ubisoft, EA, Battle.net, Amazon, itch.io) | Bloqueada | No hay escáneres: el equipo no tiene instalaciones de prueba (fase 2). | — |
| 8 | Importación manual (EXE, ROM, carpeta, enlace cloud) | Verificada | Regresión y `LibraryStoreTests`. | `ProfilesScreen.Library.cs`, `PersonalGames.cs` |
| 9 | Detección y ejecución de videojuegos | Verificada | Lanzamiento, suspensión del render y retorno confirmados por el usuario con Steam y Epic. Falta probar la instalación de un juego no instalado (URI de Epic no documentado). | `GameLauncher.cs`, `GameSessions.cs`, `ProcessObserver.cs`, `ProfilesScreen.Launch.cs` |
| 10 | Emuladores | Pend. verificación | Alta, varios por plataforma, argumentos por juego: `EmulatorTests` y regresión con un EXE sintético. No se probó con un emulador real instalado. | `EmulatorStore.cs`, `ProfilesScreen.Emulators.cs` |
| 11 | RetroAchievements | Bloqueada | Requiere credenciales (F3-10). | — |
| 12 | Metadatos | Parcial | Wikidata (sin clave) verificado con confirmación, protección de ediciones y edición masiva. IGDB, ScreenScraper, TheGamesDB, RAWG y MobyGames bloqueados por credenciales. | `MetadataStore.cs`, `WikidataGameProvider.cs`, `ProfilesScreen.Metadata.cs`, `MetadataBatch.cs` |
| 13 | Recursos gráficos (descarga y administración) | Parcial | Importación local, arte local de Steam, Commons CC0, editor, división de carátula, caché de presentación y cola de descargas verificados. Proveedores con clave (SteamGridDB, ScreenScraper, IGDB) bloqueados; la prioridad regional fuera de Steam está pendiente. | `ResourceStore.cs`, `ResourceDownloads.cs`, `CommonsArtwork.cs`, `SteamArtwork.cs`, `ProfilesScreen.Resources.cs`, `ImageEditor.cs`, `CoverSplit.cs`, `ArtworkRegion.cs` |
| 14 | Modelos 3D | Provisional | Cargador GLB con contrato, PBR y animaciones verificado. Los modelos de caja son procedurales y los oficiales (TV, tornamesa) están generados por código; faltan modelos de calidad artística. | `ProfilesScreen.Inspection.cs`, `PhysicalModel.cs`, `OfficialPackage.cs` |
| 15 | Cajas, discos, cartuchos y manuales | Verificada | Inspección, apertura, extracción, multidisco, folleto y lector PDF/CBZ (`Windows.Data.Pdf`). Falta Windows 10 1809. | `PhysicalFormats.cs`, `GameManual.cs`, `ProfilesScreen.Inspection.cs`, `Manual.cs`, `ProjectLauncher.Pdf.Windows` |
| 16 | Variantes físicas y regionales | Parcial | Catálogo por plataforma, región y edición con clasificación de medidas. Varias medidas siguen aproximadas y hay variantes sin modelar (TECHNICAL_PENDING). | `PhysicalFormats.cs`, `PhysicalFormatTests.cs` |
| 17 | Biblioteca musical (local) | Verificada | Categorías separadas, clasificación, playlists, favoritos, estadísticas, FLAC/M4A/AAC. | `MusicStore.cs`, `MusicQueue.cs`, `LauncherMusic.cs`, `ProfilesScreen.Music.cs` |
| 18 | Integración con YouTube (música) | Verificada | Verificada contra YouTube real con `YouTubeLive.ps1` (sin ventana, escritorio y portable). Uso personal autorizado; reevaluar antes de distribuir. | `YouTubeMusic.cs`, `ProfilesScreen.YouTube.cs`, `ProjectLauncher.Media.Windows` |
| 19 | Soundtracks asociados a videojuegos | Pend. verificación | Búsqueda, vista previa, importación y asociación verificadas con el código contra YouTube real; la pantalla solo se recorrió contra un proveedor simulado. | `SoundtrackSearch.cs`, `ProfilesScreen.Soundtracks.cs` |
| 20 | Reproductores musicales (Cuadrícula, XMB, menú rápido) | Verificada | Regresión `CheckMusic`, `CheckXmbMusic`. | `ProfilesScreen.Music.cs`, `XmbMusic.cs` |
| 21 | Vinilos y tornamesa | Pend. verificación | Mueble de vinilos, extracción, tornamesa animada verificados en la regresión. Falta la revisión visual del usuario. | `ProfilesScreen.ShelfRecords.cs`, `Vinyl.cs` |
| 22 | Visualizadores musicales | Pend. verificación | Varios estilos en la XMB; falta la revisión visual a pantalla completa. | `ProfilesScreen.XmbMusic.cs` |
| 23 | Televisor 3D | Provisional | Cuatro estilos dibujados con primitivas y efectos («propuesta por validar», F9-10). Falta la revisión visual. | `ProfilesScreen.ShelfTelevision.cs` |
| 24 | Tráilers y vídeos | Verificada | Reproductor propio LibVLC, YouTube real (Sintel CC BY), local, TV, ventana, pantalla completa e integrado en la XMB. | `GameVideos.cs`, `LauncherVideo.cs`, `ProfilesScreen.Videos.cs`, `VlcVideoDecoder.cs` |
| 25 | Perfiles de usuario | Verificada | `ProfileStoreTests`, regresión. | `ProfileStore.cs`, `ProfilesScreen.cs` |
| 26 | Asistente inicial | Verificada | Regresión y comprobación de inicio del portable (`--startup-smoke`). | `ProfilesScreen.cs` (`ShowEditor`), `Appearance.cs`, `Interfaces.cs` |
| 27 | Tutoriales | Verificada | Un tutorial de texto en el primer uso de cada interfaz, guardado por perfil. Es básico; el rediseño lo ampliará (R15). | `ProfilesScreen.Interfaces.cs` (`ShowInterfaceTutorial`) |
| 28 | Configuraciones generales | Verificada | Perfil, apariencia (texto, contraste, movimiento, límite de FPS), controles, atajos, región del arte, fuentes de metadatos. | `ProfilesScreen.cs`, `Appearance.cs`, `Controls.cs`; núcleo `LauncherPreferences.cs`, `ControlShortcuts.cs` |
| 29 | Menú universal | Verificada | Botón ☰, F6 y botón guía, en las tres interfaces. Desde R0 ofrece 8 entradas (ver suspensiones). | `ProfilesScreen.Windows.cs` (`ShowUniversalMenu`) |
| 30 | Opciones individuales de videojuegos | Verificada | Ficha, emulador y argumentos por juego, formato físico, región del arte, representación en la XMB, vídeos y bandas sonoras. Están repartidas entre la ficha y los menús Opciones de cada interfaz. | `ProfilesScreen.Metadata.cs`, `Emulators.cs`, `ArtworkRegion.cs`, `Xmb.cs` |
| 31 | Buscador | Parcial | Búsqueda de texto en la pantalla Biblioteca y búsquedas propias de música, bandas sonoras, vídeos y Commons. No hay un buscador global accesible desde las interfaces. | `ProfilesScreen.Library.cs`, `Music.cs`, `Videos.cs` |
| 32 | Teclado virtual | Verificada | Teclado propio para campos de texto, navegable con mando (regresión). Aspecto básico. | `TextEntry.cs` |
| 33 | Administrador de descargas | Verificada | Cola persistente, reanudación, descargas por enlace. | `ResourceDownloads.cs`, `ProfilesScreen.Downloads.cs` |
| 34 | Administrador de almacenamiento | Verificada | Desglose, deduplicación, compresión Brotli o del volumen, limpieza. Falta una unidad exFAT. | `ResourceStore.cs`, `ResourceFileCompression.cs`, `ProfilesScreen.Resources.cs` (`ShowStorage`) |
| 35 | Estadísticas | Verificada | Por plataforma, historial de partidas, estadísticas musicales separadas. | `GameSessions.cs`, `ProfilesScreen.Statistics.cs`, `MusicStore.cs` |
| 36 | Notificaciones | Parcial | Solo el aviso de conexión y desconexión del mando y los mensajes de estado dentro de cada diálogo. No hay un sistema común de notificaciones (R16). «No molestar» de Windows no tiene API pública. | `ProfilesScreen.Controls.cs` (`_controllerNotice`) |
| 37 | Integración con Windows | Verificada | Modo consola, audio, energía, monitores, aplicaciones externas, actualizaciones verificadas. Faltan Windows 10 y el volumen por aplicación en Windows estable. | `WindowsIntegration.cs`, `ProjectLauncher.Windows`, `ProfilesScreen.Windows.cs` |
| 38 | Actualizaciones del programa | Bloqueada | Mecanismo verificado con claves de prueba; la clave y el canal reales dependen de la decisión de publicar. | `LauncherUpdates.cs` |
| 39 | Navegación con mando, teclado y ratón | Verificada | Regresión completa con mando simulado, teclado y ratón; atajos reasignables. | `LauncherInput.cs`, `ProfilesScreen.Controls.cs`, `Smoke.cs` |
| 40 | Accesibilidad | Pend. verificación | Nombres accesibles auditados, texto al 145 %, alto contraste, movimiento reducido. Falta Narrador o NVDA con una persona. | `ProfilesScreen.Controls.cs`, `Smoke.cs` (`CheckAccessibility`) |
| 41 | Rendimiento y administración de recursos | Verificada | `Benchmark.ps1` con 500 y 5000 juegos; caché de carátulas y materiales del Librero. Quedan mejoras medidas (ver «Rendimiento»). Solo medido en este equipo. | `ProfilesScreen.Benchmark.cs`, `PresentationCache.cs`, `ProfilesScreen.Shelf.cs` |
| 42 | Respaldo y restauración | Pend. verificación | `SettingsAndBackupTests` y regresión. Una restauración falló una vez en el portable (`SqliteException`) y no se reprodujo. | `LauncherBackups.cs`, `ProfilesScreen.Backups.cs` |
| 43 | Instalador | Verificada | `InstallerTest.ps1` real 5/5. Falta la pregunta interactiva al desinstalar. | `installer/ProjectLauncher.iss`, `scripts/Installer.ps1` |
| 44 | Identidad visual de las interfaces y menús | Provisional | Tema por defecto de Godot con fuente escalada; barra superior común; interfaces dentro de un `CenterContainer` con márgenes (ver «Arquitectura»). Es el objeto del rediseño. | `ProfilesScreen.Appearance.cs`, `Interfaces.cs`, `ProfilesScreen.cs` |
| 45 | Widgets básicos (reloj, último juego, tiempo jugado, imagen/GIF) | Verificada | Cuadrícula y base del Librero. | `ProfilesScreen.Widgets.cs`, `GifDecoder.cs` |
| 46 | Contenido comunitario (paquetes, editor de widgets, paquete oficial) | Desactivada | Suspendido por el usuario en R0. Código, pruebas y datos conservados. | `CommunityPackages.cs`, `SafeArchive.cs`, `ProfilesScreen.Packages.cs`, `WidgetEditor.cs`, `OfficialPackage.cs` |
| 47 | Monitorización de rendimiento para el usuario | Desactivada | Suspendida por el usuario en R0. Código y prueba conservados. | `ProfilesScreen.Windows.cs` (`ShowPerformance`), `WindowsSystem.Snapshot` |

### Recuento

Cada fila cuenta una vez, con el estado de su columna.

| Estado | Número | Filas |
| --- | --- | --- |
| Verificada | 26 | 1, 2, 4, 5, 8, 9, 15, 17, 18, 20, 24, 25, 26, 27, 28, 29, 30, 32, 33, 34, 35, 37, 39, 41, 43, 45 |
| Pendiente de verificación | 7 | 3, 10, 19, 21, 22, 40, 42 |
| Parcial | 5 | 12, 13, 16, 31, 36 |
| Provisional | 3 | 14, 23, 44 |
| No implementada | 0 | Lo que falta está dentro de las parciales (buscador global, sistema de notificaciones) o bloqueado (otras tiendas) |
| Bloqueada | 4 | 6, 7, 11, 38 |
| Desactivada por el usuario | 2 | 46, 47 |
| **Total** | **47** | |

Varias verificadas tienen validaciones de entorno abiertas que no cambian su estado funcional (Windows 10, exFAT, otras GPU, instalación de juegos no instalados). Están en [REDESIGN_PENDING.md](REDESIGN_PENDING.md).

## Inventario de pantallas, ventanas, menús y componentes

Todas las pantallas se construyen por código dentro de la clase parcial `ProfilesScreen` (`src/ProjectLauncher/ProfilesScreen*.cs`); no hay escenas `.tscn` de interfaz. Los diálogos usan `CreatePreferencesDialog(nombre, …)` (`ProfilesScreen.PreferenceDialogs.cs`), un `PopupPanel` común. El nombre entre comillas es el nombre de nodo que usa la regresión.

Ámbito: **G** Cuadrícula, **L** Librero, **X** XMB, **U** universal (compartido por las tres o fuera de ellas). Reutilización: **Alta** (la lógica sirve tal cual y solo cambia la presentación), **Media** (hay que separar lógica y presentación), **Baja** (se rehará).

### Interfaces principales y su contenido exclusivo

| Elemento | Función | Ámbito | Archivos | Depende de | Estado | Problemas conocidos | Reutilización | Fase |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Cuadrícula «Grid» | Interfaz de cuadrícula con presentación superior | G | `ProfilesScreen.Grid.cs`, `GridSurface.cs`, `GridTileButton.cs` | Biblioteca, `GridLayouts`, `GridMedia`, colecciones, música | Verificada | Cambio de página ~40 ms con 5000 juegos; aspecto provisional | Media | R3 |
| Opciones de la Cuadrícula «GridOptions», «GridView», «GridCollection» | Vista, colección, diseño | G | `Grid.cs`, `Collections.cs` | `GameCollections` | Verificada | Opciones repartidas en varios diálogos | Media | R3, R12 |
| Carpetas «GridFolderEditor», «GridFolderView», «GridMoveToFolder» | Carpetas manuales y automáticas | G | `ProfilesScreen.Folders.cs` | `GridLayouts` | Verificada | — | Media | R3 |
| Añadir widget «GridWidgetAdd» | Widgets e imágenes en celdas | G | `ProfilesScreen.Widgets.cs` | `GridMedia`, paquetes (suspendidos) | Verificada | Lógica duplicada con «ShelfDecorationAdd» | Media | R3 |
| Librero «Shelf» | Habitación y mueble 3D | L | `ProfilesScreen.Shelf.cs` (1736 líneas) | `ShelfStore`, `ShelfLayout`, colecciones, caché de carátulas | Verificada | Apertura de 1,3 s y cambio de estante de 237 ms con 5000 juegos | Media | R5 |
| Panel de información «ShelfInfoPanel» y lista de acciones | Panel flotante del juego en el Librero | L | `Shelf.cs` (`ShowShelfActionList`) | Lanzamiento, inspección, vídeos | Verificada | — | Media | R5 |
| Opciones del Librero «ShelfView», «ShelfRoom», «ShelfLighting», «ShelfCabinet» | Zoom, habitación, materiales, iluminación, mueble | L | `Shelf.cs` | `ShelfStore` | Verificada | — | Media | R5 |
| Colecciones del Librero «ShelfCollectionEditor», «ShelfAddToCollection», «ShelfDeleteCollection» | Estantes por colección | L | `Shelf.cs`; núcleo `UserCollections.cs` | Colecciones compartidas con la XMB | Verificada | Editor dentro del archivo del Librero aunque las colecciones son compartidas | Alta | R5, R13 |
| Decoración «ShelfDecorationAdd» | Base decorativa | L | `Shelf.cs` | `GridMedia`, paquetes (suspendidos) | Verificada | Duplicada con «GridWidgetAdd» | Media | R5 |
| Televisor «ShelfTelevisionScreen», «ShelfTelevisionLook» | TV del Librero y sus estilos | L | `ProfilesScreen.ShelfTelevision.cs` | Vídeo | Provisional | Estilos por primitivas | Media | R11 |
| Mueble de vinilos y tornamesa | Música en el Librero | L | `ProfilesScreen.ShelfRecords.cs`, `Vinyl.cs` | Música | Pend. verificación | — | Media | R9 |
| XMB «Xmb» | Barra de categorías y lista de juegos | X | `ProfilesScreen.Xmb.cs` (1132 líneas) | `XmbStore`, colecciones, música, vídeo, modelo físico | Pend. verificación | Validación visual pendiente | Media | R6 |
| Ajustes de la XMB «XmbAppearance», «XmbPresentationSettings», «XmbGamePresentation» | Colores, fondo, representación global y por juego | X | `Xmb.cs` | `XmbStore` | Verificada | — | Media | R6, R12 |
| Música de la XMB y visualizadores, «MusicPreferences» | Categorías de música, reproductor y visualizadores | X | `ProfilesScreen.XmbMusic.cs` | `LauncherMusic` | Pend. verificación | — | Media | R10 |
| Categoría Vídeos y vídeo integrado «VideoXmbFullScreen» | Vídeos por juego en la XMB | X | `Videos.cs`, `Xmb.cs` | `LauncherVideo` | Verificada | — | Media | R6, R11 |

### Componentes universales

| Elemento | Función | Archivos | Depende de | Estado | Problemas conocidos | Reutilización | Fase |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Barra superior de las interfaces | Título, Biblioteca, Menú, Ficha, ♪ y ☰ | `ProfilesScreen.Interfaces.cs` (`AddInterfaceToolbar`, `ConnectInterfaceToolbar`) | Todas las pantallas | Verificada | Se eliminará de las interfaces principales (requisito aprobado) | Baja | R1 |
| Contenedor de interfaces | Coloca cada interfaz dentro de la ventana | `ProfilesScreen.cs` (`RefreshFormSize`), `Interfaces.cs` (`BeginInterface`) | — | Verificada | `ProfilesScreen` es un `CenterContainer`; la interfaz mide la ventana menos 40 × 92 px: aspecto de recuadro | Baja | R1 |
| Menú universal «UniversalMenu» | Interfaz, usuario, aplicaciones, audio, monitor, ajustes de Windows, escritorio, salir | `ProfilesScreen.Windows.cs` | Windows, perfiles | Verificada | Aspecto provisional | Alta (lógica) | R2 |
| Selector de interfaz «InterfaceSelector» | Cambiar de interfaz | `Interfaces.cs` | Perfiles | Verificada | — | Alta | R1, R2 |
| Diálogo genérico (`CreatePreferencesDialog`, `OpenPreferencesDialog`) | Ventana flotante con título, cuerpo y Aplicar/Cancelar | `ProfilesScreen.PreferenceDialogs.cs` | Tema de apariencia | Verificada | Base de casi 70 diálogos; aspecto por defecto de Godot | Alta | R2 |
| Confirmaciones («ExitConfirm», «PackageRemoveConfirm», «ShelfDeleteCollection», «ConfirmMetadataEditBatch»…) | Confirmar acciones destructivas | Varios | Diálogo genérico | Verificada | No hay un componente de confirmación único | Media | R2 |
| Menú de perfiles («Perfiles locales») | Menú general: biblioteca, emuladores, estadísticas, perfiles, asistente, controles, respaldo, almacenamiento, descargas, región, fuentes, Acerca de | `ProfilesScreen.cs` (`ShowProfiles`) | Casi todos los sistemas | Verificada | Pantalla de formulario centrada; mezcla ajustes y herramientas | Media | R2, R12 |
| Asistente inicial y edición de perfil | Idioma, interfaces con vista previa, recursos, apariencia | `ProfilesScreen.cs` (`ShowEditor`), `Appearance.cs`, `Interfaces.cs` (`ShowInterfacePreview`) | Perfiles, recursos | Verificada | — | Media | R15 |
| Tutorial de interfaz | Primer uso de cada interfaz | `Interfaces.cs` (`ShowInterfaceTutorial`) | Perfiles | Verificada | Texto simple | Media | R15 |
| Apariencia (vista previa) | Texto, contraste, movimiento, FPS | `ProfilesScreen.Appearance.cs` | `DisplayPreferences` | Verificada | — | Alta | R12, R17 |
| Controles y atajos | Mando, símbolos, confirmación, sonidos, atajos | `ProfilesScreen.Controls.cs`, `LauncherInput.cs` | `ControlShortcuts` | Verificada | — | Alta | R12 |
| Ficha del juego «Ficha y metadatos» | Jugar, inspeccionar, historial, bandas sonoras, vídeos, metadatos, recursos | `ProfilesScreen.Metadata.cs` (`ShowMetadata`) | Biblioteca, metadatos, sesiones | Verificada | Pantalla de formulario; opciones del juego dispersas | Media | R12 |
| Editor de metadatos «MetadataEditor», fuentes «MetadataSourcesDialog», lote «ConfirmMetadataEditBatch» | Editar y confirmar metadatos | `Metadata.cs`, `MetadataBatch.cs` | `MetadataStore` | Verificada | — | Alta | R12, R13 |
| Biblioteca (pantalla) e importación | Buscar, paginar, importar, editar títulos | `ProfilesScreen.Library.cs`, `Steam.cs`, `PersonalGames.cs` («PersonalGameDetails») | `LibraryStore`, escáneres | Verificada | Búsqueda solo aquí | Media | R13 |
| Teclado en pantalla «OnScreenKeyboard» | Escritura con mando | `TextEntry.cs` | — | Verificada | Aspecto básico | Alta | R13 |
| Recursos del juego, importación, preferencias «ResourcePreferencesDialog» | Arte por tipo | `ProfilesScreen.Resources.cs` | `ResourceStore` | Verificada | — | Alta | R7 |
| Editor de imagen «ImageEditor», división «CoverSplit», región «ArtworkRegionDialog» | Edición sin pérdida | `ImageEditor.cs`, `CoverSplit.cs`, `ArtworkRegion.cs` | `ResourceStore` | Verificada | — | Alta | R7 |
| Arte de Steam «SteamArtwork», Commons «CommonsArtwork» | Elegir arte local de Steam o de Commons | `SteamArtwork.cs`, `CommonsArtwork.cs` | `SteamArtwork`, `CommonsArtwork` | Verificada | — | Alta | R7 |
| Inspección 3D «InspectionView», formato «InspectionFormatDialog» | Caja, disco, cartucho, manual | `ProfilesScreen.Inspection.cs`, `PhysicalModel.cs` | `PhysicalFormats`, modelos | Verificada | Modelos procedurales | Media | R4 |
| Lector de manuales «ManualReader» | PDF, imágenes, CBZ | `ProfilesScreen.Manual.cs` | `GameManual`, `WindowsPdfRenderer` | Verificada | — | Alta | R4 |
| Inspección de vinilo «VinylView» | Funda y vinilo 3D | `ProfilesScreen.Vinyl.cs` | Música | Verificada | — | Media | R9 |
| Música (sección) | Álbumes, bandas sonoras, playlists, cola | `ProfilesScreen.Music.cs` («MusicQueue», «MusicImportDialog», «MusicClassify», «MusicAlbumEditor», «MusicTrackEditor», «MusicPlaylistName», «MusicAddToPlaylistDialog») | `MusicStore`, `LauncherMusic` | Verificada | Una sola sección para las tres interfaces | Media | R8, R10 |
| Menú rápido de música «MusicQuickMenu» y barra de música | Control desde cualquier pantalla | `Music.cs` (`BuildMusicBar`) | `LauncherMusic` | Verificada | — | Alta | R8, R16 |
| YouTube «MusicYouTubeDialog» | Importar listas, Deno, yt-dlp | `ProfilesScreen.YouTube.cs` | `YouTubeMusic` | Verificada | — | Alta | R8 |
| Bandas sonoras «SoundtrackLinkDialog», «SoundtrackMoveDialog» | Asociar y buscar | `ProfilesScreen.Soundtracks.cs` | `SoundtrackSearch` | Pend. verificación | — | Alta | R8, R12 |
| Vídeos «VideoPlayerLayer», «VideoGridFullScreen», «VideoLinkDialog», «VideoRenameDialog», «VideoPreferences» | Reproductor y gestión de vídeos | `ProfilesScreen.Videos.cs`, `LauncherVideo.cs` | `GameVideos`, LibVLC | Verificada | — | Media | R11 |
| Emuladores «GameEmulator» | Emuladores y elección por juego | `ProfilesScreen.Emulators.cs` | `EmulatorStore` | Pend. verificación | — | Alta | R12 |
| Estadísticas «SessionHistory» | Estadísticas y sesiones | `ProfilesScreen.Statistics.cs` | `GameSessions` | Verificada | — | Media | R14 |
| Descargas | Cola de descargas | `ProfilesScreen.Downloads.cs` | `ResourceDownloads` | Verificada | — | Media | R14 |
| Almacenamiento | Desglose y limpieza | `Resources.cs` (`ShowStorage`) | `ResourceStore` | Verificada | — | Media | R14 |
| Respaldo y restablecimiento | Exportar, importar, restablecer | `ProfilesScreen.Backups.cs` | `LauncherBackups` | Pend. verificación | Fallo intermitente corregido en R2 (P-R0-06) | Alta | R14 |
| Aplicaciones «ExternalApps», «ExternalAppAdd», «ExternalAppRemoveConfirm» | Apps externas | `Windows.cs` | `WindowsIntegration` | Verificada | — | Alta | R2 |
| Audio «AudioPanel», Monitor «MonitorChoice», Ajustes de Windows «WindowsSettings», actualizaciones «UpdateConfirm», salida «ExitMenu», «ExitConfirm» | Integración con Windows | `Windows.cs` | `ProjectLauncher.Windows` | Verificada | — | Alta | R2, R12 |
| Acerca de | Versión, créditos, avisos | `ProfilesScreen.About.cs` | — | Verificada | — | Alta | R12 |
| Aviso de mando y pistas de entrada | Conexión y desconexión, iconos de botones | `ProfilesScreen.Controls.cs` | Entrada | Verificada | Único tipo de notificación | Media | R16 |
| Rendimiento «PerformancePanel» | Monitor de CPU, memoria, batería y FPS | `Windows.cs` (`ShowPerformance`) | `WindowsSystem.Snapshot` | Desactivada | — | — | — |
| Contenido comunitario «Packages», «PackageInstall», «PackageChoices», «PackageMaterials», «PackageRemoveConfirm», «WidgetEditor» | Paquetes y editor de widgets | `Packages.cs`, `WidgetEditor.cs` | `PackageStore` | Desactivada | — | — | — |
| Escena de diagnóstico 3D | `scripts/Run.ps1 -Diagnostic` | `Main.tscn`, `Main.cs` | — | Herramienta de desarrollo | — | — | — |

## Arquitectura: separación entre presentación y funcionamiento

### Lo que ya está bien separado

- **Sistemas funcionales compartidos** viven en `ProjectLauncher.Core` (sin Godot): base de datos y migraciones (`LauncherDatabase`), biblioteca, metadatos, proveedores, recursos, descargas, almacenamiento, sesiones y estadísticas, emuladores y lanzamiento, música, vídeos, colecciones, preferencias de cada interfaz, atajos, respaldos, paquetes y Windows (contratos). Tienen 223 pruebas .NET.
- **Servicios de plataforma** separados: `ProjectLauncher.Windows` (Windows), `ProjectLauncher.Media.Windows` (LibVLC, YouTube por rangos) y `ProjectLauncher.Pdf.Windows` (PDF).
- **Reproductores** como nodos propios reutilizables: `LauncherMusic` y `LauncherVideo`.
- **Datos por interfaz** separados en el núcleo: `GridLayouts`, `ShelfStore`, `XmbStore`; compartidos: `UserCollections`, `GameCollections`.

Cambiar el aspecto de una interfaz no exige tocar el núcleo. El rediseño puede trabajar en la capa Godot sin reconstruir sistemas funcionales.

### Deuda relevante para el rediseño

1. **Clase única de presentación.** Toda la interfaz es la clase parcial `ProfilesScreen` (unos 50 archivos y 20 000 líneas, más 4000 de regresión). Las tres interfaces, los componentes universales y las pantallas de formulario comparten campos de estado (`_back`, `_inspect`, `_viewOptions`, `_interfaceBrowser`, `_form`, `_content`). Una interfaz puede afectar a otra a través de ese estado.
2. **Contenedor centrado.** `ProfilesScreen` hereda de `CenterContainer` y fija tamaños mínimos en `RefreshFormSize`. Las interfaces miden la ventana menos 40 × 92 px. Es la causa del aspecto de «aplicación dentro de un recuadro».
3. **Barra superior común** (`AddInterfaceToolbar`): la usan las tres interfaces y la regresión navega por ella («InterfaceDetails», «InterfaceMusic», «InterfaceUniversal»). Su retirada (R1) exige nuevos atajos y actualizar la regresión.
4. **Sin sistema de temas.** El aspecto es el tema por defecto de Godot con un `Theme` generado (`AppearanceTheme`) que solo cambia tamaño de letra y contraste. No hay recursos visuales, fuentes, paletas ni estilos por interfaz.
5. **Interfaz construida por código**, sin escenas `.tscn`. No es un problema en sí, pero no hay componentes visuales reutilizables (botón, lista, panel, tarjeta) con estilo propio.
6. **Regresión acoplada a nombres de nodo** y a la estructura de los diálogos (`Dialog(nombre)`, `InDialog<T>`). Cada cambio visual debe conservar los nombres o actualizar la regresión en el mismo incremento (CLAUDE.md lo exige).
7. **Duplicación**: «GridWidgetAdd» y «ShelfDecorationAdd» repiten la elección de tipo, imagen y paquete; las opciones del juego están repartidas entre la ficha y los diálogos Opciones de cada interfaz; las confirmaciones se construyen a mano en cada caso.
8. **Sonidos de interfaz**: un único clic sintetizado global (`CreateClickSound`). No hay sonidos por interfaz (R16).
9. **Notificaciones**: no hay un componente común (R16).

### Refactorización necesaria y su programación

No se hace en R0, por alcance y riesgo: tocar `ProfilesScreen` en bloque rompería la regresión sin aportar nada visible. Se propone hacerla por etapas al comienzo de cada fase que la necesite:

| Refactorización | Alcance | Riesgos | Dependencias | Fase |
| --- | --- | --- | --- | --- |
| Raíz a pantalla completa | Sustituir el `CenterContainer` por una raíz que dé toda la ventana a las interfaces y mantenga los formularios centrados | Diseño de todas las pantallas de formulario; regresión de tamaños (`RefreshFormSize`) | — | R1 |
| Capa de navegación común | Contrato de acciones por interfaz (ejecutar, inspeccionar, buscar, opciones, menú universal) que sustituya a la barra superior | Regresión basada en la barra | Raíz | R1 |
| Sistema de temas | Tema universal (menús estilo PS5) y temas por interfaz, con fuentes, paletas y estilos; respeta texto grande, alto contraste y movimiento reducido | Accesibilidad auditada | Raíz | R1, R2 |
| Componentes universales | Diálogo flotante, confirmación, lista, notificación y teclado con el tema universal | Casi 70 diálogos | Tema | R2 |
| Extracción por interfaz | Sacar Cuadrícula, Librero y XMB a nodos o clases propias con su estado, usando los servicios compartidos | Alto: estado compartido y regresión | Navegación común | R3, R5, R6 (cada una la suya) |

## Rendimiento conocido (F12-06)

- Apertura del Librero con 5000 juegos: 1,3 s.
- Peor fotograma al cambiar de estante con 5000 juegos: 237 ms (carga de carátulas síncrona).
- Cambio de página de la Cuadrícula: ~40 ms (p95 de 36–44 ms navegando).
- Solo medido en este equipo; sin GPU integradas ni equipos lentos.
- Programado en R17. La medición sigue disponible con `scripts/Benchmark.ps1` aunque se haya suspendido el panel de rendimiento del usuario.

## Dependencias externas pendientes

- Credenciales o claves: RetroAchievements, IGDB (Twitch), ScreenScraper, TheGamesDB, RAWG, MobyGames, SteamGridDB, catálogos poseídos de Steam y Epic. No se piden hasta que el usuario lo indique.
- Instalaciones de prueba: GOG, Xbox, Ubisoft, EA, Battle.net, Amazon, itch.io.
- Hardware y entornos: Windows 10 y 10 1809, otras GPU, unidad exFAT, Narrador o NVDA con una persona.
- Publicación: licencia del proyecto, firma, canal de actualizaciones, revisión legal de YouTube y de los plugins GPL de LibVLC.
- Modelos 3D de calidad artística con licencia compatible.

## Riesgos de pérdida de datos

1. **Los datos reales del usuario están dentro de `build/`.** El portable que usa el usuario es `build/portable-90c015fc` y sus datos están en `build/portable-90c015fc/data` (1 perfil, 25 juegos, 13 instalaciones de Steam). `build/` ocupa unos 21 GB de restos de pruebas y está fuera de Git: limpiarlo borraría esos datos. **Decisión pendiente del usuario:** mover su portable fuera de `build/` o usar el instalador.
2. **Cada compilación portable crea una carpeta nueva sin datos.** Para usar una compilación nueva hay que copiar la carpeta `data` (y `backups` si existe) del portable anterior, con el programa cerrado. El esquema sigue en 34 en R0, así que no hay migración.
3. **Un respaldo falló una vez al restaurarse** en el portable (TECHNICAL_PENDING). Hacer siempre una copia de la carpeta `data` además del respaldo integrado.
4. **El respaldo integrado no incluye la multimedia por defecto** (decisión de diseño): recursos personalizados, música local y vídeos locales referenciados viven fuera o se copian aparte.
5. **Los paquetes comunitarios instalados** siguen en `data/packages` y en la base de datos aunque el sistema esté suspendido. No borrar esa carpeta.

## Funciones que existen visualmente pero no funcionan del todo

- **Buscador:** solo en la pantalla Biblioteca; no hay acceso de búsqueda desde las interfaces.
- **Fuentes de metadatos:** la lista de proveedores permite ordenar, pero solo Wikidata funciona sin credenciales.
- **Actualizaciones:** la comprobación funciona, pero no hay canal real.
- **«No molestar»:** el launcher solo abre la página de Windows, por falta de API pública.

## Problemas de navegación detectados

- La barra superior es un paso obligado para Ficha, Música y Menú universal con ratón; con mando hay atajos (Ver opciones, F5, F6, guía), pero no son evidentes.
- Las opciones de un juego se reparten entre la ficha (pantalla de formulario) y los diálogos Opciones de cada interfaz.
- El menú de perfiles («Menú») mezcla ajustes, herramientas y administración en una lista larga.
- La XMB conserva el atajo L3 cuando el botón superior se usa para confirmar o volver: conflicto potencial al rediseñar los accesos directos (R1).

## Actualización tras R1 (2026-12-08)

Los apartados anteriores describen el estado auditado en R0. Lo que R1 resolvió:

- **Deuda 2 y 3, contenedor centrado y barra superior:** resueltas.
  - Las interfaces ocupan toda la ventana mediante `BeginInterface` (`ProfilesScreen.Shell.cs`).
  - La barra desapareció y sus funciones están en el menú universal y en los atajos.
  - La regresión ya no navega por la barra.
- **Deuda 4, sistema de temas:** hay una base con `LauncherStyles` (cuatro ámbitos y el tema universal). Las fuentes, los recursos y los editores siguen pendientes de R2 a R6.
- **Deuda 1, clase única:** empezada.
  - Salen de `ProfilesScreen` el `WindowLayer` (pila de ventanas y foco), los estilos y la resolución de datos (`DataLocations`, `UserDataMigration`).
  - El estado de la interfaz activa se agrupa en `InterfaceContext`.
  - Las interfaces siguen siendo métodos parciales: su extracción corresponde a R3, R5 y R6.
- **Refactorizaciones programadas para R1:** «Raíz a pantalla completa» y «Capa de navegación común», hechas. «Sistema de temas» está hecho en su base y continúa en R2.
- **Riesgos de pérdida de datos 1 y 2:** resueltos con `user-data` (D-R1-01). Las copias en `build/portable-*/data` quedan obsoletas, pero no se borran sin autorización (P-R1-02).
- **Buscador:** accesible desde las tres interfaces con el atajo View / F3.
- **Navegación:**
  - La ficha, la música y el menú universal ya no dependen de la barra.
  - Las opciones de un juego se reúnen en la ventana «Opciones del juego».
  - El conflicto de L3 en la XMB desaparece: las opciones del juego pasan a Y.
- **Inventario de pantallas, cambios:**

  | Elemento | Cambio en R1 |
  | --- | --- |
  | Barra superior («InterfaceDetails», «InterfaceMusic», «InterfaceUniversal») | Eliminada |
  | «GameOptions» | Nueva ventana universal: ficha, inspección, búsqueda y opciones de la interfaz |
  | «ControlHints» | Nuevo componente: indicaciones de controles |
  | Menú universal | 4 entradas nuevas dentro de una interfaz: Buscar, Biblioteca, Música y Opciones de la interfaz |
  | «ShelfNotes» | Ayuda y estado del Librero, ahora sobre la escena |
