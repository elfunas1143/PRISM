# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-13): correcciones del arte musical, la tornamesa y el foco.**
  - **Calidad del arte:** el tamaño real de cada imagen se lee de su cabecera con una petición parcial (`MusicImageSize`, en `MusicArtwork.cs`). Las que tienen el lado corto por debajo de 500 px se descartan, con el estado `LowQuality`. La búsqueda automática vuelve a medir tras descargar y prueba otra imagen si la descargada es pequeña.
  - **Portadas en la contraportada:** la pestaña Contraportada muestra también las portadas (`ArtworkCandidate.OfferedFront`), al final y marcadas «portada». Nunca se aplican solas.
  - **Tornamesa:**
    - Hay botones nuevos: Aleatorio, Repetir el álbum y Repetir la canción.
    - Con teclado o mando, derecha desde las canciones va a los controles, Confirmar los pulsa, arriba y abajo cambian el volumen y Atrás vuelve a las canciones.
    - La canción de un álbum nuevo no se oye hasta que baja la aguja (`LauncherMusic.HoldForNeedle`/`ReleaseNeedle`, con un tope de 5–6 s).
    - Confirmar sobre la funda del álbum que ya suena solo sube a la tornamesa.
  - **Foco:** mientras el lanzador no tiene el foco, ignora el mando y no repite una dirección mantenida (`ProfilesScreen.ControllerHeldBack`). La regresión con mando queda exenta.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno. El portable verificado está en `build/portable-9df4f972/ProjectLauncher.exe`.
- **Bloqueos:**
  - Discogs y Fanart.tv siguen sin probarse con claves válidas (P-MUS-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas:**
  - Unitarias de arte musical, gestor, música y Librero: 76 de 76.
  - Reales (`ProvidersLive.ps1 -Filter MusicArtworkLiveTests`), ya con la medición de tamaño contra los servidores reales: 10 de 10, en 8 min 43 s.
  - La regresión con mando pasa. Comprueba:
    - los nuevos controles y su navegación;
    - la espera de la aguja;
    - el álbum que ya suena;
    - las portadas en la contraportada.
  - El foco con un juego real no se puede automatizar; queda por comprobar a mano.
  - Siguen el fallo conocido de `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform` y el cierre `0xC0000409` del controlador AMD.
- **Siguiente tarea:** esperar los errores o cambios que comunique el usuario.
