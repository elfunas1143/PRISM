# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-16)** En la presentación de la Cuadrícula, el logotipo o título baja hasta la fila de datos y «Tráiler», cerca de la primera fila de juegos. La caja o el folleto 3D sale debajo del reloj con la entrada y el giro compartidos con XMB. Movimiento reducido mantiene el modelo fijo.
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
  - Compilación correcta, 61/61 pruebas .NET de Cuadrícula, XMB, vídeo y formatos físicos. Pasaron la comprobación del motor y la regresión con mando simulado, incluido el acceso al tráiler y la auditoría de foco.
  - `GridGallery.ps1 -PresentationRowOnly` verificó en ventana real la fila de datos y tráiler, el logotipo y la rotación de la caja debajo del reloj. Captura en `build/screenshots/grid-presentation-row`.
  - `build/portable-3cb7529e/ProjectLauncher.exe` superó las comprobaciones de motor, arranque y mando simulado. Se registró el aviso conocido `0xC0000409` al cerrar tras completar la prueba.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
