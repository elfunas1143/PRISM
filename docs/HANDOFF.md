# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea:** (2026-12-12) nuevo aspecto del asistente según las imágenes del usuario (`ProfilesScreen.Wizard.cs`; avatares en mosaico redondeado con `AvatarTexture(..., corner)`; iconos `plus`, `layers`, `home`, `eye`, `flag`, `letter`) y sin la indicación de Tab cuando no hay perfil. Antes: revisión de toda la navegación con mando y repetición al mantener pulsado. `SetFocusCycle` agrupa los controles en filas reales (HBox o filas de cuadrícula) e incluye los campos de la fila; `SetFocusRows` para filas explícitas (asistente, vídeos, búsqueda de bandas sonoras); teclado en pantalla, pantalla de Controles, biblioteca de música (`WireMusicFocus`) y barra del vinilo enlazados. Repetición del mando en `ProfilesScreen.Controls.cs` (`RepeatHeldDirection`, eventos marcados con `LauncherInput.RepeatMeta`; la Cuadrícula mantiene la suya). Auditoría en `ProfilesScreen.NavigationAudit.cs`, obligatoria en la regresión. Antes: ventanas abiertas al perder el foco, selector de avatar, Ctrl+F y Tab.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno.
- **Bloqueos inmediatos:** ninguno.
- **Últimas pruebas:** `Build.ps1` correcto; `ControlShortcutTests` 3/3 y regresión con mando superada (asistente, auditoría de navegación sin incidencias, sin indicación de Tab en el primer asistente, mantener pulsado); capturas con `PhysicalGallery.ps1 -Set profiles`. Portable `build/portable-faf53ba9` generado y comprobado por `Package.ps1` (arranque y regresión con mando, con el aviso conocido de 0xC0000409 al salir).
- **Siguiente tarea:** esperar los errores o cambios que el usuario comunique.
