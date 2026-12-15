# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-15)** Revertido el rediseño del editor de Cuadrícula, Librero y XMB. Se recuperó el acceso por «Opciones de…» del menú lateral. Se conservó la corrección de audio de XMB y sus efectos personales en build/personal-xmb. Ver LICENSING.md antes de distribuir.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar** Ninguno. Portable verificado en `build/portable-7bfbb635/ProjectLauncher.exe`.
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
  - 31/31 pruebas filtradas de Cuadrícula, Librero, XMB, audio y controles. Motor y mando simulado correctos en desarrollo y portable. Los tres OGG del portable coinciden por hash. Sin escucha por altavoces ni mando físico.
  - Sigue el cierre `0xC0000409` del controlador AMD.
- **Siguiente tarea** Esperar las indicaciones del usuario.
