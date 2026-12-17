# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-16)** Día y noche usa un horario fijo (06:00, 09:00, 18:00 y 21:00) y ya no muestra opciones de hora; los valores guardados antes se ignoran. Tiempo jugado oculta las opciones del juego (nombre, imagen, logotipo y ajustes de imagen) en el modo general. En «Añadir widget», arriba y abajo conservan la columna: antes `SetFocusRows` recibía la primera tarjeta como entrada y cualquier subida a la primera fila acababa en Reloj digital.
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
  - Compilación de desarrollo, 14/14 pruebas .NET de Cuadrícula y regresión con mando sin ventana (incluye la navegación hacia arriba desde Tiempo jugado y la visibilidad de sus opciones).
  - `Package.ps1` exportó `build/portable-a7215722/`. Pasaron el arranque y la regresión con mando del portable. Godot registró el cierre conocido `0xC0000409` después del marcador de éxito.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** Al reconstruir la Cuadrícula, Godot registró intentos de iniciar el temporizador de selección cuando ya estaba fuera del árbol. Por lectura del código, el panel escribe la vista previa en la base de datos antes de pulsar Guardar, por lo que un cierre forzado puede conservar cambios sin confirmar.
