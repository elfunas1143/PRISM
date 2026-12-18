# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-18)** Publicar PRISM 1.1.0 (instrucción del usuario).
  - Publicada en GitHub como `v1.1.0` (Latest), en el commit `5054844`: `PRISM-1.1.0-portable.zip`, `PRISM-Setup-1.1.0.exe` y `update-feed.json` firmado. El canal `releases/latest/download/update-feed.json` anuncia ya la 1.1.0, así que las copias 1.0 reciben la actualización. Copia local en `build/release-1.1.0`, desde el portable `build/portable-51ba20b0`.
  - `LauncherVersion.Current` = 1.1.0 y `export_presets.cfg` (versión del archivo y del producto) = 1.1.0.0. CHANGELOG: sección «1.1.0 — 2026-12-18», simplificada y aprobada por el usuario, con «Sin publicar» vacía encima.
  - `Release.ps1 -Publish` fallaba con «gh auth login» porque `Common.ps1` cambia `APPDATA` a `.tools`: ahora fija `GH_CONFIG_DIR` en la carpeta real de la GitHub CLI. A `-Portable` hay que pasarle una ruta absoluta (con una relativa, Inno Setup la busca dentro de `installer/`).
- **Contenido de la 1.1** Administrador de imágenes rediseñado (grupos Caja/Soportes/Pantalla/Más con LB/RB o Q/E y LT/RT o A/D, filtro por interfaz con «(En uso)» que añade las partes de la caja 3D a Cuadrícula y XMB si tienen las cajas 3D activadas, sin pestaña de capturas, chips de proveedores, «Filtros (n)», comparación al enfocar, resultados que no se mueven al cargar más), sin botones de teclado en pantalla (Confirmar sobre un cuadro de texto abre el teclado), proveedores de imágenes a pantalla completa en Juegos y Álbumes, búsqueda de vinilos ampliada, inspección de vinilos y juegos de PC en caja de DVD por defecto.
- **Estado** Versión 1.1.0 publicada. Etapa de revisión y correcciones para la siguiente.
- **Cambios sin terminar** Ninguno. `main` está al día con `origin/main`.
- **Sin verificar**
  - El administrador de imágenes de los álbumes no se ha visto con ventana ni probado con un mando físico; el de juegos solo con las capturas de `PhysicalGallery.ps1 -Set resources` (`build/screenshots/resources`, r7-01…07).
  - La carga de la página siguiente de resultados solo se ha probado con resultados simulados, no con proveedores reales.
  - La búsqueda de vinilos no se ha probado contra los servicios reales: no hay token de Discogs (P-VIN-01). La detección solo se ha medido con fotos sintéticas (P-VIN-02).
  - La pantalla de proveedores no se ha visto con ventana ni con mando físico. Arrastrar los proveedores del vinilo no tiene prueba automática.
  - Fallaban antes de estos cambios, comprobado en HEAD de entonces: `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform`, `ShelfTests.LayoutKeepsRealSizesAndSharesWidthAndHeight` y `MetadataTests.ExpandedDetailsReadLegacyJson…`.
  - Los logotipos incluidos redistribuyen marcas (revisar `docs/LICENSING.md`).
- **Bloqueos**
  - Discogs sin una clave válida (P-MUS-01, P-VIN-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas**
  - `Package.ps1` de la 1.1.0: arranque y regresión con mando del exportado correctos (`PROJECT_LAUNCHER_CONTROLLER_OK`); al salir, 0xC0000409 conocido del controlador gráfico AMD.
  - `Test.ps1 -Filter "FullyQualifiedName~ResourceManagerTests"`: 12 de 12 y regresión con mando correcta, incluidos A/D y las cajas 3D por interfaz.
- **Siguiente tarea** Esperar las indicaciones del usuario. Con claves, ejecutar las búsquedas reales de P-VIN-01 y ajustar los pesos de `DiscDetector` con fotos reales.
