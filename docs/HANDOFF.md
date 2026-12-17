# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-17)** La XMB usa por defecto los logotipos originales incluidos con el programa (`PlatformLogos/`); se retiró la descarga desde Wikimedia Commons de la categoría Logotipos (y `PlatformLogos.DownloadAsync`). El logotipo propio de una categoría sigue disponible y, al quitarlo, vuelve el incluido. Antes, en el mismo día: ajustes del «Editar interfaz» del Librero (vuelta al panel, cámara de suelo y tornamesa, panel del televisor a la derecha, logotipos en las placas, colecciones solo con su nombre, decoraciones solo en la base, texturas sin repetición).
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
  - Pasaron 17/17 pruebas .NET de Librero y XMB (la de logotipos comprueba que todos los de la tabla están incluidos) y la regresión con mando, que comprueba el logotipo incluido de Windows en la XMB y en la placa, que no hay botón de descarga y que quitar el logotipo propio devuelve el incluido.
  - `PhysicalGallery.ps1 -Set editpanels` guarda cinco capturas en `build/screenshots/editpanels/`.
  - `Package.ps1` exportó `build/portable-f6a5789c/`; pasaron el arranque y la regresión del portable, con el cierre conocido `0xC0000409` al salir.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** El panel guarda la vista previa en la base de datos antes de pulsar Guardar, igual que el de la Cuadrícula. Si la aplicación se cierra a la fuerza, pueden quedar cambios sin confirmar.
