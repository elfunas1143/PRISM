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
