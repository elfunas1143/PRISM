# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea:** limpieza del repositorio y consolidación de la documentación (2026-12-10). Se vació `build/` (salvo el último portable, las carpetas `data` y las copias con datos reales), se retiraron código muerto y documentos redundantes, y la documentación activa quedó en AGENTS, CLAUDE, README y `docs/` (ARCHITECTURE, DESIGN_SPEC, PROJECT_STATUS, PENDING, TESTING, HANDOFF, LICENSING, guías de usuario). Lo histórico está en `docs/archive/`.
- **Estado:** etapa de revisión y correcciones. Sin tarea en curso.
- **Cambios sin terminar:** ninguno.
- **Bloqueos inmediatos:** `Package.ps1` falla por el límite de 120 s de la regresión del portable (P-CLN-01) hasta que se suba.
- **Últimas pruebas (limpieza):** `Build.ps1` correcto; `Test.ps1 -Filter` (FileBrowsing, PhysicalFormat, Shelf) 19/19 y regresión con mando sin ventana superada (aviso 0xC0000409). `Package.ps1` exportó `build/portable-21a11a3c`, pero cortó la regresión del portable a los 120 s (P-CLN-01); repetida a mano, pasa en ~115 s.
- **Siguiente tarea:** esperar los errores o cambios que el usuario comunique tras su revisión personal. No empezar a corregir pendientes por iniciativa propia.
