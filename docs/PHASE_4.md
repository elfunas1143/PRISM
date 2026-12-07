# Fase 4

Cuadrícula funcional, carpetas, filtros, diseños, widgets básicos, edición y selector de interfaces. Requisitos de origen: [INTERFACE_GRID.md](INTERFACE_GRID.md).

| ID | Criterio | Evidencia prevista |
| --- | --- | --- |
| F4-01 | Navegar por la biblioteca real en una cuadrícula y consultar el juego seleccionado | Selección con mando, páginas, ficha y estado sin juegos |
| F4-02 | Mostrar la presentación de la selección encima de la cuadrícula y poder ocultarla | Ajuste de división, presentación actualizada al cambiar de juego y acceso con mando |
| F4-03 | Colecciones por plataforma, género, franquicia, tienda, instalación, favoritos, recientes, estado, etiquetas y sus combinaciones | Consulta combinada por perfil, valores disponibles, colección activa guardada por perfil y elegida con mando |
| F4-04 | Navegación por páginas, desplazamiento horizontal continuo o vertical continuo, y tamaños predefinidos | Preferencia por perfil, recorrido con mando en los tres modos y en cada tamaño |
| F4-05 | Diseño editable por perfil: posiciones libres, huecos y reorganización directa | Mover y dejar huecos con mando y ratón, persistencia y respaldo, juegos nuevos al final del diseño sin ocupar huecos |
| F4-06 | Carpetas manuales y automáticas por filtros, abiertas en ventana o a pantalla completa | Crear, renombrar, llenar y eliminar carpetas; carpeta automática actualizada al cambiar la biblioteca |
| F4-07 | Widgets oficiales básicos e imágenes o GIF en celdas | Reloj, último juego y tiempo jugado; imagen local en una celda; persistencia en el diseño |
| F4-08 | Selector de interfaces accesible desde la Cuadrícula | Cambio de interfaz con mando y vuelta a la Cuadrícula |

Fuera de esta fase, según [ROADMAP.md](ROADMAP.md): la inspección 3D, las cajas virtuales y los discos (fase 5), los widgets comunitarios y su editor (fase 11), la sección de música (fase 8) y los videos (fase 9). Los colores de fondo de iconos, fondos animados y transiciones son propuestas no definitivas.

## Estado

- F4-01 y F4-02: implementados en la fase 1 y cubiertos por la regresión de mando.
- F4-08: el selector de interfaces existe desde la fase 1 (Opciones → Cambiar de interfaz) y la regresión lo recorre.
- F4-03: verificado con pruebas automáticas y regresión de mando. Esquema 20 (`grid_preferences`, que guarda también el modo de navegación y el tamaño de F4-04).
- F4-04 y F4-05: verificados con pruebas automáticas y regresión de mando en los tres modos y los tres tamaños. Esquema 21 (`grid_cells`).
- F4-06: verificado con pruebas automáticas y regresión de mando. Esquema 22 (`grid_folders`, `grid_folder_games` y celdas de carpeta en `grid_cells`).
- F4-07: verificado con pruebas automáticas (incluido el decodificador GIF) y regresión de mando. Esquema 23 (`grid_widgets` y celdas de widget).
- La fase 4 queda implementada: F4-01 a F4-08 verificados.

## Decisiones de diseño

- Una colección combina criterios: dentro de un criterio basta con coincidir con uno de sus valores, y entre criterios deben cumplirse todos. Los valores de género, franquicia y etiquetas salen de los metadatos y se separan por comas o punto y coma. Se comparan sin distinguir mayúsculas, igual que la biblioteca. Recientes ordena por el último lanzamiento del perfil.
- La Cuadrícula usa un control propio (`GridSurface`) en lugar de `ItemList`, que no admite huecos ni desplazamiento horizontal. Cada celda es un botón y la navegación se calcula por celdas: a lo largo de una línea se toma la siguiente celda enfocable, y al cruzar de línea, la más cercana de la siguiente línea que tenga alguna. Los iconos se cargan cuando la celda se acerca a la zona visible.
- Cada tamaño fija la forma: pequeño 8 × 4, mediano 6 × 3 y grande 4 × 2. Las columnas (o las filas en horizontal) no dependen del ancho de la ventana, para que las posiciones del diseño sean estables; el tamaño de la celda se ajusta al espacio. Las posiciones son índices lineales: por filas en páginas y vertical, por columnas en horizontal.
- El diseño libre pertenece a la biblioteca completa (colección Todos los juegos), con uno por perfil. Una colección filtrada se muestra en su propio orden y no se edita. Los juegos sin posición siguen al último colocado, de modo que los nuevos nunca ocupan un hueco elegido por el usuario. En la vista por páginas, la edición muestra la página entera y una página vacía adicional al final. Para mover entre páginas lejanas se recomienda la vista vertical.
- Las carpetas son celdas del diseño libre de cada perfil. Una carpeta manual contiene los juegos que se le asignan, que salen de la cuadrícula principal; un juego está como mucho en una carpeta manual por perfil. Una carpeta automática guarda un `GameFilter` y solo muestra lo que coincide, sin mover nada. Al convertir una manual en automática o eliminarla, sus juegos vuelven al final de la cuadrícula. Soltar un juego sobre una carpeta manual en el editor lo mete dentro. Las carpetas solo aparecen en la colección Todos los juegos.
- Widgets oficiales básicos: reloj (se actualiza cada 15 s), último juego (Confirmar lo vuelve a lanzar) y tiempo jugado (Confirmar abre las estadísticas). Las celdas de imagen guardan una copia gestionada en `data/grid-media`, nombrada por su SHA-256 y eliminada cuando ningún widget la usa. Como los demás recursos gestionados, los respaldos conservan la referencia y no los bytes. Los GIF animados respetan Reducir movimiento: con esa opción solo se muestra el primer fotograma.
