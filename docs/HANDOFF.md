# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-17)** Ajustes del «Editar interfaz» del Librero: Mover estante, decorar y las ventanas de colecciones y decoraciones vuelven al panel en su categoría al terminar o con Atrás (también las colecciones de la XMB). Se retiró «Logotipo del estante»: los logotipos originales de Commons vienen incluidos (`src/ProjectLauncher/PlatformLogos/`, recursos incrustados) y salen en las placas desde el primer arranque. El suelo y la alfombra bajan la cámara, el modelo de tornamesa la lleva a la tornamesa y en Televisor el panel pasa a la derecha. La planta ya no tapa el televisor. Las colecciones muestran solo su nombre (placas y subtítulo de la XMB). Las decoraciones solo van en la base (una migración baja los pósteres de la pared). Texturas incluidas nuevas: mosaicos grandes sin costuras, tablas del suelo escalonadas.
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
  - Pasaron 17/17 pruebas .NET de Librero y XMB (nueva: los pósteres de la pared pasan a la base) y la regresión con mando, que ahora comprueba la vuelta al panel, la cámara del suelo y de la tornamesa, el panel del televisor a la derecha y el logotipo incluido de la placa de Windows.
  - `PhysicalGallery.ps1 -Set editpanels` guarda cinco capturas en `build/screenshots/editpanels/`.
  - `Package.ps1` exportó `build/portable-a7d38108/`; pasaron el arranque y la regresión del portable, con el cierre conocido `0xC0000409` al salir.
- **Siguiente tarea** Esperar las indicaciones del usuario.
- **Hallazgos de la revisión anterior.** El panel guarda la vista previa en la base de datos antes de pulsar Guardar, igual que el de la Cuadrícula. Si la aplicación se cierra a la fuerza, pueden quedar cambios sin confirmar.
