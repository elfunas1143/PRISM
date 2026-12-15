# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-15)** Cuadrícula: panel «Editar interfaz» por categorías (LB/RB, Guardar/Descartar), fondo Tema/Degradado/Sólido con HEX e imagen teñida, formato Logotipo sobre captura, carpetas solo manuales con apertura general, colecciones con juegos añadidos a mano, botón Tráiler en la presentación, modo edición tipo teléfono (mantener Start) y editor de widgets con vista previa. Librero y XMB conservan su lista de opciones con el nombre «Editar interfaz».
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar** Los cambios de la sesión anterior quedaron confirmados. Claude alcanzó el límite antes de empezar los tres ajustes siguientes.
- **Sin verificar:**
  - El modo edición y el panel no se han probado con mando físico ni con la biblioteca real del usuario; las animaciones solo se han visto en capturas fijas.
  - Librero y XMB solo se han comprobado por compilación y por la regresión de la Cuadrícula; su panel propio está pendiente de que el usuario lo rediseñe.
  - `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform` y `MetadataTests.ExpandedDetailsReadLegacyJsonAndPreserveAnExplicitClearThroughApprovalAndBackup` fallan también antes de estos cambios.
  - Steam, los argumentos de emuladores y las medidas de las cajas retro siguen sin probarse con datos reales.
- **Bloqueos:**
  - Discogs y Fanart.tv siguen sin probarse con claves válidas (P-MUS-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas:**
  - Revisión del 2026-12-15. Compilación correcta, 32/32 pruebas .NET de Cuadrícula, Librero, colecciones, XMB y atajos, comprobación del motor y regresión con mando simulado completadas. Godot salió con el aviso conocido `0xC0000409` después de completar la regresión.
  - Capturas de la sesión anterior en `build/screenshots/grid` (r3-12, r3-15, r3-15b, r3-15c).
- **Siguiente tarea identificada en la sesión anterior** En la Cuadrícula, hacer que Esc vuelva a Todos los juegos desde una colección, añadir un atajo de teclado para el modo edición y corregir la opción de usar una imagen de fondo.
- **Revisión del 2026-12-15** El portable `build/portable-1aab56aa/ProjectLauncher.exe` tiene registros de arranque, motor y regresión con mando simulado completados. Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel también escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
