# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-15): avatares de personajes.** 500 WebP en 18 filas, 14,09 MiB. Se conservaron las 307 claves anteriores (197 fuentes nuevas y 110 recortes nuevos del original) y se añadieron 193 imágenes. Encuadres en tools/avatars/sources.json. Hololive usa 76 imágenes de la web oficial de COVER (PNG o WebP) y 10 ilustraciones de otras fuentes, incluidas las de integrantes retiradas. La colección de Bijou sigue separada y comparte un retrato.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno. El portable verificado está en `build/portable-8dafbc8b/ProjectLauncher.exe`.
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
  - CharacterAvatarTests 4/4, motor y regresión con mando simulado en desarrollo y portable correctos. Se recorren las 18 filas. Verificadas 500 imágenes decodificables e idénticas en el portable. Tres capturas revisadas en build/screenshots/avatars500. Sin prueba manual con mando físico.
  - Sigue el cierre `0xC0000409` del controlador AMD.
- **Siguiente tarea:** esperar los errores o cambios que comunique el usuario.
