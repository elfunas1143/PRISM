# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-17)** Librero: «Último juego» y «Tiempo jugado» como objetos de la habitación.
  - `ShelfWidgetLook` (núcleo, columna `look` en JSON de `shelf_decorations`, nueva migración) guarda el modelo (`ShelfLastGameModel`, `ShelfPlayTimeModel`), el número de cajas y el `GridPlayTime` del contador. El modelo decide el lugar (`PlaceFor`); las que estaban en la pared pasaron a la base.
  - `ProfilesScreen.ShelfWidgets.cs` construye la placa de latón, el expositor con las cajas reales (`BuildPhysicalModel`) y los contadores; `ShelfPlayTimeDial.cs` dibuja la cara de la Cuadrícula en una `SubViewport`.
  - En `ProfilesScreen.Shelf.cs`: `atTop`/`topCursor`/`showcasePart` (arriba desde el estante superior), `RenderPiecePanel`, `UsePiece` (jugar o estadísticas), `Showcase`, y `ShelfSessionWatch` (cada 2 s) reconstruye los widgets cuando cambia la última partida. El ajuste al cargar ahora recoloca de una en una.
  - Antes, en esta sesión: relojes 3D, límites de las decoraciones, pósteres en la pared y el editor de decoraciones.
- **Estado** Etapa de revisión y correcciones.
- **Cambios sin terminar** Ninguno.
- **Sin verificar**
  - Los paneles, el modo edición y el editor de decoraciones del Librero no se han probado con mando físico ni con la biblioteca real del usuario; la imagen de un juego no se ha probado con carátulas reales. Jugar desde el expositor y la actualización al terminar una partida real no se han probado con un juego real.
  - Los logotipos incluidos redistribuyen marcas y uno CC BY-SA 4.0 (Xbox Series); revisar `docs/LICENSING.md` antes de publicar.
  - `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform` y `MetadataTests.ExpandedDetailsReadLegacyJsonAndPreserveAnExplicitClearThroughApprovalAndBackup` fallaban ya antes.
- **Bloqueos**
  - Discogs y Fanart.tv siguen sin probarse con claves válidas (P-MUS-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas**
  - Pasaron 11/11 pruebas .NET del Librero (con lugares y opciones de los nuevos modelos) y la regresión con mando: expositor de tres cajas, contador, periódico, placa y pantalla elegidos en el editor; arriba desde el estante superior selecciona la caja del último juego.
  - `PhysicalGallery.ps1 -Set widgets` (nueva) guarda cinco capturas en `build/screenshots/widgets/`: el expositor, los contadores, el periódico en la pared, las placas y el editor.
  - `-Set clocks`, `-Set wall` y `-Set editpanels` siguen disponibles.
  - El error «p_node is null» de `ProfilesScreen.Search.cs:80` no es de estos cambios.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** El panel guarda la vista previa en la base de datos antes de pulsar Guardar, igual que el de la Cuadrícula. Si la aplicación se cierra a la fuerza, pueden quedar cambios sin confirmar.
