# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea:** importación desde YouTube por Bandas sonoras (juego de la biblioteca o de fuera, por consola, con sugerencias de Wikidata) o Música (buscador → Álbumes); las bandas sonoras guardan juego y consola (migración nueva) y las versiones de un mismo juego comparten tarjeta con botones de versión (2026-12-11). Código: `SoundtrackSearch.cs`, `GameReleases.cs`, `MusicStore.cs`, `ProfilesScreen.YouTube.cs`, `Soundtracks.cs`, `MusicLibrary.cs`, `Xmb.cs`; regresión `CheckYouTubeImportChoices` en `Smoke.cs`.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno.
- **Bloqueos inmediatos:** ninguno.
- **Últimas pruebas:** `Build.ps1` correcto; `Test.ps1 -Filter` (YouTubeMusic, PhysicalFormat, Music) 59/59 y regresión con mando superada, incluida `CheckYouTubeImportChoices` (aviso 0xC0000409 al cerrar). Portable `build/portable-43647688` generado y comprobado con `Package.ps1` (regresión con mando del portable superada; aviso 0xC0000409 al cerrar). Wikidata real comprobado a mano (Persona 5 · PS3/PS4; Aria of Sorrow · GBA/Wii U); en esta red Wikidata devolvía 429 a ráfagas: la app lo explica y permite buscar con el nombre escrito. Las sugerencias usan la API normal (no SPARQL, limitado a 1 consulta/min).
- **Siguiente tarea:** esperar los errores o cambios que el usuario comunique. Comprobar con red real la búsqueda de sugerencias (Wikidata) y de YouTube si el usuario informa resultados pobres.
