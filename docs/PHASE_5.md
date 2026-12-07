# Fase 5

Inspección 3D compartida, formatos físicos, cajas virtuales, folletos, manuales y multidisco. Requisitos de origen: [MODELS_3D.md](MODELS_3D.md), [INTERFACE_SHELF.md](INTERFACE_SHELF.md), [INTERFACE_XMB.md](INTERFACE_XMB.md) y la propuesta de controles de [REQUIREMENTS.md](REQUIREMENTS.md).

| ID | Criterio | Evidencia prevista |
| --- | --- | --- |
| F5-01 | Contrato de modelos: dimensiones, pivotes, orientación, superficies y animaciones definidos antes de importar paquetes | Contrato documentado y aplicado por los modelos procedurales |
| F5-02 | Catálogo de formatos físicos con medidas reales, reutilizados entre consolas equivalentes y separados cuando el formato difiere | Pruebas de equivalencias y separaciones; medidas no comprobadas marcadas |
| F5-03 | Asignación automática por plataforma, origen y discos, corregible por juego | Propuesta, elección manual, vuelta a automático, respaldo |
| F5-04 | Visor de inspección compartido: rotación libre, vistas preestablecidas, zoom, abrir, extraer y lanzar | Recorrido con mando desde ficha, Cuadrícula, Librero y XMB; retorno a la misma selección |
| F5-05 | Multidisco: todos los discos visibles dentro de la caja y extraíbles uno a uno | Caja multidisco con cada disco y selección del siguiente |
| F5-06 | Folleto digital y caja virtual como plantillas distintas: arte disponible, reverso con metadatos y código decorativo no canjeable | Folleto con metadatos reales y código; superficies sin arte vacías; lanzamiento sin código |
| F5-07 | Leer el manual desde la inspección | Manual en imagen, CBZ o PDF paginado con mando |
| F5-08 | Modelos GLB/glTF oficiales y comunitarios que cumplan el contrato, con PBR, anclajes y animaciones de apertura y extracción | Importación validada de un modelo de prueba con licencia compatible |
| F5-09 | Variantes regionales, ediciones especiales y formatos pendientes (long box de PS1, SteelBook, Big Box de PC y variantes de GameCube, DS y Switch) | Medidas verificadas y asignación por región o edición |

## Estado

- F5-01 a F5-06: verificados con pruebas automáticas y regresión de mando. Esquema 24 (`game_physical_formats`).
- F5-07: lectura de manuales en imagen y CBZ verificada con pruebas automáticas y regresión de mando. Falta PDF: el recurso se acepta y el lector explica que todavía no puede paginarlo (ver [TECHNICAL_PENDING.md](TECHNICAL_PENDING.md)).
- F5-08: verificado el cargador. `data/models/<formato>.glb|.gltf` (del usuario) y `models/` junto al ejecutable (oficiales) sustituyen al modelo procedural si cumplen el contrato: el pivote de su plantilla, `Medium1`…`MediumN` hasta la capacidad del formato y medidas exteriores cerradas con una diferencia máxima del 15 %. Los que no lo cumplen se ignoran y se registra el motivo en el log. La regresión exporta el modelo procedural a GLB, lo carga con arte y discos, lo abre y rechaza un GLB sin pivote. Siguen pendientes los modelos artísticos con PBR y licencia compatible, y los paquetes comunitarios seguros (fase 11).
- F5-09: bloqueado por falta de medidas verificables. Las fuentes públicas consultadas el 2026-12-06 no coinciden: el artículo de Wikipedia sobre cajas de DVD da 171,5 × 135 × 13 mm para Blu-ray, mientras que proveedores y anuncios dan para PS3 y PS4 entre 167 y 190 mm de alto y entre 13 y 15 mm de lomo. No hay medidas oficiales de las cajas de DS o 3DS ni de la caja de cartón de N64, y la medida del cartucho de N64 varía entre fuentes. Hace falta medir cajas reales (ancho × alto × grosor) o una ficha técnica del fabricante antes de añadir variantes o marcar formatos como verificados.

## Contrato de modelos (F5-01)

- Unidades: 1 unidad = 100 mm. El origen es el centro del modelo cerrado, el frente mira a +Z, arriba es +Y y el lomo está en -X.
- Nodos: `InspectionModel` contiene el cuerpo; la tapa gira en `CaseHinge` (eje Y, en el borde del lomo, -165° abierta) o `BoxFlap` (eje X, en el borde superior trasero, -115° abierta). Cada soporte es `Medium1`…`MediumN`, con su posición de reposo y una posición de extracción.
- Superficies identificables: `FrontCover`, `BackCover`, `Spine`, `Interior`, `DiscLabel` y `CartridgeLabel`. Toman el recurso del mismo nombre y, si no existe, no se crean: la superficie física queda vacía.
- Animaciones: abrir, cerrar, extraer y guardar duran 0,35 s. Con Reducir movimiento se aplican al instante.
- Un modelo GLB/glTF expone los mismos nodos. El visor le aplica el arte del juego a las superficies, oculta las que no tienen arte y los soportes que sobran, y anima sus pivotes. Las animaciones incluidas en el archivo todavía no se usan.

## Decisiones de diseño

- Las medidas son exteriores, en milímetros. Están comprobadas las de la caja jewel de CD, la caja jewel multidisco, la caja de DVD y la caja de Switch. Las de GameCube, Blu-ray de consola, DS y la caja de cartón de N64 son aproximadas y la interfaz lo indica. PS3, PS4 y PS5 comparten caja provisionalmente, hasta comprobar la equivalencia.
- La propuesta automática solo reconoce nombres de plataforma completos, sin adivinar por coincidencias parciales: una consola desconocida recibe la caja virtual. Los juegos de tiendas, ejecutables y nube reciben el folleto digital.
- El código del folleto se deriva del juego para que no cambie. Usa un formato `PL-XXXX-XXXX-XXXX` que no coincide con ninguna clave de tienda conocida y siempre se rotula como no canjeable.
- Un juego físico se lanza desde el disco o cartucho extraído. El folleto y la caja virtual lanzan directamente.
- Botón de inspección: X de Xbox o tecla F4. Si el botón izquierdo confirma o retrocede, inspecciona la pulsación del stick derecho.
- En el visor: cruceta o stick izquierdo giran en pasos de 15°, el stick derecho gira de forma continua, los gatillos, la rueda y +/- hacen zoom, los hombros cambian de vista (frente, reverso, lomo, interior), Confirmar abre, saca y juega, Opciones lleva a las acciones y Atrás deshace un paso.
