# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea:** (2026-12-12) nuevo orden del menú universal (Biblioteca, Música, Aplicaciones, Buscar, Cambiar de interfaz, Opciones de la interfaz, Ajustes rápidos, Descargas, Usuario y configuración, Mostrar escritorio, Salir y energía); Música abre la biblioteca directamente; sin «Organización y colecciones» en Biblioteca ni «Energía» en Ajustes rápidos; mini reproductor en las tres interfaces (`ProfilesScreen.MiniPlayer.cs`, atajo de música R3 / F5 para entrar con mando o teclado). Antes: motor Godot 4.8.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno.
- **Bloqueos inmediatos:** ninguno.
- **Últimas pruebas:** `Build.ps1` correcto; `Test.ps1 -Filter "FullyQualifiedName~Tests.MusicTests|FullyQualifiedName~XmbTests"` 27/27 y `PROJECT_LAUNCHER_CONTROLLER_OK` (aviso conocido 0xC0000409). `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform` falla (migración de esquema, ajeno a este cambio; sin investigar). Capturas en `build/screenshots/miniplayer` (`PhysicalGallery.ps1 -Set miniplayer`). Último portable: `build/portable-05cd3f05` (no regenerado).
- **Siguiente tarea:** esperar los errores o cambios que el usuario comunique.
