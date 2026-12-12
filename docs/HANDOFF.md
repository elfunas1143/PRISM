# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea:** atajos de teclado comunes a todas las interfaces: Buscar con Ctrl+F y menú universal con Tab (antes F3 y F6). Los atajos admiten modificadores y Tab ya no está reservada; Tab actúa en `_Input` antes de que la interfaz mueva el foco, y dentro de las ventanas sigue moviendo el foco (2026-12-12). Código: `ControlShortcuts.cs`, `LauncherInput.cs`, `ProfilesScreen.Controls.cs`; regresión en `Smoke.cs` (`CheckShortcutRemapping` y búsqueda global).
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno.
- **Bloqueos inmediatos:** ninguno.
- **Últimas pruebas:** `Build.ps1` correcto; `Test.ps1 -Filter ControlShortcutTests` 3/3 y regresión con mando superada. Portable `build/portable-2d68c459` generado y comprobado con `Package.ps1` (regresión con mando del portable superada; aviso 0xC0000409 al cerrar).
- **Siguiente tarea:** esperar los errores o cambios que el usuario comunique.
