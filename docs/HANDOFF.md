# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-14): imagen del juego, Volver y información emergente.** La tarjeta de la banda sonora externa carga una imagen del juego (`WikidataGameReleases.ImageAsync`: portada del artículo de Wikipedia en inglés, si no la imagen o el logotipo de Wikidata en Commons). Botones «Bandas sonoras» y «Banda sonora externa». Volver en Importar desde YouTube, Bandas sonoras, Pegar un enlace y las listas lleva al menú anterior (`BackToPreviousWindow`). La información emergente al pasar el ratón ya no cuenta como ventana (`IsTooltip`): no oscurece ni desenfoca. Antes: páginas estilo PS5 (`BeginUniversalPage`).
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno. El portable verificado está en `build/portable-280ed3eb/ProjectLauncher.exe`.
- **Sin verificar:**
  - La imagen del juego no se ha visto cargada en la aplicación: Wikimedia limitó las peticiones de este equipo (429) durante las pruebas; la cadena se comprobó a mano antes (Alien: Isolation) y los analizadores tienen pruebas.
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
