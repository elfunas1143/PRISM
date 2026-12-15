# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-15)** Edición en vivo en Cuadrícula, Librero y XMB desde F4, pulsación larga de Opciones o lápiz. Diseños JSON por perfil e interfaz, historial y copias. Corregido el audio de navegación con el ratón y con la confirmación silenciada. Tres efectos de MaXMB en build/personal-xmb, fuera de Git. Package.ps1 los copia al portable personal. Ver LICENSING.md antes de distribuir.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno en curso. Portable verificado en `build/portable-dcbffaab/ProjectLauncher.exe`.
- **Sin verificar:**
  - Edición con mando físico y escucha por altavoces. La colocación de adornos del Librero se guía por superficies aproximadas. Al exportar un diseño se conservan rutas locales, no se copian imágenes.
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
  - 34/34 pruebas filtradas de diseño, cuadrícula, librero, XMB, audio y controles. Motor y regresión con mando simulado correctos en desarrollo y en el portable. Pico de navegación XMB 0,0538 en el bus de interfaz. Los tres OGG coinciden por hash con los del portable.
  - Se registran errores de foco y desplazamiento y avisos de recursos al salir. Sigue el cierre `0xC0000409` del controlador AMD.
- **Siguiente tarea** Esperar las indicaciones del usuario.
