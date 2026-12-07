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
- F5-07 verificado en Windows y en el portable. Imagen, CBZ y PDF con Windows.Data.Pdf comparten navegación, zoom, desplazamiento, pantalla completa y última página por perfil y juego (esquema 25).
- F5-08 verificado. `data/models/<formato>.glb|.gltf` (del usuario) y `models/` junto al ejecutable (oficiales) sustituyen al modelo procedural si cumplen el contrato: el pivote de su plantilla, `Medium1`…`MediumN` hasta la capacidad del formato y medidas exteriores (las efectivas, incluidas las personalizadas) con una diferencia máxima del 15 %. Los que no cumplen se ignoran y el log registra el motivo. Se conservan sus materiales PBR y se usan sus animaciones `Open` y `Medium<N>Extract`. La regresión exporta el modelo procedural a GLB con animaciones propias y lo carga con arte, discos y material. Lo abre y saca un disco mediante esas animaciones y rechaza un GLB sin pivote. Los modelos artísticos de mayor calidad con licencia compatible son contenido y quedan para las fases 11 y 12 (ver [TECHNICAL_PENDING.md](TECHNICAL_PENDING.md)).
- F5-09 verificado. Cada formato lleva su clasificación (verificada, aproximada, personalizada o plantilla virtual) y su fuente bilingüe, visibles en la ficha del formato. Hay 19 formatos:
  - Formatos nuevos: long box de PS1, jewel PAL de PS1, caja de PS3, caja de 3DS, caja europea de DS, caja japonesa de GameCube, SteelBook de disco, SteelBook de Switch y Big Box de PC.
  - Se reutilizan los formatos equivalentes: el DVD de PC usa la caja de DVD y el jewel de PC, la caja jewel.
  - Asignación por región (`GameDetails.Region`) y edición (`GameEntry.Edition` y formato de distribución). Se aplica solo con evidencia de un formato distinto y, si no la hay, se conserva el compartido.
  - Medidas personalizadas por juego (esquema 26) desde el diálogo **Formato físico**, con teclado virtual, validación de 1 a 600 mm (grosor desde 0,5 mm) y restablecimiento al desmarcar la casilla.
  - Criterio de clasificación en [DECISIONS.md](DECISIONS.md) (2026-12-07). Las medidas aproximadas pasarán a verificadas cuando haya mediciones reales.
- **Fase 5 cerrada el 2026-12-07.**

## Contrato de modelos (F5-01)

- Unidades: 1 unidad = 100 mm. El origen es el centro del modelo cerrado, el frente mira a +Z, arriba es +Y y el lomo está en -X.
- Nodos: `InspectionModel` contiene el cuerpo; la tapa gira en `CaseHinge` (eje Y, en el borde del lomo, -165° abierta) o `BoxFlap` (eje X, en el borde superior trasero, -115° abierta). Cada soporte es `Medium1`…`MediumN`, con su posición de reposo y una posición de extracción.
- Superficies identificables: `FrontCover`, `BackCover`, `Spine`, `Interior`, `DiscLabel` y `CartridgeLabel`. Toman el recurso del mismo nombre y, si no existe, no se crean: la superficie física queda vacía.
- Animaciones: abrir, cerrar, extraer y guardar duran 0,35 s. Con Reducir movimiento se aplican al instante. Un GLB puede incluir `Open` (tapa, de cerrada a abierta) y `Medium<N>Extract` (soporte N, de reposo a extraído), que sustituyen a las procedurales y se invierten para cerrar o guardar.
- Un modelo GLB/glTF expone los mismos nodos. El visor le aplica el arte del juego a las superficies, oculta las que no tienen arte y los soportes que sobran, y anima sus pivotes. Las animaciones incluidas en el archivo todavía no se usan.

## Decisiones de diseño

- Las medidas son exteriores, en milímetros, con el ancho del frente primero. La clasificación y la fuente de cada una están en `PhysicalFormats.All`, y la interfaz las muestra. PS3 tiene caja propia; PS4, PS5 y Xbox One/Series comparten la caja Blu-ray de consola.
- La propuesta automática solo reconoce nombres de plataforma completos, sin adivinar por coincidencias parciales: una consola desconocida recibe la caja virtual. Los juegos de tiendas, ejecutables y nube reciben el folleto digital.
- El código del folleto se deriva del juego para que no cambie. Usa un formato `PL-XXXX-XXXX-XXXX` que no coincide con ninguna clave de tienda conocida y siempre se rotula como no canjeable.
- Un juego físico se lanza desde el disco o cartucho extraído. El folleto y la caja virtual lanzan directamente.
- Botón de inspección: X de Xbox o tecla F4. Si el botón izquierdo confirma o retrocede, inspecciona la pulsación del stick derecho.
- En el visor: cruceta o stick izquierdo giran en pasos de 15°, el stick derecho gira de forma continua, los gatillos, la rueda y +/- hacen zoom, los hombros cambian de vista (frente, reverso, lomo, interior), Confirmar abre, saca y juega, Opciones lleva a las acciones y Atrás deshace un paso.
