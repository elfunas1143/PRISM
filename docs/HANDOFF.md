# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-16)** Tiempo jugado usa la misma fila «Estilo» con flechas laterales que el editor de los relojes. Al recorrer sus 13 estilos, el foco queda en esa fila y se actualizan la vista previa y los ajustes en el mismo panel.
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
  - Compilación de desarrollo, 14/14 pruebas .NET de Cuadrícula y comprobación del motor con datos aislados.
  - `GridGallery.ps1 -PlayTimeEditorOnly` recorrió los 13 estilos en el mismo editor y comprobó la búsqueda, cancelación y persistencia de un juego sin instalar. La captura está en `build/screenshots/grid-play-time-editor/editor-tiempo-jugado.jpg`.
  - `Package.ps1` exportó `build/portable-fb57668b/`. Pasaron las comprobaciones de arranque, motor, ilustraciones locales y mando simulado. La regresión comprobó el foco al cambiar de estilo hacia ambos lados y el guardado. Godot registró el cierre conocido `0xC0000409` tras el marcador de éxito.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
