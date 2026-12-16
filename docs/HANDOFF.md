# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-16)** El reloj analógico de la Cuadrícula ofrece 16 estilos con ajustes guardados por widget, segundero discreto o continuo, fecha en los estilos compatibles y tic-tac optativo. La migración conserva la posición de los relojes previos y aplica Clásico si faltan ajustes.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar** Ninguno.
- **Sin verificar:**
  - El modo edición y el panel no se han probado con mando físico ni con la biblioteca real del usuario; las animaciones solo se han visto en capturas fijas.
  - Librero y XMB solo se han comprobado por compilación y por la regresión de la Cuadrícula; su panel propio está pendiente de que el usuario lo rediseñe.
  - `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform` y `MetadataTests.ExpandedDetailsReadLegacyJsonAndPreserveAnExplicitClearThroughApprovalAndBackup` fallan también antes de estos cambios.
  - La apertura de los instaladores de Steam y Epic se verificó con pruebas de las URI, sin abrir los clientes reales. Los argumentos de emuladores y las medidas de las cajas retro siguen sin probarse con datos reales.
- **Bloqueos:**
  - Discogs y Fanart.tv siguen sin probarse con claves válidas (P-MUS-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas:**
  - Compilación de desarrollo correcta, 48/48 pruebas .NET de Cuadrícula, colecciones, Librero, perfiles, migración y respaldos. Pasaron la comprobación del motor y el mando simulado con edición y persistencia del analógico. Godot registró el aviso conocido `0xC0000409` al cerrar la regresión.
  - `GridGallery.ps1 -AnalogClocksOnly` mostró los 16 diseños, la vista previa de Glassmorphism y verificó que el tic-tac se envía al bus de la interfaz al activarlo. Capturas en `build/screenshots/grid-analog-clocks/`.
  - Portable aplazado por petición del usuario.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
