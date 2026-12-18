# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-18)** Reorganizar «Proveedores de imágenes» y retirar proveedores (instrucción del usuario).
  - `ProfilesScreen.ProviderSettings.cs`: secciones «Juegos» (orden general de los proveedores que ofrecen imágenes de juegos, más la base de LaunchBox) y el grupo «Álbumes» con «Portada», «Contraportada» (cada una con `MusicOrder` propio y «Restablecer») y «Vinilo» (orden e interruptores de `VinylSearchSettings`, más nivel, ampliar sola e inciertos). «Completar la biblioteca» al pie de las tres de Álbumes. Se quitaron «Arte musical», «Búsqueda de vinilos» y «No integrados».
  - Los interruptores de Juegos, Portada y Contraportada son los generales del proveedor (`SwitchProvider`); los de Vinilo solo valen para el disco. La tarjeta comprueba con un juego o con un álbum según la sección (`ShowProviderCard(…, check)`).
  - Retirados del todo: Fanart.tv (`FanartTvProvider`), Brave Search (`BraveImagesProvider`, `BraveImageSearch`, presupuesto y `IVinylUsage`), las tiendas y tiendas oficiales, los dominios propios, `VinylQueries.Build/ForSite`, `RobotsRules`, `PageImages`, `PublicWeb.PageAsync` y las entradas no integradas de `ArtworkProviders.Evaluated` (que ahora solo describe los integrados). `BraveImage` pasa a `WebImage` (lo usa Bing).
  - Órdenes guardados con proveedores o fuentes que ya no existen los pierden al leerse; las claves guardadas de Fanart.tv o Brave quedan cifradas sin uso. La tabla `vinyl_search_usage` (migración 60) queda sin uso.
  - Regresión: `CheckProviderSettings` recorre Juegos, Portada, Contraportada y Vinilo.
- **Estado** Etapa de revisión y correcciones.
- **Cambios sin terminar** Ninguno.
- **Sin verificar**
  - La búsqueda de vinilos no se ha probado contra los servicios reales: no hay token de Discogs (P-VIN-01). Tampoco hay comparación real con el sistema anterior.
  - La detección solo se ha medido con fotos sintéticas (P-VIN-02).
  - La pantalla de proveedores no se ha visto con ventana ni con mando físico, y no hay capturas: `PhysicalGallery.ps1 -Set resources` necesita el arte que descarga `GridGallery.ps1`. Arrastrar los proveedores del vinilo no tiene prueba automática (sí ▲ ▼ y los interruptores). La pestaña del vinilo no se ha visto con ventana ni con mando físico.
  - Fallaban antes de este cambio, comprobado en HEAD: `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform`, `ShelfTests.LayoutKeepsRealSizesAndSharesWidthAndHeight` y `MetadataTests.ExpandedDetailsReadLegacyJson…`.
  - Los logotipos incluidos redistribuyen marcas (revisar `docs/LICENSING.md` antes de publicar).
- **Bloqueos**
  - Discogs sin una clave válida (P-MUS-01, P-VIN-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas**
  - `Test.ps1 -Filter "…ResourceManager|…VinylSearch|…MusicArtwork|…VinylDetection"`: pasaron 82 de 82 pruebas .NET y la regresión con mando sin ventana (`PROJECT_LAUNCHER_CONTROLLER_OK`). La primera pasada encontró que arriba desde la primera fila saltaba a las secciones; corregido.
  - `VinylSearchTests` tiene ahora 15 pruebas (se quitaron las de Brave, tiendas, robots.txt y páginas de producto).
- **Siguiente tarea** Esperar las indicaciones del usuario. Con claves, ejecutar las búsquedas reales de P-VIN-01 y ajustar los pesos de `DiscDetector` con fotos reales.
