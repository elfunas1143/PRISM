# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-14): tornamesa del Librero.** La tarjeta del álbum ocupa el espacio a su derecha y se apoya cerca del pie (`RenderRecordsPanel`); tras 5 s sin entrada se desvanecen tarjetas e indicaciones (`ShelfIdleClock`, `ShelfIdleSeconds`). «Cambiar color de vinilo» (`ProfilesScreen.VinylColor.cs`: HEX, colores de la portada con `CoverPalette.Swatches`, vista en vivo con `PaintRecord`/`PaintAlbumRecords`, ventana lateral `WindowSideMeta` sin desenfoque, selector libre `VinylColorPicker`, lista de canciones oculta mientras está abierta). Cursor visible en los controles de la tornamesa (botones ya no planos) en el panel, las opciones del vinilo, Música y la XMB; se guarda en `MusicPreferences.VinylColors`. Antes: banda sonora externa, páginas de importación estilo PS5.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno. El portable verificado está en `build/portable-17d509ad/ProjectLauncher.exe`.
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
  - `MusicTests`: 21 de 21; la regresión con mando pasa (incluye tarjeta, inactividad y color en vivo); capturas `records` revisadas.
  - Sigue el cierre `0xC0000409` del controlador AMD.
- **Siguiente tarea:** esperar los errores o cambios que comunique el usuario.
