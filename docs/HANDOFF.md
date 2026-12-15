# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-15)** Cuadrícula. Esc o Atrás vuelve de una colección a Todos los juegos y F4 entra al modo edición. La imagen personalizada se elige con Explorar y se valida antes de previsualizarse. El fondo del juego admite carátulas e iconos como alternativas al arte panorámico.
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
  - Compilación correcta, 32/32 pruebas .NET de Cuadrícula, Librero, colecciones, XMB y atajos, comprobación del motor y regresión con mando simulado completadas. La regresión comprueba Esc y F4 en una colección, la importación de un PNG desde el explorador, su vista previa antes de guardar y el fondo de un juego con carátula.
  - `build/portable-bf741ca8/ProjectLauncher.exe` superó las comprobaciones de motor, arranque y mando simulado. Tanto en el proyecto como en el portable, Godot salió con el aviso conocido `0xC0000409` después de completar la regresión.
  - Capturas de la sesión anterior en `build/screenshots/grid` (r3-12, r3-15, r3-15b, r3-15c).
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
