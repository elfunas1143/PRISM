# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea:** (2026-12-12) catálogo de **avatares de personajes**: 307 imágenes WebP únicas (8,7 MB, 29 KB de media) en `avatars/` con `catalog.json`, en 13 categorías (Hololive 82 con todos los miembros de JP, EN, ID y DEV_IS; Koseki Bijou 21; Historia 35…). Casilla «Avatares de personajes» en el asistente tras «Elegir avatar» (`ProfilesScreen.Wizard.cs`), pantalla de filas por categoría (`ProfilesScreen.CharacterAvatars.cs`), catálogo en el núcleo (`CharacterAvatars.cs`, clave de perfil `c-<id>`), copia al portable en `Package.ps1`, generador reutilizable `tools/avatars/build_avatars.py` + `sources.json`. Antes: fondo oscurecido sin ventana y mini reproductor.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno.
- **Bloqueos inmediatos:** ninguno.
- **Últimas pruebas:** `Test.ps1 -Filter "FullyQualifiedName~CharacterAvatar|FullyQualifiedName~ProfileStore"` y `PROJECT_LAUNCHER_CONTROLLER_OK` con las comprobaciones nuevas del selector de personajes; capturas en `build/screenshots/avatars` (`PhysicalGallery.ps1 -Set avatars`). `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform` falla (migración de esquema, ajeno; sin investigar).
- **Limitaciones conocidas de los avatares:** Daft Punk tiene 5 imágenes (3 de Thomas, 2 de Guy-Manuel: no hay más fotos libres nítidas); algunas fuentes son de baja resolución (Tiny Tiger, N. Brio) o abstractas (monstruos de Silent Hill); no se usaron iconos oficiales de Switch/Xbox. Para ampliar: añadir entradas a `tools/avatars/sources.json` y ejecutar `python tools/avatars/build_avatars.py --cache <carpeta>`.
- **Siguiente tarea:** esperar los errores o cambios que el usuario comunique.
