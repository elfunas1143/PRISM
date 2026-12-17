# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-16)** Los relojes digital y analógico pueden restablecer el estilo activo desde su editor. «Añadir widget» abre con la primera tarjeta seleccionada y los cambios de opciones devuelven el foco al control que los provocó. El contador CRT usa un solo trazado de las cifras como base de su resplandor y aberración cromática.
- **Estado** Etapa de revisión y correcciones.
- **Cambios sin terminar** Ninguno.
- **Sin verificar**
  - La personalización se comprobó con los ajustes representativos de la galería y el selector. Queda pendiente combinar manualmente todos los ajustes. El widget no se ha probado con mando físico ni con la biblioteca real del usuario.
  - Librero y XMB se han comprobado por compilación y por la regresión general. Su panel propio está pendiente de que el usuario lo rediseñe.
  - `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform` y `MetadataTests.ExpandedDetailsReadLegacyJsonAndPreserveAnExplicitClearThroughApprovalAndBackup` fallan también antes de estos cambios.
  - La apertura de los instaladores de Steam y Epic se verificó con pruebas de las URI, sin abrir los clientes reales. Los argumentos de emuladores y las medidas de las cajas retro siguen sin probarse con datos reales.
- **Bloqueos**
  - Discogs y Fanart.tv siguen sin probarse con claves válidas (P-MUS-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas**
  - Compilación de desarrollo, 14/14 pruebas .NET de Cuadrícula, motor y regresión general con teclado y mando simulados. Se comprobó el foco inicial, la aparición de opciones y el restablecimiento de ambos relojes.
  - `GridGallery.ps1 -PlayTimeEditorOnly` comprobó el CRT en 2 × 1 con resplandor y aberración al máximo y el botón de restablecimiento del reloj digital. Las capturas están en `build/screenshots/widget-editor-focus-crt/`.
  - `Package.ps1` exportó `build/portable-b67efe5b/`. Pasaron las comprobaciones de arranque, motor, ilustraciones locales y mando simulado. Godot registró el cierre conocido `0xC0000409` después del marcador de éxito del mando.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
