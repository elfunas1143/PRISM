# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-17)** Librero: relojes 3D y límites de las decoraciones.
  - Hay cinco modelos de reloj (`ShelfClockModel`). El modelo decide el lugar: encima del librero (`ShelfDecorationPlace.Top`) o la pared.
  - La esfera de la Cuadrícula se dibuja en una `SubViewport` (`ShelfClockDial.cs`) y solo se redibuja a la vista. Los modelos están en `ProfilesScreen.ShelfClocks.cs`.
  - `ShelfStore.Places` dice dónde va cada decoración, y una migración rehízo `shelf_decorations` con la columna `clock` (JSON).
  - `Fits` y `Fit` en `ProfilesScreen.Shelf.cs` mantienen cada decoración en su superficie: el frente de la base, la cornisa sin solaparse o la pared visible. Al cargar se recolocan las que sobresalían.
  - Antes, en esta sesión: los pósteres en la pared limitados a lo visible y el editor de decoraciones.
- **Estado** Etapa de revisión y correcciones.
- **Cambios sin terminar** Ninguno.
- **Sin verificar**
  - Los paneles, el modo edición y el editor de decoraciones del Librero no se han probado con mando físico ni con la biblioteca real del usuario; la imagen de un juego no se ha probado con carátulas reales.
  - Los logotipos incluidos redistribuyen marcas y uno CC BY-SA 4.0 (Xbox Series); revisar `docs/LICENSING.md` antes de publicar.
  - `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform` y `MetadataTests.ExpandedDetailsReadLegacyJsonAndPreserveAnExplicitClearThroughApprovalAndBackup` fallaban ya antes.
- **Bloqueos**
  - Discogs y Fanart.tv siguen sin probarse con claves válidas (P-MUS-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas**
  - Pasaron 11/11 pruebas .NET del Librero y la regresión con mando: reloj elegido, de pared y despertador encima del librero, movido, girado y escalado sin salirse.
  - `PhysicalGallery.ps1 -Set clocks` (nueva) guarda cinco capturas en `build/screenshots/clocks/`: el librero de cerca y de lejos, el reloj de pared, una lámina grande dentro de la base y el editor.
  - `-Set wall` y `-Set editpanels` siguen disponibles.
  - La prueba de la regresión «the edit mode reaches the base» comprobaba el pie de controles antes de que se actualizara; ahora espera unos fotogramas.
  - El error «p_node is null» de `ProfilesScreen.Search.cs:80` no es de estos cambios.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** El panel guarda la vista previa en la base de datos antes de pulsar Guardar, igual que el de la Cuadrícula. Si la aplicación se cierra a la fuerza, pueden quedar cambios sin confirmar.
