# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea:** (2026-12-12) ventana de descarga de recursos: carátula completa y piezas se excluyen con aviso (`CoverRivals`, `DisplacedText`, `ManagerTarget.Displaced`); portada y contraportada muestran también las carátulas completas y recortan su lado (`WithFullCovers`, `ArtworkCandidate.Whole`); forma de los resultados (`ArtworkCandidate.Shape`, `ArtworkProviders.Fits`: tarjetas 92:43 y lomos estrechos; Bing lee la forma de su miniatura); SteamGridDB pide cuadrículas anchas para tarjetas y no se usa para capturas; el interior busca fondos; sin pestaña ni tipo de folleto (el folleto digital usa la portada). Antes: nuevo aspecto del asistente, navegación con mando.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno.
- **Bloqueos inmediatos:** ninguno.
- **Últimas pruebas:** `Build.ps1` correcto; `ResourceManagerTests` 10/10 y regresión con mando superada, con la exclusión carátula completa/piezas y el recorte desde la portada. Búsquedas reales en Bing, LaunchBox y SteamGridDB no probadas en esta tarea. Último portable: `build/portable-faf53ba9` (sin estos cambios).
- **Siguiente tarea:** esperar los errores o cambios que el usuario comunique.
