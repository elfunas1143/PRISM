# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-15)** XMB sin menú de sonidos. Tres efectos de navegación de MaXMB en build/personal-xmb, fuera de Git. Package.ps1 los copia al portable personal. Ver LICENSING.md antes de distribuir.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno. El portable verificado está en `build/portable-dc60019d/ProjectLauncher.exe`.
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
  - XmbTests y AudioAndNotificationTests 11/11, motor y mando simulado correctos en desarrollo y portable. Godot decodifica los tres OGG y sus hashes coinciden en el portable. Sin escucha ni mando físico.
  - Sigue el cierre `0xC0000409` del controlador AMD.
- **Siguiente tarea** El rediseño de edición de las tres interfaces espera aprobación del usuario.
