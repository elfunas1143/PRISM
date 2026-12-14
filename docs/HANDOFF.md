# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-14): panel de tráilers del televisor del Librero.**
  - Confirmar en la tele abre a la derecha `ShelfTelevisionTrailers` con todos los vídeos de los juegos de la biblioteca (`GameVideoStore.All()`, el último añadido primero) y el botón `ShelfTelevisionAddTrailer`, que abre `ShowTrailerGamePicker` y después `ShowVideoSearch`; al volver, `ShowShelf(..., trailers: true)` reabre la tele con el panel.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno. El portable verificado está en `build/portable-8230d4b1/ProjectLauncher.exe`.
- **Sin verificar:**
  - El panel de tráilers no se ha probado en la aplicación real con la biblioteca del usuario.
  - El arreglo de Steam no se ha probado con un juego real de Steam.
  - Los argumentos de los emuladores no se han probado con los emuladores instalados.
  - Las medidas de las cajas retro son aproximadas.
- **Bloqueos:**
  - Discogs y Fanart.tv siguen sin probarse con claves válidas (P-MUS-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas:**
  - `VideoTests`: 36 de 36.
  - La regresión con mando pasa.
  - Sigue el cierre `0xC0000409` del controlador AMD.
- **Siguiente tarea:** esperar los errores o cambios que comunique el usuario.
