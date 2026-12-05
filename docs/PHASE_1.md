# Fase 1

| ID | Criterio | Evidencia prevista |
| --- | --- | --- |
| F1-01 | Crear la base local y aplicar migraciones en orden | Creación, reapertura, error transaccional y versión incompatible |
| F1-02 | Varios perfiles con preferencias aisladas | Crear y alternar perfiles, reiniciar y comprobar preferencias |
| F1-03 | Ajustes persistentes y localización ES/EN | Escritura, reapertura y detección de idioma en instalación limpia |
| F1-04 | Asistente incremental y navegación por foco | Completar con teclado y ratón, repetir con mando físico |
| F1-05 | Persistir la selección de interfaces y el inicio predeterminado | Rechazar selección vacía y arranque incompatible, comprobar reinicio |
| F1-06 | Reiniciar asistente interrumpido y registrar alcance de etapas dependientes | Interrumpir y reabrir sin guardar elecciones parciales |
| F1-07 | Repetir el asistente, exportar/restaurar respaldo y restablecer con confirmación | Pruebas SQLite de round trip, rechazo de archivos incompatibles y restablecimiento con datos sintéticos |
| F1-08 | Guardar ajustes de controles, convenciones e indicadores por dispositivo | Persistencia y prueba de interfaz con eventos de mando simulados, más prueba física |
| F1-09 | Presets y accesibilidad por perfil | Aislamiento entre perfiles y aplicación de tamaño, contraste, movimiento y límite de FPS |

## Primer incremento

- Núcleo C# independiente de Godot. SQLite contiene los perfiles, sus preferencias y el perfil activo. La migración y el alta del perfil con su activación son transaccionales.
- El primer inicio ofrece español o inglés, nombre del perfil, interfaces habilitadas e interfaz predeterminada. Los perfiles pueden crearse, cambiarse y editar sus preferencias en pantalla.
- Pendientes del asistente: restauración de respaldos, vistas previas y tutoriales de las interfaces, estimación de recursos, presets y personalización, y repetir el asistente completo. Integrar cada función con su módulo cuando esté disponible. La selección de interfaces persistida se conectará a las tres interfaces durante su implementación.
- La prueba física inicial confirmó movimiento de foco, sin activación. Se verificó en Godot 4.6.3 que la cruceta tenía entradas predeterminadas y que `ui_accept` y `ui_cancel` carecían de botones de mando.
- Se configuraron confirmación y regreso en los botones inferior y derecho, más navegación con el stick izquierdo. Los campos editables tienen teclado en pantalla. La regresión con eventos de mando comprueba menús, casillas, escritura, cancelación y guardado. Quedan pendientes la repetición con mando físico, indicadores por dispositivo, reasignación y accesibilidad completa.

## Segundo incremento

- F1-07. Repetir el asistente actualiza el perfil existente. Se puede exportar el respaldo, restaurarlo desde el primer inicio y restablecer los datos actuales con confirmación. La opción predeterminada del diálogo de restablecimiento es Cancelar. Los respaldos omiten los archivos multimedia.
- F1-08. Ajustes globales de confirmar y volver, convenciones occidental/oriental, navegación por cruceta o stick, símbolos automáticos o manuales de Xbox, PlayStation y Nintendo, sonidos opcionales, aviso de desconexión y cursor oculto al usar el mando. F1 / Menu abre el menú de perfiles desde las pantallas internas. Falta validar la detección y la desconexión con mandos físicos.
- F1-09. Preajustes Estándar, Lectura y Bajo consumo. Tamaño del texto, alto contraste, reducción de las transiciones y límite de FPS se guardan por perfil.
- F1-05 y F2-07. El asistente muestra los tipos asociados a las interfaces seleccionadas y calcula el espacio que ocupan los recursos locales, una vez por contenido. El espacio de futuras descargas y la selección personalizada de tipos quedan pendientes del catálogo y de la cola. Esta dependencia justifica adelantar el almacenamiento local de fase 2.
- Dependencias: la vista previa de cada interfaz, los tutoriales y el cambio rápido requieren la implementación de Cuadrícula, Librero y XMB. La configuración de proveedores depende de sus integraciones en fase 2. El mapeo de inspección, rotación, zoom y categorías se verificará con los contextos que usan esas acciones.

## Corrección de Apariencia y puntero

- F1-04 y F1-08. El recorrido vertical en Apariencia llega de los ajustes a Aplicar y Cancelar. Izquierda y derecha cambian entre los botones. Volver cierra primero el desplegable abierto y después el diálogo, sin aplicar el borrador.
- Mover el ratón muestra el puntero de inmediato, también dentro de los diálogos. La siguiente pulsación o desplazamiento con el mando vuelve a ocultarlo. La regresión comprueba un movimiento de un píxel, que un evento sin desplazamiento no cambie de dispositivo y el estado del puntero en Windows.
