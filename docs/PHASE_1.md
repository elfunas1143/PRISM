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
| F1-08 | Guardar ajustes de controles, convenciones e indicadores por dispositivo | Persistencia, señales simuladas de conexión y desconexión, y prueba física |
| F1-09 | Presets y accesibilidad por perfil | Aislamiento entre perfiles y aplicación de tamaño, contraste, movimiento y límite de FPS |
| F1-10 | Elegir tipos, modo de descarga y qué conservar al desactivar interfaces | Migración, aislamiento entre perfiles, limpieza con confirmación, estimación deduplicada y prueba de asistente |
| F1-11 | Elegir un proveedor de metadatos y cuándo consultarlo | Guardado desde asistente y ajustes, persistencia y prueba de la integración |
| F1-12 | Ordenar fuentes configuradas y confirmar su selección en una pantalla pequeña | Aplicar y cancelar visibles con texto ampliado, prioridades conservadas al reiniciar y búsqueda local sin red |
| F1-13 | Previsualizar las interfaces, enseñar su uso y cambiar entre las disponibles | Vista interactiva desde el asistente, tutorial por perfil, arranque predeterminado y acceso rápido con teclado y mando |

## Primer incremento

- Núcleo C# independiente de Godot. SQLite contiene los perfiles, sus preferencias y el perfil activo. La migración y el alta del perfil con su activación son transaccionales.
- El primer inicio ofrece español o inglés, nombre del perfil, interfaces habilitadas e interfaz predeterminada. Los perfiles pueden crearse, cambiarse y editar sus preferencias en pantalla.
- Pendientes del asistente: restauración de respaldos, vistas previas y tutoriales de las interfaces, estimación de recursos, presets y personalización, y repetir el asistente completo. Integrar cada función con su módulo cuando esté disponible. La selección de interfaces persistida se conectará a las tres interfaces durante su implementación.
- La prueba física inicial confirmó movimiento de foco, sin activación. Se verificó en Godot 4.6.3 que la cruceta tenía entradas predeterminadas y que `ui_accept` y `ui_cancel` carecían de botones de mando.
- Se configuraron confirmación y regreso en los botones inferior y derecho, más navegación con el stick izquierdo. Los campos editables tienen teclado en pantalla. La regresión con eventos de mando comprueba menús, casillas, escritura, cancelación y guardado. Quedan pendientes la repetición con mando físico, indicadores por dispositivo, reasignación y accesibilidad completa.

## Segundo incremento

- F1-07. Repetir el asistente actualiza el perfil existente. Se puede exportar el respaldo, restaurarlo desde el primer inicio y restablecer los datos actuales con confirmación. La opción predeterminada del diálogo de restablecimiento es Cancelar. Los respaldos omiten los archivos multimedia.
- F1-08. Ajustes globales de confirmar y volver, convenciones occidental/oriental, navegación por cruceta o stick, símbolos automáticos o manuales de Xbox, PlayStation y Nintendo, sonidos opcionales y cursor oculto al usar el mando. F1 / Menu abre el menú de perfiles desde las pantallas internas. El usuario confirmó la navegación, los símbolos y el funcionamiento de los avisos en pruebas físicas. Los avisos duran siete segundos. Controles muestra el conteo actual de mandos detectados.
- F1-09. Preajustes Estándar, Lectura y Bajo consumo. Tamaño del texto, alto contraste, reducción de las transiciones y límite de FPS se guardan por perfil.
- F1-05 y F2-07. El asistente muestra los tipos asociados a las interfaces seleccionadas y calcula el espacio que ocupan los recursos locales, una vez por contenido. Esta dependencia justificó adelantar el almacenamiento local de fase 2.
- Dependencias: la vista previa de cada interfaz, los tutoriales y el cambio rápido requieren la implementación de Cuadrícula, Librero y XMB. La configuración de proveedores depende de sus integraciones en fase 2. El mapeo de inspección, rotación, zoom y categorías se verificará con los contextos que usan esas acciones.

