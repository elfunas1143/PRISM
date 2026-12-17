# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-17)** Librero: editor de decoraciones como el de widgets de la Cuadrícula (`ProfilesScreen.ShelfDecorationEditor.cs`), con vista previa en la propia base; imagen de un archivo (explorador propio, con SVG y TGA) o del logotipo, la carátula o el icono de un juego; acabados sticker troquelado, lámina enmarcada y sin borde (`ShelfDecorationLook.cs`, columna `finish` en `shelf_decorations`); tamaños pequeño, mediano y grande; GIF que solo avanzan a la vista; la decoración que se coloca queda levantada y se pega al soltarla. Opciones al colocar y «Cambiar imagen, acabado y tamaño» del menú del modo edición en la base editan la existente.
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
  - Pasaron 11/11 pruebas .NET del Librero (nueva `ImageDecorationsKeepTheirFinishSizeAndImage`) y la regresión con mando, con el editor nuevo (rechazo sin imagen, reloj sin acabado, origen de juego, GIF como sticker grande, lámina enmarcada desde el modo edición y cancelar sin añadir nada).
  - `PhysicalGallery.ps1 -Set editpanels` guarda ocho capturas en `build/screenshots/editpanels/` (06 base con sticker y lámina, 08 editor de decoración).
  - El error «p_node is null» de `ProfilesScreen.Search.cs:80` aparece en la regresión y no es de este cambio; no está investigado.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** El panel guarda la vista previa en la base de datos antes de pulsar Guardar, igual que el de la Cuadrícula. Si la aplicación se cierra a la fuerza, pueden quedar cambios sin confirmar.
