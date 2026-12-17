# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-17)** Navegación del «Editar interfaz» del Librero: en las tarjetas de material (Sala, Vinilos, Televisor) bajar saltaba el selector de material. La tarjeta pone ahora el material arriba y debajo el color junto a los botones de textura; arriba y abajo recorren material → color, y derecha llega a la textura. Antes, ese mismo día: la XMB usa los logotipos incluidos (sin descarga) y ajustes del panel del Librero.
- **Estado** Etapa de revisión y correcciones.
- **Cambios sin terminar** Ninguno.
- **Sin verificar**
  - Los paneles no se han probado con mando físico ni con la biblioteca real del usuario.
  - Los logotipos incluidos redistribuyen marcas y uno CC BY-SA 4.0 (Xbox Series); revisar `docs/LICENSING.md` antes de publicar.
  - `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform` y `MetadataTests.ExpandedDetailsReadLegacyJsonAndPreserveAnExplicitClearThroughApprovalAndBackup` fallaban ya antes.
- **Bloqueos**
  - Discogs y Fanart.tv siguen sin probarse con claves válidas (P-MUS-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas**
  - Pasaron 10/10 pruebas .NET del Librero y la regresión con mando, que ahora recorre con abajo y arriba las seis categorías del panel del Librero (todas las opciones, en orden visual y de vuelta igual) y la revisión de geometría de la navegación.
  - `PhysicalGallery.ps1 -Set editpanels` guarda cinco capturas en `build/screenshots/editpanels/`.
  - `Package.ps1` exportó `build/portable-f8b178d5/`; pasaron el arranque y la regresión del portable, con el cierre conocido `0xC0000409` al salir.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** El panel guarda la vista previa en la base de datos antes de pulsar Guardar, igual que el de la Cuadrícula. Si la aplicación se cierra a la fuerza, pueden quedar cambios sin confirmar.
