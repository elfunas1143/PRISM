# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-14): banda sonora externa, páginas de importación y tornamesa.** La banda sonora externa elige el tipo de obra (Videojuego, Película, Serie, Anime, Otra obra; `WikidataGameReleases.SuggestWorksAsync`/`IsWork`), con aviso centrado e imagen (portada de Wikipedia o Commons). Cada opción de Importación manual es una página estilo PS5 (`ShowImport`, `ShowStoreImport`, `PageFormField`). Las canciones de la tornamesa del Librero dan la vuelta. Antes: imagen del juego, Volver a los menús anteriores de YouTube, información emergente sin oscurecer (`IsTooltip`).
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno. El portable verificado está en `build/portable-41866d68/ProjectLauncher.exe`.
- **Sin verificar:**
  - Captura `pages` con red real: Akira (Película) muestra su póster. Wikimedia puede limitar ráfagas de peticiones (429); la imagen reintenta una vez.
  - `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform` falla también antes de estos cambios.
  - El panel de tráilers y las páginas nuevas no se han probado en la aplicación real con la biblioteca del usuario; Buscar vídeos y Buscar banda sonora no salen en las capturas (necesitan YouTube).
  - `MetadataTests.ExpandedDetailsReadLegacyJsonAndPreserveAnExplicitClearThroughApprovalAndBackup` falla también antes de estos cambios (`table physical_preferences already exists`).
  - El arreglo de Steam no se ha probado con un juego real de Steam.
  - Los argumentos de los emuladores no se han probado con los emuladores instalados.
  - Las medidas de las cajas retro son aproximadas.
- **Bloqueos:**
  - Discogs y Fanart.tv siguen sin probarse con claves válidas (P-MUS-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas:**
  - `VideoTests` y `SoundtrackTests`: 36 de 36; la regresión con mando pasa.
  - La regresión con mando pasa.
  - Sigue el cierre `0xC0000409` del controlador AMD.
- **Siguiente tarea:** esperar los errores o cambios que comunique el usuario.
