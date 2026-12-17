# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-17)** Librero: abajo desde el último estante baja a la base y recorre sus decoraciones; modo edición con Start mantenido o F4 (levantar un juego y moverlo dentro de su estante, colocar decoraciones de la base y menú con Editar decoraciones, Añadir decoración y Terminar edición). «Mover juego» entra al modo edición con el juego levantado. La espera de Start se generalizó (`_holdStartReady`, `_shelfEditState` en `ProfilesScreen.Controls.cs`).
- **Estado** Etapa de revisión y correcciones.
- **Cambios sin terminar** Ninguno.
- **Sin verificar**
  - Los paneles y el modo edición del Librero no se han probado con mando físico ni con la biblioteca real del usuario.
  - Los logotipos incluidos redistribuyen marcas y uno CC BY-SA 4.0 (Xbox Series); revisar `docs/LICENSING.md` antes de publicar.
  - `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform` y `MetadataTests.ExpandedDetailsReadLegacyJsonAndPreserveAnExplicitClearThroughApprovalAndBackup` fallaban ya antes.
- **Bloqueos**
  - Discogs y Fanart.tv siguen sin probarse con claves válidas (P-MUS-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas**
  - Pasaron 10/10 pruebas .NET del Librero y la regresión con mando, con la nueva `CheckShelfEditMode` (base, mantener Start, levantar/mover/devolver/soltar, colocar decoración, menú del modo edición y F4).
  - `PhysicalGallery.ps1 -Set editpanels` guarda siete capturas en `build/screenshots/editpanels/` (06 base, 07 juego levantado).
  - `Package.ps1` exportó `build/portable-5d8020b0/`; pasaron el arranque y la regresión del portable, con el cierre conocido `0xC0000409` al salir.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** El panel guarda la vista previa en la base de datos antes de pulsar Guardar, igual que el de la Cuadrícula. Si la aplicación se cierra a la fuerza, pueden quedar cambios sin confirmar.
