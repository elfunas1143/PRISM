# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-17)** «Editar interfaz» del Librero y de la XMB funciona como el de la Cuadrícula: una ventana por categorías (LB/RB o Q/E), cambios en vivo, Guardar/Descartar y pregunta al salir con cambios. Librero: panel de nogal y latón a la izquierda con la habitación a la vista; categorías Estantes, Sala, Luz, Vinilos, Televisor y Decorar, y la cámara va a lo que se edita. XMB: banda negra a toda altura en el borde derecho, como el menú de opciones de PS3; categorías Tema, Fondo, Juegos, Logotipos y Colecciones. Las listas de opciones antiguas de ambas interfaces se retiraron (las opciones de cada juego se conservan). También se corrigió que la limpieza de medios borrara la textura propia del mueble del televisor.
- **Estado** Etapa de revisión y correcciones.
- **Cambios sin terminar** Ninguno.
- **Sin verificar**
  - Los paneles no se han probado con mando físico ni con la biblioteca real del usuario. La Cuadrícula sigue sin una combinación manual de todos sus ajustes.
  - `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform` y `MetadataTests.ExpandedDetailsReadLegacyJsonAndPreserveAnExplicitClearThroughApprovalAndBackup` fallan también antes de estos cambios.
  - La apertura de los instaladores de Steam y Epic se verificó con pruebas de las URI, sin abrir los clientes reales. Los argumentos de emuladores y las medidas de las cajas retro siguen sin probarse con datos reales.
- **Bloqueos**
  - Discogs y Fanart.tv siguen sin probarse con claves válidas (P-MUS-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas**
  - Pasaron 16/16 pruebas .NET de Librero y XMB, incluida la nueva de la textura del mueble del televisor, y la regresión con mando sin ventana. La regresión recorre los paneles nuevos: pestañas, colores, texturas, imagen de fondo, Descartar, colecciones y movimiento de estante.
  - `PhysicalGallery.ps1 -Set editpanels` guarda dos capturas en `build/screenshots/editpanels/`. En un intento Godot perdió el dispositivo Vulkan (fallo del controlador); al repetirlo terminó bien.
  - `Package.ps1` exportó `build/portable-569e961e/`. Pasaron el arranque y la regresión con mando del portable; Godot registró el cierre conocido `0xC0000409` después del marcador de éxito.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** El panel guarda la vista previa en la base de datos antes de pulsar Guardar, igual que el de la Cuadrícula. Si la aplicación se cierra a la fuerza, pueden quedar cambios sin confirmar.
