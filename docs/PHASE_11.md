# Fase 11

Paquetes comunitarios seguros, editor y modelos adicionales. Requisitos de origen: [COMMUNITY_CONTENT.md](COMMUNITY_CONTENT.md), [MODELS_3D.md](MODELS_3D.md) y el punto 11 de [ROADMAP.md](ROADMAP.md).

| ID | Criterio | Evidencia |
| --- | --- | --- |
| F11-01 | Paquetes locales instalables, sin tienda ni servidor | `CommunityPackageTests`; regresión (instalación desde el menú universal) |
| F11-02 | Manifiesto con id, nombre, autor, versión, licencia, compatibilidad, recursos, dependencias y atribución | `ManifestsAndResourcesAreChecked`, `DependenciesAreRequiredAndProtected` |
| F11-03 | Validación de formatos, rutas, tamaños, archivos comprimidos y referencias; sin traversal, ejecución ni acceso fuera del paquete | `UnsafeEntriesAreRefused`, `ManifestsAndResourcesAreChecked`, `ResourcesResolveOnlyInsideEnabledPackages`; regresión con un paquete malicioso |
| F11-04 | Tipos: modelos por formato, TV, tornamesa, plantillas (caja virtual y folleto), widgets, materiales y decoraciones | Pruebas del núcleo; regresión de cada tipo |
| F11-05 | Instalar, actualizar, activar o desactivar y desinstalar; las dependencias se protegen | Pruebas del núcleo; regresión |
| F11-06 | Atribuciones y licencias visibles; no redistribuir recursos sin licencia | La licencia es obligatoria; la ficha la muestra antes de instalar y en la lista |
| F11-07 | Widgets con API limitada y declarativos, con aislamiento verificable | `WidgetsAreDeclarativeAndBounded`; los widgets solo son datos (ver abajo) |
| F11-08 | Editor integrado de widgets con navegación por mando | Regresión (`CheckCommunityPackages`) |
| F11-09 | Modelos y plantillas oficiales para TV, tornamesa, caja virtual y folleto | Paquete oficial CC0 generado por código, instalado por la versión portable |
| F11-10 | Contrato de dimensiones, pivotes, UV, anclajes y animaciones antes de importar | Sección «Contrato de modelos» |
| F11-11 | La importación no modifica el código ni el programa | Los paquetes viven en `<datos>/packages`; ningún recurso se ejecuta |
| F11-12 | Integración en las tres interfaces y con mando | Menú universal en las tres; widgets en Cuadrícula y Librero (la XMB no lleva widgets por decisión de la fase 7); modelos de caja y plantillas también en la presentación de la XMB |

## Estado

Fase cerrada el 2026-12-07 (Claude Code), verificada en Windows 11. Pendientes: la revisión visual del usuario y la calidad artística de los modelos (fase 12).

## Formato de paquete

- **Archivo:** un ZIP con extensión `.plpack` (también se acepta `.zip`). En la raíz va `manifest.json`.
- **Tipos de archivo permitidos:** `json`, `glb`, `gltf`, `bin`, `png`, `jpg`, `jpeg`, `webp`, `gif`, `txt` y `md`.
- **Límites:** 2000 entradas, 64 MB por archivo, 256 MB en total y una relación de compresión de 100 como máximo.

```json
{
  "id": "studio.retro-pack",
  "name": "Retro pack",
  "author": "Studio",
  "version": "1.2.0",
  "license": "CC-BY-4.0",
  "attribution": "Modelos de Studio, CC BY 4.0",
  "description": "…",
  "launcher": "0.11.0",
  "dependencies": [{ "id": "studio.base", "version": "1.0" }],
  "resources": [
    { "type": "model", "name": "DVD", "file": "models/dvd.glb", "format": "dvd-case" },
    { "type": "tv-model", "name": "CRT", "file": "models/tv.glb" },
    { "type": "turntable-model", "name": "Deck", "file": "models/deck.glb" },
    { "type": "template", "name": "Azul", "for": "virtual-case", "color": "#1b2a4a", "textColor": "#ffffff", "file": "art/back.png" },
    { "type": "template", "name": "Sepia", "for": "booklet", "color": "#e9dcc0", "textColor": "#3b2a1a" },
    { "type": "material", "name": "Nogal", "material": "wood", "color": "#5b3a22", "texture": "art/wood.png" },
    { "type": "decoration", "name": "Estrellas", "file": "art/stars.png" },
    { "type": "widget", "name": "Reloj", "file": "widgets/clock.json" }
  ]
}
```

