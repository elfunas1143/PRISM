# Fase 6

Librero tridimensional. Requisitos de origen: [INTERFACE_SHELF.md](INTERFACE_SHELF.md), [MODELS_3D.md](MODELS_3D.md) y las decisiones del 2026-12-07 en [DECISIONS.md](DECISIONS.md) (lanzamiento directo y botón de inspección).

| ID | Criterio | Evidencia prevista |
| --- | --- | --- |
| F6-01 | Mueble 3D generado a partir de plataformas y juegos (adelantado en F1-13) | Escena con cámara, filas, ancho común, navegación y fichas |
| F6-02 | Integración en vistas previas, arranque, tutorial y selector (adelantado en F1-13) | Vista previa aislada, cambio de interfaz y tutorial persistente |
| F6-03 | Cajas con las dimensiones reales de su formato (incluidas las personalizadas), lomo hacia fuera; ancho del mueble según la fila físicamente más larga y altura común suficiente para el formato más alto | Pruebas de la disposición; regresión con formatos de alturas distintas |
| F6-04 | Cada estante es una plataforma o una colección manual o automática; colecciones con nombre compartidas con XMB | Pruebas del núcleo; crear, añadir, editar y eliminar desde el Librero con mando |
| F6-05 | Orden automático (título, año, último jugado) y manual de juegos y de estantes | Pruebas del núcleo; reordenar con mando |
| F6-06 | Botones visibles para jugar directamente y para inspeccionar la caja; en la inspección se saca el disco o cartucho y se juega | Regresión con mando y ratón |
| F6-07 | Cámara centrada en la selección y limitada a la habitación: paredes, parte superior, base y suelo en los extremos; presets de zoom | Regresión de los límites y de los presets |
| F6-08 | Caja seleccionada que sobresale y panel flotante de información | Regresión |
| F6-09 | Personalización de color, material y textura del mueble, las paredes y el suelo | Pruebas de validación y regresión del diálogo |
| F6-10 | Iluminación personalizable (intensidad, temperatura, sombras) y ciclo de día y noche | Pruebas y regresión |
| F6-11 | Base decorativa: lienzo de imágenes, GIF y widgets con posición, escala y rotación libres, que crece con el ancho | Pruebas del núcleo; editor con mando |
| F6-12 | Mueble musical junto al librero y TV en su posición de la habitación | Geometría presente; su función llega en las fases 8 y 9 |
| F6-13 | Solo se cargan los recursos próximos: lomos cercanos con caché, geometría procedural, sin miles de modelos a la vez | Regresión con una fila larga |

## Estado

- F6-01 y F6-02: verificados en F1-13.
- Núcleo (2026-12-07), esquema 27:
  - `ShelfStore`: preferencias validadas por perfil, filas por plataforma y colección, orden de juegos y estantes, y decoración de la base con límites.
  - `UserCollections`: colecciones con nombre, manuales o con filtro, por perfil.
  - `PhysicalFormats.AssignMany`: asignación en bloque.
  - `GridMedia` conserva las imágenes y texturas que usa el Librero.
  - Cubierto por `ShelfTests`.
- Escena (2026-12-07), verificada con `Test.ps1 -Desktop` y su regresión de mando:
  - F6-03: cajas con las medidas efectivas de su formato, con el lomo hacia fuera. El folleto digital se coloca de frente con su portada, a su tamaño real de 100 × 150 × 1,2 mm.
  - F6-04: colecciones manuales y automáticas como estantes. Se crean, se editan, se les añaden y quitan juegos y se eliminan con confirmación.
  - F6-05: orden por título, año, jugado recientemente o manual. Mover un juego o un estante pasa el orden a manual.
  - F6-06: panel flotante con los botones Jugar e Inspeccionar caja. Confirmar juega directamente y F4/X inspecciona. Al cerrar la inspección, el Librero se recoloca.
  - F6-07: cámara limitada por las paredes, el techo y el suelo; presets Cercano, Normal y Lejano con los hombros, +/- o Ctrl+rueda, recordados por perfil.
  - F6-08: la caja seleccionada sobresale 45 mm; el panel muestra el título, el estante y la posición, el formato con sus medidas, el año y el tiempo jugado.
  - F6-09: color, material (madera, pintado, lacado, metal, piedra o tela, con veta procedural) y textura propia para el mueble, las paredes y el suelo.
  - F6-10: intensidad, temperatura de color (2700–6500 K), sombras y ciclo de día y noche desactivado, por la hora del equipo, de día o de noche, con ventana, sol y lámpara de techo.
  - F6-11: base decorativa con stickers o pósteres (imagen o GIF animado) y widgets de reloj, último juego y tiempo jugado. Se mueven con la cruceta, se giran con los hombros y se escalan con los gatillos o +/-.
  - F6-12: TV a la izquierda y mueble musical con tocadiscos a la derecha. Su función llega en las fases 8 y 9.
  - F6-13: solo se dibujan las cajas y los estantes del encuadre, con búsqueda binaria; el arte se carga bajo demanda con una caché de 256 texturas; la disposición física se calcula con `AssignMany`.
- Regresión de mando (sin ventana y en escritorio):
  - Formato y tamaño real del folleto; panel con Jugar e Inspeccionar caja.
  - Selección con el ratón a través del panel; zoom con los hombros, recordado; límite de la cámara en el extremo izquierdo.
  - Jugar con Confirmar y con el botón; inspección con retorno a la misma caja; ficha y retorno.
  - Colección: nombre vacío rechazado, creación, añadir un juego, quitarlo, renombrarla y eliminarla con confirmación.
  - Mover juego y estante con el mando; vista y orden de vuelta al automático.
  - Habitación: material metálico y color de las paredes, con rechazo de una textura inexistente. Iluminación nocturna sin sombras.
  - Base: reloj movido, girado y escalado con el mando, GIF animado y retirada desde Opciones.
- `Package.ps1`: `build/portable-55991a1c/ProjectLauncher.exe` verificado.
- **Fase 6 cerrada el 2026-12-07.**
  - Pendiente visual: tu revisión en pantalla completa. Las capturas automáticas son de la ventana de prueba de 640 × 360.
  - Las transiciones animadas de la cámara son una propuesta visual a validar y quedan para el pulido de la fase 12; hoy la cámara salta a la selección, lo que también respeta Reducir movimiento.
