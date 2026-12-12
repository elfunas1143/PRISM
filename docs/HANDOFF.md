# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea:** (2026-12-12) revisión de toda la navegación con mando y repetición al mantener pulsado. `SetFocusCycle` agrupa los controles en filas reales (HBox o filas de cuadrícula) e incluye los campos de la fila; `SetFocusRows` para filas explícitas (asistente, vídeos, búsqueda de bandas sonoras); teclado en pantalla, pantalla de Controles, biblioteca de música (`WireMusicFocus`) y barra del vinilo enlazados. Repetición del mando en `ProfilesScreen.Controls.cs` (`RepeatHeldDirection`, eventos marcados con `LauncherInput.RepeatMeta`; la Cuadrícula mantiene la suya). Auditoría en `ProfilesScreen.NavigationAudit.cs`, obligatoria en la regresión. Antes: ventanas abiertas al perder el foco, selector de avatar, Ctrl+F y Tab.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno.
- **Bloqueos inmediatos:** ninguno.
- **Últimas pruebas:** `Build.ps1` correcto; `ControlShortcutTests` 3/3 y regresión con mando superada con la auditoría de navegación sin incidencias y la prueba de mantener pulsado. Sin portable nuevo (el usuario pidió no generarlo todavía); el último es `build/portable-2d68c459`.
- **Siguiente tarea:** esperar los errores o cambios que el usuario comunique.