### Validación antes de escribir nada

1. **Archivo comprimido** (`SafeArchive`): se rechazan las rutas absolutas, `..`, las unidades, los flujos alternativos, los nombres de dispositivo, los duplicados, los tipos no permitidos, los tamaños excesivos y las bombas de compresión.
2. **Manifiesto:**
   - Id de 3 a 64 caracteres en minúsculas.
   - Nombre, autor y licencia obligatorios.
   - Versión válida.
   - Versión mínima del launcher.
   - Dependencias instaladas con la versión pedida.
3. **Recursos:**
   - Todo archivo citado existe en el paquete con una ruta normalizada.
   - Las imágenes se reconocen por su firma: PNG, JPEG, WebP o GIF.
   - Los modelos son glTF 2.0: se comprueban la cabecera GLB, su longitud y el bloque JSON. Una referencia (`uri`) fuera del paquete, absoluta o con esquema (`file:`, `http:`) se rechaza; solo se admiten `data:` y rutas internas que existan.
   - El formato físico de un modelo existe en el catálogo.
   - Materiales y plantillas usan valores cerrados y colores `#rrggbb` o `#rrggbbaa`.
   - Los widgets se validan como se describe más abajo.
4. **Instalación atómica:** se extrae en `<id>.incoming` y la versión anterior pasa a `<id>.previous` hasta registrar la nueva; si algo falla, se restaura. La misma versión, o una anterior, se rechaza.
5. **Uso:** un recurso solo se resuelve si su paquete está instalado y activo, el archivo está declarado y la ruta final queda dentro de la carpeta del paquete.

### Widgets declarativos

- **Estructura:** un fondo y hasta 32 elementos `text`, `rect` o `image`, con posición y tamaño en fracciones (0–1), color, alineación, radio y tamaño de letra acotados.
- **Valores en vivo:** los textos pueden mostrar una lista cerrada de valores: `{time}`, `{date}`, `{weekday}`, `{profile}`, `{last_game}`, `{play_time}`, `{games}`, `{battery}` y `{music}`. Se actualizan cada segundo.
- **Aislamiento verificable:** no hay scripts, expresiones, red ni archivos fuera del paquete. El JSON tiene una profundidad máxima de 8 y cualquier tipo o propiedad desconocida se rechaza. El launcher lo dibuja con controles propios en un `SubViewport`, sin entrada (`GuiDisableInput`).
- **Uso:** en la Cuadrícula es una casilla y en la base del Librero, una lámina. Se guarda como referencia `package:<id>/<archivo>`: sigue al paquete y desaparece si este se desactiva o desinstala. Las imágenes y decoraciones se copian a las imágenes del launcher y se conservan.

### Editor de widgets

Se abre desde el menú universal › Contenido comunitario › Editor de widgets…

- **Campos:** nombre, ancho y alto con deslizadores, y fondo con una paleta.
- **Elementos:** se añaden textos (con «Insertar valor…»), rectángulos e imágenes, y se ajustan con deslizadores manejables con la cruceta: posición, tamaño, letra y redondeo. También color, alineación e imagen.
- **Vista previa:** en vivo, con los valores reales.
- **Guardar e instalar:** crea el paquete del usuario `user.<nombre>` con la licencia «Obra propia» y atribución al perfil. Cada vez que se guarda, sube la versión de parche.
- **Exportar:** escribe un `.plpack` comprobado para compartirlo.
- **Edición posterior:** un widget propio se puede volver a abrir.

## Contrato de modelos

