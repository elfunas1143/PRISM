# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-13): proveedores de arte musical.**
  - **Causa del error «temporalmente no disponible».** MusicBrainz descarta peticiones cuando su servidor está saturado. Responde 503 «busy» con `Retry-After: 1` y `X-RateLimit-Who: global/search-shed`, en ráfagas de 8 s o más, y no depende del User-Agent. El código anterior abandonaba tras 3 intentos y mezclaba los estados.
  - **Reintentos y estados.** Ahora se reintenta con espera progresiva (unos 25 s por consulta), se identifica por grupo de ediciones y se recorren sus ediciones, lo que reduce las peticiones. Además:
    - la identificación queda en caché;
    - cada proveedor descansa tras un fallo y luego vuelve solo (`ProviderHealth`);
    - hay estados distintos para cada caso (`ProviderOutcomeKind`).
  - **Proveedores nuevos.** Se añaden iTunes, Deezer, TheAudioDB y Fanart.tv. VGMdb, Spotify y Bandcamp no se integran y su motivo se muestra en Ajustes.
  - **Prioridad y orden.** El formato manda (vinilo > CD > otro físico > digital). El orden de proveedores se fija por imagen en `music_artwork_priority`.
  - **Búsqueda automática.** Hay tres acciones: «Elegir automáticamente», «Completar el álbum» y «Completar la biblioteca».
  - **Elecciones del usuario.** El origen manual o automático de cada imagen se guarda en `music_art_origins`, y lo manual nunca se reemplaza.
  - **Funda del vinilo.** Ya no usa el arte del CD.
- **Código.**
  - Núcleo: `src/ProjectLauncher.Core/MusicArtwork.cs`.
  - Interfaz: `ProfilesScreen.MusicArtwork.cs` y `ProfilesScreen.ResourceManager.cs`.
  - Migración en `LauncherDatabase.cs`.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno. El portable verificado está en `build/portable-40d35ed5/ProjectLauncher.exe`.
- **Bloqueos.**
  - Discogs y Fanart.tv solo se han probado con claves incorrectas. Falta probarlos con claves válidas del usuario (P-MUS-01).
  - No pidas credenciales hasta que el usuario lo indique.
- **Últimas pruebas.**
  - Unitarias de arte musical, gestor de recursos, música y Librero: 73 de 73.
  - Reales (`ProvidersLive.ps1 -Filter MusicArtworkLiveTests`): 10 de 10. Tardan unos 4 min por la saturación de MusicBrainz.
  - La regresión con mando pasó.
  - Siguen el fallo conocido de `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform` y el cierre `0xC0000409` del controlador AMD.
- **Siguiente tarea:** esperar los errores o cambios que comunique el usuario.
