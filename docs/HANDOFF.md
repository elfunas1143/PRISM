# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-17)** Librero: vuelven los pósteres en la pared, limitados a lo que la sala muestra. `WallViews` en `ProfilesScreen.Shelf.cs` calcula, para las vistas del televisor, del librero (por estantes y base), de los vinilos y de la tornamesa con el zoom más lejano, el rectángulo de pared en el encuadre menos lo que tapan los muebles. `Frame` es el encuadre de la cámara, compartido con `Render`. `WallFits` y `FitOnWall` validan y recolocan. El editor tiene «Lugar» (base o pared). Antes, en esta misma sesión: editor de decoraciones con acabados, imagen de un juego, tamaños, GIF a la vista y pegado.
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
  - Pasaron 11/11 pruebas .NET del Librero y la regresión con mando, con un póster nuevo en la pared y su tope superior.
  - `PhysicalGallery.ps1 -Set wall` (nueva) guarda cinco capturas en `build/screenshots/wall/`: el librero, su estante superior, el televisor, los vinilos y la tornamesa con el zoom más lejano. Los pósteres se colocan desde fuera de cada esquina de la pared y quedan en el sitio visible más cercano.
  - `PhysicalGallery.ps1 -Set editpanels` guarda ocho capturas en `build/screenshots/editpanels/`.
  - La prueba con mando del portable falló una vez en «the edit mode reaches the base» y pasó al repetirla con el mismo ejecutable: es intermitente y no se ha investigado. El error «p_node is null» de `ProfilesScreen.Search.cs:80` tampoco es de estos cambios.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** El panel guarda la vista previa en la base de datos antes de pulsar Guardar, igual que el de la Cuadrícula. Si la aplicación se cierra a la fuerza, pueden quedar cambios sin confirmar.
