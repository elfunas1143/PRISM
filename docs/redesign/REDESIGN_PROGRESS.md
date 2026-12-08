# Progreso del rediseño

Registro de las fases R0–R18: tareas completadas, pendientes y evidencia. El historial de las fases originales sigue en [PROGRESS.md](../PROGRESS.md).

## R0 · Auditoría, respaldo y preparación (2026-12-08, Claude Code) · cerrada

Detalle, pruebas y criterios de finalización en [R0.md](R0.md).

| Tarea | Estado |
| --- | --- |
| Estado de Git revisado (árbol limpio, sin cambios ajenos) | Hecho |
| Punto de restauración: etiqueta `pre-redesign-r0` sobre `3818753` | Hecho |
| Respaldo de los datos reales del usuario fuera de Git (`backups/R0-pre-redesign-20261208`) | Hecho |
| Línea base de compilación y pruebas sobre el commit etiquetado | Hecho: compilación correcta, 223/223 .NET, regresión con mando correcta |
| Problema preexistente de foco detectado en la regresión (P-R0-04) | Documentado, programado para R2/R8 |
| Auditoría funcional y técnica, inventario de pantallas | Hecho: [REDESIGN_AUDIT.md](REDESIGN_AUDIT.md) |
| Suspensión del contenido comunitario (`LauncherFeatures.CommunityContent`) | Hecho y verificado en la regresión |
| Suspensión de la monitorización de rendimiento (`LauncherFeatures.PerformanceMonitor`) | Hecho y verificado en la regresión |
| Revisión de la separación entre presentación y funcionamiento | Hecho; refactorización programada por fases (sin cambios de arquitectura en R0) |
| Documentación de la etapa en `docs/redesign/` y actualización de AGENTS, CLAUDE, HANDOFF y guías de usuario | Hecho |
| Compilación, pruebas completas, portable y prueba de arranque | Hecho: 223/223 .NET, regresión correcta sin ventana y en escritorio, portable `build/portable-d036bd01`, arranque con copia de los datos reales |

Commits: `34ca83f` (código y regresión) y `942fccb` (documentación), más el registro de identificadores.

## R1 a R18

Sin empezar. Cada una necesita la autorización y las especificaciones del usuario.
