# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-16)** El editor de widgets toma la posición visible de la opción antes de reconstruir sus controles y la recupera cuando termina el nuevo diseño. En la galería, la versión anterior desplazaba la tarjeta de Reloj analógico de 68 a −164 píxeles dentro del panel al elegirla.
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
  - Compilación de desarrollo, 14/14 pruebas .NET de Cuadrícula y comprobación del motor.
  - `GridGallery.ps1 -WidgetScrollOnly` comprobó el foco y la posición vertical al cambiar tarjetas de widget, el estilo y la variante del reloj analógico y el alcance de Tiempo jugado. Las dos capturas están en `build/screenshots/widget-scroll/`.
  - `Package.ps1` exportó `build/portable-b5d25ec5/`. Pasaron el arranque, el motor, las ilustraciones locales y la regresión con mando simulado. Godot registró el cierre conocido `0xC0000409` después del marcador de éxito.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
