# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-16)** El widget Tiempo jugado de la Cuadrícula admite 13 estilos estáticos, 18 variantes y los tamaños 1 × 1, 2 × 1 y 2 × 2. Guarda la configuración por instancia y usa los intervalos observados de la biblioteca del perfil. El selector de juegos usa el arte almacenado y admite juegos sin instalar.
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
  - Compilación de desarrollo, 14/14 pruebas .NET de Cuadrícula, comprobación del motor y regresión con mando simulado. Incluye mover el foco por los estilos, elegir un juego y confirmar. Godot registró el cierre conocido `0xC0000409` después del marcador de éxito.
  - `GridGallery.ps1 -PlayTimeOnly` dibujó los 13 estilos y 18 variantes en sus tres tamaños, verificó el arte local y el flujo de búsqueda, cancelación y persistencia de un juego sin instalar. Las cinco capturas están en `build/screenshots/grid-play-time/`.
  - `build/portable-1737ec80/` contiene el ejecutable exportado y comprobado con `Package.ps1`. Pasaron el motor, el inicio, la carga de las ilustraciones locales y la regresión con mando. El cierre conocido `0xC0000409` se registró después del marcador de éxito del mando.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
