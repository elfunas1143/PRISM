# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-18)** Rediseño de la portada del menú universal (instrucción del usuario, maqueta aprobada https://claude.ai/artifact/8NmnEAfYJ3AsgML1317YSd). Antes, la biblioteca de juegos y su ficha (commits `84f4062`, `e80fd29`, `c017619`) y Música (`b5b2172`).
  - Nuevo `ProfilesScreen.UniversalMenuHome.cs`: `BuildMenuHome` añade arriba de la lista el perfil (`UniversalUser`, que abre Ajustes; `UniversalSwitchUser`, que abre la página `profiles`), los mosaicos de ajustes rápidos (`UniversalAudio`, `UniversalGraphics`, `UniversalMonitor`, `UniversalSettings`; `UniversalPerformance` solo con el monitor suspendido activado) y la tarjeta `UniversalMenuNowPlaying` (`UniversalMusicNow`, `UniversalMusicPrevious`, `UniversalMusicToggle`, `UniversalMusicNext`). `BuildMenuFooter` pone `UniversalDesktop` y `UniversalExit` en `UniversalMenuFooter`. `ProfilesPage` lista los perfiles con `ActivateProfile`.
  - `ProfilesScreen.UniversalMenu.cs`: `MenuEntry` lleva `Group`, `Value` y `Picture`; `RenderMenuPage` oculta la cabecera en la raíz, pone los títulos de grupo y encadena el foco con `SetFocusRows` (una fila por línea). `UniversalMenu.Options` guarda todas las opciones de la página (memoria de selección y regresión). La página `quick` sigue existiendo pero ya no se enlaza desde la raíz.
  - Regresión con mando: `MenuOptions()` encuentra también los mosaicos y el pie; comprueba las siete secciones, los mosaicos en fila, izquierda / arriba y Cambiar de usuario. Galería: `-Set settings` (r12-05 menú, r12-06 perfiles, r12-07 ventana de un mosaico) y `-Set music` (r8-11 menú con música).
- **Estado** Versión 1.1.0 publicada; los rediseños de Música, de la biblioteca de juegos y del menú van en «Sin publicar».
- **Cambios sin terminar** Ninguno tras el commit local.
- **Sin verificar**
  - El menú nuevo no se ha probado con un mando físico ni con una foto de perfil real (en la galería los perfiles muestran su inicial o el icono de usuario en la lista).
  - Las nuevas bibliotecas de música y de juegos no se han probado con un mando físico ni con ventana real; solo con la regresión y las capturas. El riel de letras y LT / RT no se ven en la galería (todos los títulos de prueba empiezan por H).
  - El administrador de imágenes de los álbumes no se ha visto con ventana ni probado con un mando físico.
  - La búsqueda de vinilos no se ha probado contra los servicios reales: no hay token de Discogs (P-VIN-01).
  - Fallaban antes de estos cambios: `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform`, `ShelfTests.LayoutKeepsRealSizesAndSharesWidthAndHeight` y `MetadataTests.ExpandedDetailsReadLegacyJson…`.
  - Los logotipos incluidos redistribuyen marcas (revisar `docs/LICENSING.md`).
- **Bloqueos**
  - Discogs sin una clave válida (P-MUS-01, P-VIN-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas**
  - `Test.ps1 -Filter "FullyQualifiedName~ProfileStoreTests"`: 8 de 8 y regresión con mando correcta (`PROJECT_LAUNCHER_CONTROLLER_OK`).
  - `PhysicalGallery.ps1 -Set settings` y `-Set music`: capturas del menú revisadas (portada, Cambiar de usuario, ventana de un mosaico y tarjeta de la música).
- **Siguiente tarea** Esperar las indicaciones del usuario. Con claves, ejecutar las búsquedas reales de P-VIN-01 y ajustar los pesos de `DiscDetector` con fotos reales.
