# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-16)** Biboo Clock y Pebble Clock usan ocho recortes PNG de las cinco ilustraciones indicadas por el usuario. Los originales y los recortes se guardaron en `build/clock-art-sources` y `build/personal-clock-art`. El cargador conserva las proporciones y lee los archivos localmente. Una instalación independiente busca `personal-clock-art` junto al ejecutable. El empaquetado sigue aplazado.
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
  - Compilación de desarrollo y 49/49 pruebas .NET de Cuadrícula, colecciones, Librero, perfiles, migración y respaldos. Pasaron la comprobación del motor y la regresión con mando simulado.
  - `GridGallery.ps1 -ClockCharactersOnly` verificó la transparencia de los ocho PNG, la selección de madrugada, las dos variantes en cada reloj y la vista previa en todos los tamaños. Capturas en `build/screenshots/grid-clock-characters/`.
  - Portable aplazado por petición del usuario.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
