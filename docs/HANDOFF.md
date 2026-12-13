# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-13): plataformas de ROM y perfiles de emulador.**
  - `RomPlatforms.cs` (núcleo): las 14 consolas con caja 3D que se emulan desde un archivo, con sus extensiones (o `EBOOT.BIN` para PS3 y PS4, cuyo título sale de la carpeta del juego), y 14 perfiles de emulador con sus argumentos.
  - Importar ROM o carpeta de ROM (`ProfilesScreen.Library.cs`): lista de consolas; «Otra plataforma…» conserva el nombre y las extensiones libres. `LibraryStore.ScanRomFolder(folder, RomPlatform, recurse)` busca los archivos de la consola.
  - Editor de emuladores (`ProfilesScreen.Emulators.cs`): selector «Perfil» que rellena nombre, argumentos y consolas; solo falta el ejecutable.
  - PS5, Xbox One, Xbox Series y PS Vita quedan fuera de la lista (sin emulador que abra un archivo de juego).
  - Los argumentos siguen la línea de órdenes conocida de cada emulador; no se han probado con los emuladores reales instalados.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno. El portable verificado está en `build/portable-bf2e9b5f/ProjectLauncher.exe`.
- **Bloqueos:**
  - Discogs y Fanart.tv siguen sin probarse con claves válidas (P-MUS-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas:**
  - `EmulatorTests` y `LibraryStoreTests`: 14 de 14.
  - La regresión con mando pasa, con la comprobación nueva del perfil de emulador y de la importación de carpeta por consola.
  - Siguen el fallo conocido de `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform` y el cierre `0xC0000409` del controlador AMD.
- **Siguiente tarea:** esperar los errores o cambios que comunique el usuario.
