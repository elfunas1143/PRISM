# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea:** (2026-12-12) juegos de PC caja o folleto: `PhysicalFormats.PcDefault` (tabla `physical_preferences`, migración nueva; Ajustes › Recursos gráficos › `ResourcesPcFormat`), `PhysicalFormats.IsPc` y `Propose(…, pcDefault)`; interruptor `ResourcePcBox` en el administrador de recursos (usa `Choose`) en lugar del bloqueo, eliminado (`IsLocked`/`SetLocked` quitados; la tabla `game_artwork_locks` queda sin uso); GLB propio oculto en «Formato y estante». Antes: ventana de recursos (carátula completa y piezas, formas, sin folleto).
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno.
- **Bloqueos inmediatos:** ninguno.
- **Últimas pruebas:** `Build.ps1` correcto; `ResourceManagerTests` y pruebas `Physical` 18/18 y regresión con mando superada (interruptor de PC, sin bloqueo, GLB oculto, opción nueva de Ajustes). Último portable: `build/portable-65469404` (con estos cambios y los de la ventana de recursos; arranque y regresión con mando superados, aviso conocido 0xC0000409 al salir).
- **Siguiente tarea:** esperar los errores o cambios que el usuario comunique.