| Recurso | Unidades y orientación | Nodos obligatorios | Encaje |
| --- | --- | --- | --- |
| Caja por formato (`model`) | Metros; frente hacia +Z; Y arriba | `CaseHinge` (cajas con bisagra) o `BoxFlap` (cartón), `Medium1…N` según la capacidad del formato; superficies opcionales `FrontCover`, `BackCover`, `Spine` e `Interior`, con UV 0–1 | Medidas exteriores dentro del 15 % del formato (ver PHASE_5). Animaciones opcionales `Open` y `Medium<n>Extract` |
| Televisor (`tv-model`) | Cualquier escala; frente hacia +Z; base en su punto más bajo | Malla `Screen` con UV 0–1: recibe la imagen y el sombreador de TV | Se escala para medir 12,2 unidades de ancho sobre el mueble |
| Tornamesa (`turntable-model`) | Cualquier escala; frente hacia +Z | `Platter`: origen en el centro de la superficie del plato, gira en Y y recibe el disco. `Tonearm`: origen en el pivote; el brazo apunta a +Z en reposo y gira −30° sobre el disco | Se escala a 450 mm (4,5 unidades) de ancho; el disco conserva su tamaño real |

Un modelo que no cumple su contrato se ignora con un aviso en el registro y se usa el procedural. Los materiales PBR del archivo se conservan.

## Paquete oficial

`projectlauncher.official` 1.0.0, CC0 1.0. Lo genera el propio programa (`--build-official-package <ruta>`); `scripts/Package.ps1` lo deja en `packages/` junto al ejecutable y el launcher lo instala al iniciar si falta o es más nuevo.

- **Televisores:** uno portátil de los años 80 y un monitor de estudio, en GLB.
- **Tornamesa:** una de maleta, en GLB.
- **Plantillas:**
  - De caja virtual: Medianoche, con fondo de puntos, y Blanco clásico.
  - De folleto: Sepia.
- **Materiales:** nogal con textura, laca roja, pizarra y terciopelo verde.
- **Decoraciones:** estrellas y un póster de atardecer.
- **Widgets:** reloj grande, tarjeta de jugador y «Ahora suena».

Todo es original, generado por código con primitivas e imágenes calculadas. No se redistribuyen recursos de terceros.

## Evidencia (2026-12-07, Windows 11)

- **`CommunityPackageTests`, 15 pruebas de las 220 .NET:**
  - Instalación, actualización, lista y desinstalación.
  - Resolución solo dentro de paquetes activos.
  - Elecciones que sobreviven o se descartan con las versiones.
  - Cinco entradas peligrosas: traversal, ruta absoluta, `.exe`, `.dll` y `.ps1`.
  - 18 manifiestos o recursos inválidos, entre ellos GLB falso, `uri` externa o `file:`, imagen falsa, material o plantilla desconocidos y widgets con elementos desconocidos o imágenes ausentes.
  - Dependencias.
  - Límites de los widgets.
  - Respaldo y restauración con paquetes.
  - Restablecimiento, que conserva los paquetes y olvida las elecciones.
- **Regresión con mando (`CheckCommunityPackages`), sin ventana y en escritorio:**
  - Generación del paquete oficial.
  - Rechazo de un paquete con `../evil.png` sin escribir nada.
  - Instalación con licencia y atribución visibles.
  - Elección de TV, tornamesa y plantillas, y su uso en el Librero: pantalla del GLB con el sombreador de TV, y plato y brazo del modelo.
  - Plantilla aplicada a la caja virtual.
  - Material aplicado al mueble.
  - Widget del paquete en la base del Librero (textura en vivo con la hora) y en la Cuadrícula.
  - Desactivación y reactivación.
  - Editor: añadir un texto, moverlo con la cruceta, insertar `{profile}`, vista previa, exportar, guardar e instalar, y reeditar (1.0.1).
  - Desinstalación confirmada.
- **Inspección:** un modelo de caja elegido desde un paquete se usa antes que la carpeta `models`.
- **Portable** `build/portable-dfb71b9c`:
  - El paquete oficial se genera durante el empaquetado y se instala en el arranque de las comprobaciones de inicio y de mando.
  - La regresión completa pasa.

## Límites y pendientes

- **Calidad artística (fase 12):** los modelos oficiales son de primitivas. Mejorarlos con Blender automatizado o con recursos externos de licencia compatible queda para el pulido. El usuario puede instalar los suyos con el contrato descrito.
- **Errores de validación:** desde la fase 12 (F12-04), el motivo concreto del rechazo se muestra en el idioma de la interfaz (por ejemplo «…: el archivo art/x.png no está en el paquete»).
- **Fuera de alcance por diseño:** no hay tienda ni servidor comunitario, ni widgets con código.
- **Revisión visual del usuario:** pendiente.
