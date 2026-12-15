# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-15)** Cuadrícula. La presentación se desvanece sobre el fondo personalizado. El fondo del juego usa la misma imagen teñida en toda la pantalla y evita la franja horizontal al comienzo de los iconos.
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
  - Compilación correcta, 32/32 pruebas .NET de Cuadrícula, Librero, colecciones, XMB y atajos, comprobación del motor y regresión con mando simulado completadas. Godot mostró el aviso conocido `0xC0000409` al salir después de completar la regresión.
  - `build/portable-36ba1dcd/ProjectLauncher.exe` superó las comprobaciones de motor, arranque y mando simulado. El portable también mostró el aviso de cierre después de completar la regresión.
  - Verificación visual del degradado en ventana real con `GridGallery.ps1 -BackgroundBlendOnly`. Dos capturas en `build/screenshots/grid-image-blend` con fondos personalizados y del juego.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
