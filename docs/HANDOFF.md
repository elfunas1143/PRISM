# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-15)** La presentación de la Cuadrícula usa el logotipo en lugar del título cuando está disponible. El nombre sigue disponible para lectores de pantalla, también en las carpetas expandidas. Ajustes y la ficha del juego desmarcan las categorías o pestañas anteriores al cambiar el foco.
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
  - Se reprodujo en la versión anterior que Ajustes dejaba marcada la categoría anterior al navegar.
  - Compilación correcta y 56/56 pruebas .NET de Cuadrícula, controles, Ajustes, recursos y metadatos. Se excluyó el fallo previo de metadatos indicado arriba. Pasaron la comprobación del motor y la regresión con mando simulado.
  - `GridGallery.ps1 -TitleAndSelectionOnly` verificó en ventana real la presentación con logotipo y que Ajustes solo marca la categoría activa. Las dos capturas están en `build/screenshots/title-selection`.
  - `build/portable-6f574323/ProjectLauncher.exe` superó las comprobaciones de motor, arranque y mando simulado, incluida la comprobación de accesibilidad de la carpeta expandida. Godot volvió a mostrar el aviso conocido `0xC0000409` al salir.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
