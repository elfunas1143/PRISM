# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-16)** Hora oscura, Niebla y Joya preciosa se añadieron a los dos relojes. Cada estilo tiene cuatro diseños en un selector secundario. La configuración queda en el JSON de cada widget, con valores iniciales para los relojes existentes. Los intervalos locales cambian la variante visible sin reescribir la elegida. El arte, las figuras y la estática se generan sin recursos de los juegos ni descargas.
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
  - Compilación de desarrollo correcta, 49/49 pruebas .NET de Cuadrícula, colecciones, Librero, perfiles, migración y respaldos. Pasaron la comprobación del motor y el mando simulado, incluidas las variantes de Calendario SEES y Punto de guardado. Godot registró el aviso conocido `0xC0000409` al cerrar la regresión.
  - `GridGallery.ps1 -ClockThemesOnly` mostró los 24 diseños y el editor Linterna. La ventana real comprobó la activación de la estática y su pausa al suspender el renderizado. Capturas en `build/screenshots/grid-clock-themes/`.
  - Portable aplazado por petición del usuario.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
