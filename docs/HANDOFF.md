# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea:** (2026-12-12) el fondo oscurecido y desenfocado podía quedarse sin ninguna ventana encima: una ventana destruida con su pantalla (sin ocultarse) seguía contando como abierta y nadie recalculaba el fondo; además, el menú lateral al cerrarse podía volver a encenderlo. `WindowLayer.Prune` descarta ventanas fuera del árbol y `SyncBackdrop` (cada fotograma) corrige el fondo. Antes: nuevo orden del menú universal y mini reproductor (`ProfilesScreen.MiniPlayer.cs`, R3 / F5).
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno.
- **Bloqueos inmediatos:** ninguno.
- **Últimas pruebas:** `Build.ps1` correcto; `Test.ps1 -Filter "FullyQualifiedName~Tests.MusicTests|FullyQualifiedName~XmbTests"` 27/27 y `PROJECT_LAUNCHER_CONTROLLER_OK` con la nueva comprobación `CheckStrayBackdrop`. `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform` falla (migración de esquema, ajeno; sin investigar). Último portable: `build/portable-05cd3f05` (no regenerado).
- **Siguiente tarea:** esperar los errores o cambios que el usuario comunique.
