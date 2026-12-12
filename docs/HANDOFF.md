# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea:** (2026-12-12) sin pestañas de carátula completa ni interior (`ResourceCatalog.FullCoverAspect` mantiene el recorte desde portada y contraportada; una carátula guardada se elimina al aplicar las piezas); vista previa de recursos siempre visible (`ResourceCurrentScroll`, mínimos menores, imágenes que se encogen); long box retirada (`PhysicalFormats.RetiredLongBox` → jewel; `BuildLongBox` eliminado); la portada de la jewel cubre toda la tapa sin costillas. Antes: juegos de PC caja o folleto, sin bloqueo.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno.
- **Bloqueos inmediatos:** ninguno.
- **Últimas pruebas:** `ResourceManagerTests` y `PhysicalFormatTests` 18/18; regresión con mando superada (sin pestañas de carátula completa e interior, botones de la vista previa visibles a 1280×720). Galería `ps1`: capturas de la jewel correctas; el proceso se cerró con -805306369 al abrir el lector de manual (`jewel-manual-open`), sin investigar. Último portable: `build/portable-65469404` (sin estos cambios).
- **Siguiente tarea:** esperar los errores o cambios que el usuario comunique.
