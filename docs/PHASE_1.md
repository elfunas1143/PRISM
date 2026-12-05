# Fase 1

| ID | Criterio | Evidencia prevista |
| --- | --- | --- |
| F1-01 | Crear la base local y aplicar migraciones en orden | Creación, reapertura, error transaccional y versión incompatible |
| F1-02 | Varios perfiles con preferencias aisladas | Crear y alternar perfiles, reiniciar y comprobar preferencias |
| F1-03 | Ajustes persistentes y localización ES/EN | Escritura, reapertura y detección de idioma en instalación limpia |
| F1-04 | Asistente incremental y navegación por foco | Completar con teclado y ratón, repetir con mando físico |
| F1-05 | Persistir la selección de interfaces y el inicio predeterminado | Rechazar selección vacía y arranque incompatible, comprobar reinicio |
| F1-06 | Reiniciar asistente interrumpido y registrar alcance de etapas dependientes | Interrumpir y reabrir sin guardar elecciones parciales |

## Primer incremento

- Núcleo C# independiente de Godot. SQLite contiene los perfiles, sus preferencias y el perfil activo. La migración y el alta del perfil con su activación son transaccionales.
- El primer inicio ofrece español o inglés, nombre del perfil, interfaces habilitadas e interfaz predeterminada. Los perfiles pueden crearse, cambiarse y editar sus preferencias en pantalla.
- Pendientes del asistente: restauración de respaldos, vistas previas y tutoriales de las interfaces, estimación de recursos, presets y personalización, y repetir el asistente completo. Integrar cada función con su módulo cuando esté disponible. La selección de interfaces persistida se conectará a las tres interfaces durante su implementación.
- La prueba física inicial confirmó movimiento de foco, sin activación. Se verificó en Godot 4.6.3 que la cruceta tenía entradas predeterminadas y que `ui_accept` y `ui_cancel` carecían de botones de mando.
- Se configuraron confirmación y regreso en los botones inferior y derecho, más navegación con el stick izquierdo. Los campos editables tienen teclado en pantalla. La regresión con eventos de mando comprueba menús, casillas, escritura, cancelación y guardado. Quedan pendientes la repetición con mando físico, indicadores por dispositivo, reasignación y accesibilidad completa.
