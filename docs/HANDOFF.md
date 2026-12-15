# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-15)** Widgets de imagen de la Cuadrícula. Se corrigió la vista previa de JPEG, se añadieron JPE, JFIF, SVG y TGA, y se amplió a 2048 píxeles el límite de las texturas de los widgets. Las imágenes y los GIF transparentes se ajustan enteros sobre el color o degradado de la Cuadrícula, igual que los iconos de los juegos.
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
  - Se reprodujo en la versión anterior el fallo de la vista previa de un archivo `.JPEG`.
  - Compilación correcta y 48/48 pruebas .NET de Cuadrícula, GIF, Librero, XMB y música. La comprobación del motor y la regresión con mando simulado pasaron. Godot mostró el aviso conocido `0xC0000409` al salir.
  - `GridGallery.ps1 -WidgetImagesOnly` verificó en ventana real el JPEG y el SVG transparente. Las capturas están en `build/screenshots/widget-images`.
  - `build/portable-52640115/ProjectLauncher.exe` superó motor, arranque y mando simulado. Volvió a aparecer el aviso conocido `0xC0000409` al salir tras completar las comprobaciones.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
