# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-18)** Rediseño de la sección Música como biblioteca (instrucción del usuario). Maqueta aprobada: https://claude.ai/artifact/LLGEH5zfaa1pEeypu9vahM («perfecto», sin «Editar en lote», álbumes renombrables, y las ventanas de la sección con el mismo estilo).
  - `ProfilesScreen.MusicLibrary.cs`: `ShowMusic` reescrito (pestañas Todo/Álbumes/Bandas sonoras/Playlists, búsqueda, orden, filtros Favoritos y Sin conexión, cuadrícula o lista, panel de vista previa, ficha con pestañas Canciones/Información/Arte/Versiones y panel «Más…»). Barra de la biblioteca sencilla (`BuildMusicBar(library: true)`). `ShowMusicPlayer` se conserva: lo usan el mini reproductor y la XMB.
  - `ProfilesScreen.Music.cs`: `MusicTab { All, Albums, Soundtracks, Playlists }`, `ShowAlbumRename`. Nuevo `ProfilesScreen.MusicWindows.cs` (`CreateMusicDialog` / `CreateMusicWindow`) da el estilo de la biblioteca a todas las ventanas de Música, YouTube, color y opciones del vinilo.
  - Regresión con mando (`CheckMusic`, YouTube y versiones) adaptada; capturas `PhysicalGallery.ps1 -Set music` en `build/screenshots/music` (r8-01…10).
- **Estado** Versión 1.1.0 publicada; el rediseño de Música va en «Sin publicar».
- **Cambios sin terminar** Ninguno tras el commit local del rediseño.
- **Sin verificar**
  - La nueva biblioteca de música no se ha probado con un mando físico ni con ventana real; solo con la regresión y las capturas.
  - El administrador de imágenes de los álbumes no se ha visto con ventana ni probado con un mando físico.
  - La búsqueda de vinilos no se ha probado contra los servicios reales: no hay token de Discogs (P-VIN-01).
  - Fallaban antes de estos cambios: `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform`, `ShelfTests.LayoutKeepsRealSizesAndSharesWidthAndHeight` y `MetadataTests.ExpandedDetailsReadLegacyJson…`.
  - Los logotipos incluidos redistribuyen marcas (revisar `docs/LICENSING.md`).
- **Bloqueos**
  - Discogs sin una clave válida (P-MUS-01, P-VIN-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas**
  - `Test.ps1 -Filter "FullyQualifiedName~MusicTests&FullyQualifiedName!~YouTubeMusicTests"`: 21 de 21 y regresión con mando correcta (`PROJECT_LAUNCHER_CONTROLLER_OK`). Con `~Music` falla solo `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform`, que ya fallaba antes.
  - `PhysicalGallery.ps1 -Set music`: 10 capturas revisadas.
- **Siguiente tarea** Esperar las indicaciones del usuario. Con claves, ejecutar las búsquedas reales de P-VIN-01 y ajustar los pesos de `DiscDetector` con fotos reales.
