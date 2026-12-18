# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-18)** Rediseño de la biblioteca de juegos, su ficha y sus ventanas (instrucción del usuario, maqueta aprobada https://claude.ai/artifact/UbyLYTs3PToGMtjF89LU6y). Antes, el de Música (commit `b5b2172`, maqueta https://claude.ai/artifact/LLGEH5zfaa1pEeypu9vahM).
  - Nuevo `ProfilesScreen.LibraryScreen.cs`: `ShowLibraryScreen` (vistas rápidas, chips de plataforma, orden, ventana `LibraryFiltersDialog`, cuadrícula o lista sin páginas con carga continua, riel de letras y LT / RT, panel `LibraryPreview`, barra con `LibraryAdd`, `LibraryScan`, `LibraryBatch`, `LibraryBack`). `LibraryState` lleva además `View` y `Sort`. Botones redondeados comunes en `LibraryPill` / `StyleLibraryPill`.
  - Nuevo `ProfilesScreen.GameDetails.cs`: `ShowMetadata` (la ficha) reescrita; conserva `PlayGame`, `LaunchStatus`, `PlayStats` (oculta), `DetailsTitle`, `DetailsTab*`, `DetailsPage*`, `InspectGame`, `PersonalDetails`, `GameResources`, `GameEmulator`, `GameVideos` y `GameSoundtracks`. «Más…» es `DetailsPageMore`: `_detailsSelectTab("More")` lo abre, y así `Reveal` de la regresión llega a `SessionHistory` y `EditTitle`.
  - Nuevo `ProfilesScreen.GameWindows.cs` (`CreateGameDialog` / `CreateGameWindow`, `StyleLibraryPage`). El estilo común está en `StyleSectionWindow` / `StyleSectionTheme` (`ProfilesScreen.MusicWindows.cs`), que también usa Música. `BeginUniversalPage` aplica el estilo de la biblioteca a todas sus páginas. `ShowTitleEditor` es ahora una ventana; `ShowResources`, `ShowResourceImport` y `ShowLinkDownload` son páginas universales (`PagePicker` para el tipo); `ConfirmRemoveGame(game, opener, removed)`.
  - `RequestGameArt` crea el cargador (`GridServices`) si la Cuadrícula aún no lo hizo; la biblioteca y la ficha piden el arte sin perfil (sin el filtro de recursos de la Cuadrícula). Antes, empezando en el Librero o la XMB, no salía ninguna imagen (lo vio el usuario).
  - Regresión con mando: `PickLibraryFilter` abre la ventana de filtros. Galería `-Set library` (r13-01…12).
- **Estado** Versión 1.1.0 publicada; los rediseños de Música y de la biblioteca de juegos van en «Sin publicar».
- **Cambios sin terminar** Ninguno tras el commit local.
- **Sin verificar**
  - Las nuevas bibliotecas de música y de juegos no se han probado con un mando físico ni con ventana real; solo con la regresión y las capturas. El riel de letras y LT / RT no se ven en la galería (todos los títulos de prueba empiezan por H).
  - El administrador de imágenes de los álbumes no se ha visto con ventana ni probado con un mando físico.
  - La búsqueda de vinilos no se ha probado contra los servicios reales: no hay token de Discogs (P-VIN-01).
  - Fallaban antes de estos cambios: `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform`, `ShelfTests.LayoutKeepsRealSizesAndSharesWidthAndHeight` y `MetadataTests.ExpandedDetailsReadLegacyJson…`.
  - Los logotipos incluidos redistribuyen marcas (revisar `docs/LICENSING.md`).
- **Bloqueos**
  - Discogs sin una clave válida (P-MUS-01, P-VIN-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas**
  - `Test.ps1 -Filter "FullyQualifiedName~LibraryBrowsingTests|FullyQualifiedName~LibraryStoreTests"`: 14 de 14 y regresión con mando correcta (`PROJECT_LAUNCHER_CONTROLLER_OK`).
  - `Test.ps1 -Filter "FullyQualifiedName~ResourceStoreTests"`: 13 de 13 y regresión con mando correcta (recorre añadir recurso y enlace HTTPS).
  - `PhysicalGallery.ps1 -Set library`: 12 capturas revisadas (cuadrícula, lista, filtros, ficha, «Más…», ventana de la ficha, importar, recursos, añadir recurso, añadir enlace).
- **Siguiente tarea** Esperar las indicaciones del usuario. Con claves, ejecutar las búsquedas reales de P-VIN-01 y ajustar los pesos de `DiscDetector` con fotos reales.