## Corrección de Apariencia y puntero

- F1-04 y F1-08. El recorrido vertical en Apariencia llega de los ajustes a Aplicar y Cancelar. Izquierda y derecha cambian entre los botones. Volver cierra primero el desplegable abierto y después el diálogo, sin aplicar el borrador.
- Mover el ratón muestra el puntero de inmediato, también dentro de los diálogos. La siguiente pulsación o desplazamiento con el mando vuelve a ocultarlo. La regresión comprueba un movimiento de un píxel, que un evento sin desplazamiento no cambie de dispositivo y el estado del puntero en Windows.

## Preferencias de recursos

- F1-10. El asistente guarda los tipos elegidos y la política bajo demanda o anticipada por perfil. El cálculo de espacio local aplica la selección y deduplica por contenido. Para el perfil que se edita, el cuadro muestra cuántos bytes faltan en la cola de los enlaces con tamaño conocido y cuántos enlaces aún carecen de tamaño. Aplicar y Cancelar quedan disponibles en un pie fijo.
- Al volver incompatibles uno o más tipos, se puede conservar todo o quitar las asociaciones que ningún otro perfil necesita. Conservar es la opción inicial. Los archivos externos originales y el contenido compartido con otras asociaciones se conservan.
- El modo bajo demanda y el anticipado actúan sobre la cola de enlaces directos. Fue necesario implementar esa parte de fase 2 para verificar el efecto de las preferencias. Las estimaciones de catálogos y el selector y tutoriales de las interfaces reales siguen siendo dependencias abiertas.

## Fuentes de metadatos

- F1-11 y F1-12. Desde el asistente y el menú general se pueden habilitar Biblioteca local y Wikidata, ordenar las sugerencias y elegir cuándo buscar. La biblioteca local funciona sin conexión. El ajuste se comparte entre perfiles. La migración conserva el modo de búsqueda existente y habilita ambas fuentes con la biblioteca local primero. El primer asistente ofrece búsqueda al importar.
- Aplicar y Cancelar quedan en un pie fijo. El contenido se desplaza al seguir el foco del mando o del teclado. Cancelar descarta el borrador.
- Se adelantó la integración de metadatos de fase 2 para que los ajustes actúen sobre fuentes reales. El usuario confirmó el funcionamiento con el mando.

## Integración de interfaces

- F1-13. Cuadrícula, Librero y XMB se pueden elegir como inicio. Sus vistas previas reutilizan la biblioteca y muestran ejemplos temporales cuando está vacía. Cada tutorial se registra por perfil e interfaz al pulsar Entendido y se conserva en el respaldo.
- F2 o View / Select abre el selector rápido desde las tres vistas, Biblioteca, la ficha de un juego o el menú de perfiles. El selector ofrece únicamente las interfaces habilitadas por el perfil.
- XMB está conectado al arranque, al selector y al asistente con su propia vista previa y su tutorial por perfil. La navegación horizontal recorre plataformas y la vertical recorre juegos, con retorno circular. Abrir una ficha y volver conserva la selección. [XMB](INTERFACE_XMB.md)
- Librero utiliza un mueble 3D y agrupa juegos por plataforma. El selector, el inicio y la vista previa abren la misma escena. El usuario confirmó el recorrido físico de Librero. La verificación automatizada de las tres interfaces incluye el nuevo acceso a la barra de XMB con cruceta y stick y la activación de sus tres botones. Queda repetir ese recorrido de XMB con el mando físico. [Cuadrícula](INTERFACE_GRID.md) · [Librero](INTERFACE_SHELF.md) · [Orden de desarrollo](ROADMAP.md)
- Volver desde Biblioteca recupera la página y el juego de Cuadrícula, la plataforma y el juego de XMB, o el estante y el juego de Librero. Volver a Biblioteca tras consultar una ficha o sus recursos conserva la búsqueda y la página.
