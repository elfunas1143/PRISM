# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-23)** Botones nuevos en las cuatro distribuciones (lienzo aprobado https://claude.ai/artifact/XDaWqnGxm3mLdLoCCochrm): `GridBarButton.cs`, `ProfilesScreen.GridChrome.cs` y `Grid.cs`; sin cambio de tamaño en Consola portátil (botones ni LB/RB); el menú lateral ya no abre submenús con derecha. Pruebas: las 24 de `GridRedesign|Controls`, regresión con mando, `GridGallery.ps1 -BarsOnly` y `-LayoutsOnly`. Sin probar con mando físico. Sin portable.
- **Tarea anterior (2026-12-23)** Aspecto propio del menú lateral en el Librero y la XMB: `EditKit.MenuTheme`, `MenuHeading`, `UniversalMenu.Skin` (nulo con alto contraste) y `QuickGauge.Slim`. Pruebas: las 24 de `GridRedesign|Controls`, regresión con mando y `PhysicalGallery.ps1 -Set menus` y `-Set miniplayer`. Sin portable.
- **Tarea anterior (2026-12-23)** Ajustes rápidos del menú lateral, propuesta A (https://claude.ai/artifact/2aVrYPMjmcY7emtRYKEAA6): `ProfilesScreen.UniversalMenuQuick.cs` y `QuickGauge.cs`. Pruebas: `Test.ps1 -Filter "GridRedesign|Controls"` (24 de 24), regresión con mando y `GridGallery.ps1 -MenuOnly`. Sin portable, por petición del usuario. Sin probar: mando físico, volumen real de Windows y cambio de pantalla real.
- **Tarea anterior (2026-12-20)** Rediseño de la Cuadrícula (lienzo aprobado https://claude.ai/artifact/LsZgzBehiSM3AVYTruDf8k): widgets, cuatro distribuciones (commit `6190369`), Personalizar Cuadrícula (`133f907`) y, en el último commit, las ventanas generales con el aspecto de la Cuadrícula.
  - Buscador (`ProfilesScreen.Search.cs`): ya no llama a `TextEntry.OpenOnFocus`; botón `GlobalSearchKeyboard`. Sobre la Cuadrícula usa `CreateGridWindow`, filtros `GlobalSearchFilter0–3` (LB/RB), búsquedas recientes (`GridAppearance.RecentSearches`) y juegos jugados hace poco.
  - Opciones del juego: «Organizar videojuego» ya no existe; `GameOrganizeActions` se muestra dentro de Ajustes del videojuego (`GameSettingsOrganize{i}`). Sobre la Cuadrícula, `ProfilesScreen.GridGameOptions.cs` dibuja un globo junto al juego (`WindowBesideMeta` en `PreferenceDialogs.cs`) con Ajustes en el mismo globo (Back vuelve con `_windowBack`).
  - Menú lateral: `UniversalMenu.GridLook` y `GridKit.MenuTheme`; el panel flota, los iconos de `UniversalRow` se tiñen con la constante de tema `tinted_icons` (`GridKit.IconTint`) y los grupos posteriores al primero van en dos columnas (`UniversalMenuColumns*`). El Librero y la XMB tienen el suyo desde el 2026-12-23.
  - Modo edición: `ShowGridCardMenu` (`GridWindows.cs`) sustituye a la lista para el aspecto Cuadrícula; `ShowConfirm` tiene variante Cuadrícula; `AddWidgetSteps` pone los pasos Tipo/Estilo/Contenido; la carpeta usa un selector segmentado y la colección dos tarjetas con el número de juegos que coinciden.
- **Estado** Versión 1.1.0 publicada; todo el rediseño de la Cuadrícula va en «Sin publicar».
- **Cambios sin terminar** Ninguno tras el commit local.
- **Sin verificar / límites conocidos**
  - Nada de esto se ha probado con un mando físico; solo con la regresión y las capturas (`build/screenshots/ventanas`, `ventanas-edicion`).
  - No implementado: reordenar botones en «Barra y botones», varias imágenes y pase de diapositivas en Imagen o GIF, moverse entre juegos dentro del widget Últimos juegos, la hora de última apertura de una aplicación y traer al frente una aplicación ya abierta. La barra de D es un indicador de progreso.
  - El editor de widgets mantiene una sola página con los pasos como guía, no tres pantallas separadas, ni miniaturas de cada estilo.
  - Fallaban antes de estos cambios: `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform`, `ShelfTests.LayoutKeepsRealSizesAndSharesWidthAndHeight` y `MetadataTests.ExpandedDetailsReadLegacyJson…`.
- **Bloqueos** Discogs sin una clave válida (P-MUS-01, P-VIN-01). No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas** `Test.ps1 -Filter "GridRedesign"`: 19 de 19 y regresión con mando. `GridGallery.ps1 -WindowsOnly` y `-EditWindowsOnly` revisadas.
- **Siguiente tarea** Esperar al usuario: el aspecto propio del buscador y las opciones del juego en el Librero y la XMB.
