# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-16)** Widgets de la Cuadrícula: el acceso a una aplicación muestra su icono original a toda la casilla con insignia de aplicación; el de música elige álbum, canción o lista (con Canciones favoritas y Descargadas) en una ventana con búsqueda; nuevo widget «Juego aleatorio» (tipo 8, migración que reconstruye `grid_widgets` y `grid_cells`) que baraja fondos, se detiene en un juego al azar con confeti y lo juega al confirmar de nuevo. Antes: horario fijo de Día y noche, opciones de juego de Tiempo jugado y columnas del selector de widgets.
- **Estado** Etapa de revisión y correcciones.
- **Cambios sin terminar** Ninguno.
- **Sin verificar**
  - La personalización se comprobó con los ajustes representativos de la galería y el selector. Queda pendiente combinar manualmente todos los ajustes. El widget no se ha probado con mando físico ni con la biblioteca real del usuario.
  - Librero y XMB se han comprobado por compilación y por la regresión general. Su panel propio está pendiente de que el usuario lo rediseñe.
  - `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform` y `MetadataTests.ExpandedDetailsReadLegacyJsonAndPreserveAnExplicitClearThroughApprovalAndBackup` fallan también antes de estos cambios.
  - La apertura de los instaladores de Steam y Epic se verificó con pruebas de las URI, sin abrir los clientes reales. Los argumentos de emuladores y las medidas de las cajas retro siguen sin probarse con datos reales.
- **Bloqueos**
  - Discogs y Fanart.tv siguen sin probarse con claves válidas (P-MUS-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas**
  - 15/15 pruebas .NET de Cuadrícula, 24 con `DataLocationTests` y 35 con `MusicTests`, y la regresión con mando sin ventana (barajado, confeti y olvido de la elección, canción y lista Descargadas, icono e insignia de aplicación). `YouTubeMusicTests.SoundtracksAlreadyAssociated…` sigue fallando como antes.
  - `GridGallery.ps1` completa en `build/screenshots/widgets-2026-12-16/` (`r3-08` y `r3-08b-random-game`).
  - `Package.ps1` exportó `build/portable-8e3d098d/` con estos cambios. Pasaron el arranque y la regresión con mando del portable; Godot registró el cierre conocido `0xC0000409` después del marcador de éxito.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
