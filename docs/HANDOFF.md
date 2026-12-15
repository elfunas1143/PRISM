# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-15)** Cuadrícula. Los elementos levantados siguen visibles al pasar de página y el contorno sigue el espacio que ocuparán. El modo edición conserva la selección del widget. La ventana de carpeta permite marcar juegos con cruces y moverlos al inicio. El editor mantiene fija la vista previa y abre la elección de música en una ventana propia.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar** Ninguno.
- **Sin verificar:**
  - El modo edición y el panel no se han probado con mando físico ni con la biblioteca real del usuario; las animaciones solo se han visto en capturas fijas.
  - Librero y XMB solo se han comprobado por compilación y por la regresión de la Cuadrícula; su panel propio está pendiente de que el usuario lo rediseñe.
  - `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform` y `MetadataTests.ExpandedDetailsReadLegacyJsonAndPreserveAnExplicitClearThroughApprovalAndBackup` fallan también antes de estos cambios.
  - Steam, los argumentos de emuladores y las medidas de las cajas retro siguen sin probarse con datos reales.
- **Bloqueos:**
  - Discogs y Fanart.tv siguen sin probarse con claves válidas (P-MUS-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas:**
  - Compilación correcta, 53/53 pruebas .NET de Cuadrícula, Librero, colecciones, XMB, atajos y música local, comprobación del motor y regresión con mando simulado completadas. Se comprobó el cambio de página con un juego levantado, la selección del widget, la extracción a la primera casilla, la vista previa grande y el selector de álbum. Godot mostró el aviso conocido `0xC0000409` al salir después de la regresión.
  - `build/portable-9bf3c227/ProjectLauncher.exe` superó las comprobaciones de motor, arranque y mando simulado. El portable también mostró el aviso de cierre después de completar la regresión.
  - Verificación en ventana real con `GridGallery.ps1 -EditingChangesOnly`. Capturas de la vista previa grande y del modo de extracción en `build/screenshots/grid-editing`.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
