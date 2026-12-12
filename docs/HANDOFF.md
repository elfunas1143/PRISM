# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea:** (2026-12-12) las ventanas emergentes ya no se cierran al perder el foco la aplicación (otra ventana, otro monitor, Alt+Tab): Godot cierra un `Popup` con `FLAG_POPUP` en `NOTIFICATION_APPLICATION_FOCUS_OUT` y cuando su ventana padre recupera el foco, así que `ProfilesScreen.Launch.cs` (`HoldPopupsOpen`) les quita `PopupWindow` al perder el foco y lo devuelve 0,3 s después de volver. Selector de avatar con navegación en cuadrícula (`ProfilesScreen.Avatars.cs`, `WireFocus`). Antes: Ctrl+F (Buscar) y Tab (menú universal) en todas las interfaces (`ControlShortcuts.cs`, `LauncherInput.cs`).
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno.
- **Bloqueos inmediatos:** ninguno.
- **Últimas pruebas:** `Build.ps1` correcto y regresión con mando superada, con comprobaciones nuevas de la navegación del selector de avatar y de la pérdida y recuperación del foco (la prueba falla sin la corrección). Sin portable nuevo tras esta corrección; el último es `build/portable-2d68c459` (Ctrl+F y Tab).
- **Siguiente tarea:** esperar los errores o cambios que el usuario comunique.
