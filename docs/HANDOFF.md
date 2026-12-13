# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-13): Steam, Switch 2, consolas retro y encaje de las cajas.**
  - Tiempo de juego de Steam y Epic: `LaunchPlan.StoreLaunch` hace que el proceso ayudante de la tienda no se tome por el juego. `GameSessions.TrackAsync` admite un margen (`gap`, 45 s) entre el primer proceso del juego y el siguiente.
  - `RomPlatforms.cs`: Nintendo Switch 2 (Eden-NX2, experimental), NES, Super Nintendo, Neo Geo, Master System, Genesis, Saturn, Dreamcast, Game Boy, Game Boy Color, Game Boy Advance y Game Gear, con perfiles de Mesen, Snes9x, mGBA, BlastEm, Mednafen, Flycast, MAME y RetroArch.
  - `PhysicalFormats` y `PhysicalLooks`: Switch 1 gris, Switch 2 roja con la misma caja; cajas nuevas de cartón (NES, SNES, Neo Geo, Game Boy, GBA, Game Gear) y moldeadas (Master System, Genesis); Saturn y Dreamcast usan la caja jewel. Retiradas la caja japonesa de GameCube y los SteelBook de Switch y de disco: las asignaciones guardadas pasan a la caja normal.
  - Encaje: la Big Box de PC, el folleto digital y las cajas de cartón toman la proporción de la portada (`FitToCover`, `ResourceStore.ImageSize`); la portada de la jewel se ve entera y la franja de la bisagra queda sombreada.
  - Cartuchos retro con contorno propio, el de NES ya no asoma de la caja cerrada y la caja de PSP es gris por dentro.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno. El portable verificado está en `build/portable-a07c2a12/ProjectLauncher.exe`. Capturas en `build/screenshots/retro-cases-20261213/`.
- **Sin verificar:**
  - El arreglo de Steam no se ha probado con un juego real de Steam.
  - Los argumentos de los emuladores no se han probado con los emuladores instalados.
  - Las medidas de las cajas retro son aproximadas.
- **Bloqueos:**
  - Discogs y Fanart.tv siguen sin probarse con claves válidas (P-MUS-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas:**
  - `PhysicalFormatTests`, `EmulatorTests`, `LibraryStoreTests`, `LaunchTests`, `ResourceManagerTests` y `ShelfTests`: 51 de 51.
  - La regresión con mando pasa.
  - Sigue el cierre `0xC0000409` del controlador AMD.
- **Siguiente tarea:** esperar los errores o cambios que comunique el usuario.
