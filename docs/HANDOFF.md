# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-16)** Se retiraron la estática de radio y el tic-tac de los relojes de la Cuadrícula. Los ajustes de sonido antiguos se descartan al leer o guardar el reloj. Holográfico y Glassmorphism recuperaron el marco blanco alrededor del interior translúcido.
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
  - Compilación de desarrollo, 12/12 pruebas .NET de Cuadrícula, comprobación del motor y regresión con mando simulado.
  - `GridGallery.ps1 -AnalogClocksOnly` y `-ClockThemesOnly` comprueban la retirada de los sonidos en ventana real. Capturas en `build/screenshots/grid-clock-frames/` y `build/screenshots/grid-clock-silent/`.
  - El último portable comprobado está en `build/portable-d6427c27/`, generado desde `daa7e5b`. Los portables nuevos se entregan en su carpeta con el ejecutable listo para abrir, sin ZIP, y se generan cuando el usuario los pide.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
