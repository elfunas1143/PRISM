# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-16)** El indicador AM/PM ocupa una línea propia en Hora oscura, Niebla y Joya preciosa, incluido Calendario SEES en 2×1. En Punto de guardado el indicador se acerca a la hora según el tamaño de los números. Al ocultar la fecha en Calendario SEES, el fondo oscuro ocupa todo el widget para mantener el contraste con la hora centrada.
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
  - `GridGallery.ps1 -ClockThemesOnly` comprobó los relojes temáticos en una ventana de Godot. La captura digital muestra el formato de 12 horas con segundos y Calendario SEES en 2×1. Capturas en `build/screenshots/grid-clock-periods/`.
  - Portable generado desde `daa7e5b` en `build/ProjectLauncher-portable-d6427c27.zip`. El ejecutable superó el arranque, la comprobación del motor, la carga de los cinco PNG y la regresión con mando simulado. Godot registró el aviso conocido `0xC0000409` al cerrar después de la prueba. Se verificaron los 1148 archivos del ZIP con SHA-256.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
