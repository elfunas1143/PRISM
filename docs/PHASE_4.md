# Fase 4

Cuadrícula funcional, carpetas, filtros, diseños, widgets básicos, edición y selector de interfaces. Requisitos de origen: [INTERFACE_GRID.md](INTERFACE_GRID.md).

| ID | Criterio | Evidencia prevista |
| --- | --- | --- |
| F4-01 | Navegar por la biblioteca real en una cuadrícula y consultar el juego seleccionado | Selección con mando, páginas, ficha y estado sin juegos |
| F4-02 | Mostrar la presentación de la selección encima de la cuadrícula y poder ocultarla | Ajuste de división, presentación actualizada al cambiar de juego y acceso con mando |
| F4-03 | Colecciones por plataforma, género, franquicia, tienda, instalación, favoritos, recientes, estado, etiquetas y sus combinaciones | Consulta combinada por perfil, valores disponibles, colección activa guardada por perfil y elegida con mando |
| F4-04 | Navegación por páginas, desplazamiento horizontal continuo o vertical continuo, y tamaños predefinidos | Preferencia por perfil, recorrido con mando en los tres modos y en cada tamaño |
| F4-05 | Diseño editable por perfil: posiciones libres, huecos y reorganización directa | Mover y dejar huecos con mando y ratón, persistencia y respaldo, juegos nuevos en el primer hueco libre |
| F4-06 | Carpetas manuales y automáticas por filtros, abiertas en ventana o a pantalla completa | Crear, renombrar, llenar y eliminar carpetas; carpeta automática actualizada al cambiar la biblioteca |
| F4-07 | Widgets oficiales básicos e imágenes o GIF en celdas | Reloj, último juego y tiempo jugado; imagen local en una celda; persistencia en el diseño |
| F4-08 | Selector de interfaces accesible desde la Cuadrícula | Cambio de interfaz con mando y vuelta a la Cuadrícula |

Fuera de esta fase, según [ROADMAP.md](ROADMAP.md): la inspección 3D, las cajas virtuales y los discos (fase 5), los widgets comunitarios y su editor (fase 11), la sección de música (fase 8) y los videos (fase 9). Los colores de fondo de iconos, fondos animados y transiciones son propuestas no definitivas.

## Estado

- F4-01 y F4-02: implementados en la fase 1 y cubiertos por la regresión de mando.
- F4-08: el selector de interfaces existe desde la fase 1 (Opciones → Cambiar de interfaz) y la regresión lo recorre.
- F4-03: verificado con pruebas automáticas y regresión de mando. Esquema 20 (`grid_preferences`, que guarda también el modo de navegación y el tamaño de F4-04).
- F4-04 a F4-07: pendientes.

## Decisiones de diseño

- Una colección combina criterios: dentro de un criterio basta con coincidir con uno de sus valores, y entre criterios deben cumplirse todos. Los valores de género, franquicia y etiquetas salen de los metadatos y se separan por comas o punto y coma. Se comparan sin distinguir mayúsculas, igual que la biblioteca. Recientes ordena por el último lanzamiento del perfil.
