# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-15)** Biblioteca. Al iniciar se retiran los juegos locales cuyo archivo falta, se eliminan sus imágenes propias y se conservan las estadísticas. Steam y Epic mantienen la ficha y la acción de instalar. Las opciones del juego permiten ocultar y eliminar con exclusión opcional. El menú Biblioteca de juegos permite ver los ocultos y quitar exclusiones.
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
  - Compilación correcta y 72/72 pruebas .NET de biblioteca, Steam, Epic, lanzamiento y copias de seguridad. Comprobación del motor y regresión con mando simulado completadas. Godot mostró el aviso conocido `0xC0000409` al salir después de la regresión.
  - Segunda comprobación de Steam, Epic y lanzamiento con 17/17 pruebas, incluidas las dos URI de instalación.
  - `build/portable-caab88ca/ProjectLauncher.exe` superó las comprobaciones de motor, arranque y mando simulado. Al salir, el portable mostró el aviso conocido `0xC0000409` después de completar la regresión.
  - Verificación en ventana real con `GridGallery.ps1 -LibraryVisibilityOnly`. Capturas de la confirmación de eliminación y del interruptor de ocultos en `build/screenshots/library-visibility`.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
