# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-18)** «Proveedores de imágenes» pasa a pantalla completa con el diseño de Ajustes (`ProfilesScreen.ProviderSettings.cs`; `SettingsStep.Screen`).
  - Tiene secciones a la izquierda, filas `UniversalRow` a la derecha y una tarjeta de detalle. Cada cambio se guarda al momento.
  - Sustituye a la ventana de `ShowProviderSettings` en `ProfilesScreen.ResourceManager.cs` y a `BuildVinylSearchSettings`.
  - La regresión la recorre desde Ajustes (`CheckProviderSettings` dentro de `CheckSettingsR12`).
  - Nuevos iconos `up` y `down` en `UniversalKit.cs`.
  - No hay capturas: `PhysicalGallery.ps1 -Set resources` necesita el arte de `GridGallery.ps1`, que descarga de Internet. La galería ya tiene las capturas `providers` y `providers-vinyl`, pero solo está compilada, no ejecutada.
- **Tarea anterior (2026-12-18)** Rediseño de la búsqueda y extracción de imágenes de vinilos. La referencia técnica está en `docs/VINYL_SEARCH.md` y las decisiones en `DESIGN_SPEC.md`, «Búsqueda y extracción de vinilos».
  - **Núcleo:**
    - `VinylImaging.cs`: imagen RGBA, PNG propio y huellas.
    - `VinylDetection.cs`: detección, perspectiva, máscara y evaluación en C# puro, sin GPU.
    - `VinylCatalog.cs`: Discogs con 5, 10 y 20 ediciones, MusicBrainz/CAA con todos los tipos de imagen, y consultas.
    - `VinylSources.cs`: fuentes, ajustes, Brave, `PublicWeb` contra SSRF, robots.txt, Open Graph y JSON-LD.
    - `VinylArtworkSearch.cs`: orquestador, `Automatic`, `Reprocess`, `CandidatesOf` y `VinylArchive`.
  - **Interfaz:**
    - `ProfilesScreen.VinylSearch.cs`: la pestaña «Arte del vinilo» sustituye a la búsqueda genérica cuando hay álbum y la parte es Vinyl; `CompleteVinylArt` y la sección de Ajustes.
    - `VinylSourceRow.cs`: arrastrar y soltar.
    - Conexiones en `ProfilesScreen.ResourceManager.cs` y `ProfilesScreen.MusicArtwork.cs`.
  - **Base de datos:** migración 60 con `vinyl_search_settings` y `vinyl_search_usage`. El vinilo salió del selector «Orden del arte musical».
- **Estado** Etapa de revisión y correcciones.
- **Cambios sin terminar** Ninguno.
- **Sin verificar**
  - La búsqueda de vinilos no se ha probado contra los servicios reales: no hay token de Discogs ni clave de Brave (P-VIN-01). Tampoco hay comparación real con el sistema anterior.
  - La detección solo se ha medido con fotos sintéticas (P-VIN-02).
  - Arrastrar y soltar las fuentes en Ajustes no tiene prueba automática (sí ▲ ▼ y los interruptores). La pestaña del vinilo no se ha visto con ventana ni con mando físico.
  - Fallaban antes de este cambio, comprobado en HEAD: `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform`, `ShelfTests.LayoutKeepsRealSizesAndSharesWidthAndHeight` y `MetadataTests.ExpandedDetailsReadLegacyJson…`.
  - Los logotipos incluidos redistribuyen marcas (revisar `docs/LICENSING.md` antes de publicar).
- **Bloqueos**
  - Discogs, Fanart.tv y Brave sin claves válidas (P-MUS-01, P-VIN-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas**
  - Pantalla de proveedores: `Test.ps1 -Filter "…ResourceManager|…VinylSearch"`: pasaron 32 de 32 pruebas .NET y la regresión con mando sin ventana (P-R0-05 al salir).
  - `Test.ps1 -Filter "…Vinyl|…MusicArtwork|…ResourceManager|…ShelfTests.Posters|…PhysicalFormat|…SettingsAndBackup"`: pasaron 104 de 104 pruebas .NET, la comprobación del motor y la regresión con mando sin ventana. Godot salió con 0xC0000409, el fallo conocido P-R0-05.
  - Entre esas pruebas: `VinylDetectionTests` (17 pruebas, 19 casos) y `VinylSearchTests` (21).
- **Siguiente tarea** Esperar las indicaciones del usuario. Con claves, ejecutar las búsquedas reales de P-VIN-01 y ajustar los pesos de `DiscDetector` con fotos reales.
