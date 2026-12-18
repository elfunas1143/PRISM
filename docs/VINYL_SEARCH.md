# Búsqueda y extracción de vinilos

Referencia técnica de la búsqueda de fotos de discos de vinilo y del recorte del disco (2026-12-18). La guía de uso está en `USER_GUIDE.md`; las decisiones, en `DESIGN_SPEC.md`.

## Piezas

| Archivo | Qué hace |
| --- | --- |
| `ProjectLauncher.Core/VinylImaging.cs` | `RgbaImage` (límite de 8192 px por lado y 40 Mpx), códec PNG propio (lectura y escritura con alfa) y huellas: SHA-256 exacto y dHash perceptual (`Similar` con distancia ≤ 6). |
| `ProjectLauncher.Core/VinylDetection.cs` | Detección y extracción en C# puro, sin GPU: `DiscDetector.Analyse`, `DiscEvaluator`, `IDiscSegmenter` (punto de extensión opcional para SAM 2). |
| `ProjectLauncher.Core/VinylCatalog.cs` | `DiscogsVinyl`, `MusicBrainzVinyl` (con Cover Art Archive) y `VinylQueries.Relevance` (si un texto de la web nombra el álbum). |
| `ProjectLauncher.Core/VinylSources.cs` | Fuentes y su orden (`VinylSources.All`), ajustes (`VinylSearchSettings`, `VinylSearchStore`), `WebImage` y `PublicWeb` (descargas de la web con protección SSRF). |
| `ProjectLauncher.Core/VinylArtworkSearch.cs` | Orquestador: niveles, colas de descarga y análisis, deduplicación, candidatos, `Automatic`, `Reprocess`, `AnalysisCache` y `VinylArchive`. |
| `ProjectLauncher/ProfilesScreen.VinylSearch.cs` | Pestaña «Arte del vinilo» y completado automático (`CompleteVinylArt`). |
| `ProjectLauncher/ProfilesScreen.ProviderSettings.cs` | Pantalla de proveedores de imágenes; la página Álbumes › Vinilo tiene el orden y las opciones de esta búsqueda. |
| `ProjectLauncher/VinylSourceRow.cs` | Fila arrastrable de un proveedor del vinilo en Ajustes. |

## Fuentes y orden predeterminado

1. **Discogs** (API oficial, token personal). Busca por título, artista, sello, número de catálogo y código de barras; solo ediciones cuyo formato incluye vinilo. Recorre las versiones del master y abre 5 ediciones, luego 10 y 20 si faltan discos aprovechables (búsqueda rápida: 5; ampliada: 10; profunda: 20). Revisa todas las imágenes de cada edición, principales y secundarias, y lee colores y variantes de las descripciones. Respeta 1 petición por segundo y el 429 con `Retry-After`. Sin token no se consulta.
2. **MusicBrainz · Cover Art Archive** (sin cuenta, User-Agent de PRISM, 1 petición por segundo). Busca el grupo de lanzamiento, ordena sus ediciones (primero las que son solo vinilo; las mixtas solo si sus imágenes indican el soporte) y revisa las imágenes Medium primero, y después Other, Front, Back y el resto. Una imagen Medium no se da por vinilo sin el análisis visual. Las ediciones sin vinilo no se usan. Recorre 4, 8 o 16 ediciones según el nivel.
3. **Bing Imágenes (no oficial)**: desactivada por defecto (ver más abajo). Sus resultados pasan por la misma detección; su relevancia se comprueba con `VinylQueries.Relevance`.

**Instrucción del usuario (2026-12-18):** se retiraron Brave Search y todo lo que dependía de él: las búsquedas en tiendas (iam8bit, Mondo, Fangamer, Laced Records, Materia, Black Screen Records, Data Discs, Ship to Shore, Limited Run Games, Bandcamp, VGMdb, Light in the Attic, Vinyl Me, Please, Rough Trade, Turntable Lab), las tiendas oficiales y los dominios propios, los límites y el contador de consultas, el generador de consultas web, la lectura de `robots.txt` y de las páginas de producto. Un orden guardado con esas fuentes las pierde al leerse (`VinylSearchSettings.Ordered`); la tabla `vinyl_search_usage` de la migración 60 queda sin uso.

### Bing

La API oficial de Bing Search se retiró el 11 de agosto de 2025. El proveedor «bing» de PRISM no usa esa API: lee la página pública de resultados de Bing (decisión D-R7-07), y las condiciones de Bing no permiten ese uso. Por eso:

- En la búsqueda de vinilos queda **desactivado por defecto**, aunque puede activarse en Ajustes › Proveedores de imágenes › Álbumes › Vinilo. No se borra ninguna configuración del usuario.
- En el resto del arte (juegos, portadas) sigue igual que antes.

No se usa Google Custom Search JSON API (se retirará en enero de 2027).

## Niveles

| Nivel | Discogs | Cover Art Archive |
| --- | --- | --- |
| Rápida (predeterminada) | 5 ediciones | 4 ediciones |
| Ampliada | 10 ediciones | 8 ediciones |
| Profunda (manual) | 20 ediciones | 16 ediciones |

Bing, si está activado, se consulta una vez por búsqueda con el título del álbum.

Cuándo se amplía o se para:

- La rápida pasa sola a la ampliada si encuentra menos de `Enough` (6) discos aprovechables y el ajuste «ampliar sola» está activo.
- La búsqueda se detiene en cuanto hay bastantes discos, salvo en la profunda.
- Si se repite la búsqueda con el mismo título a un nivel mayor, se reutiliza el estado y no se vuelven a descargar ni analizar las mismas fotos.

## Descarga y seguridad

- Como máximo 4 descargas y 2 análisis a la vez (ajustables de 1 a 8 y de 1 a 4).
- Tiempo máximo de 30 s por petición y de 10 s para conectar.
- Tamaño máximo `ArtworkProviders.MaxImageBytes`. Antes de decodificar se lee la cabecera y se rechaza la imagen si el formato real no es PNG, JPEG, WebP o GIF, o si sus dimensiones superan los límites.
- Las URL que vienen de la web solo se descargan por HTTPS con `PublicWeb.CreateClient`. Su `ConnectCallback` resuelve el nombre y rechaza direcciones privadas, locales, de enlace local, de difusión o reservadas, también después de las redirecciones. Así una URL externa no puede llegar a la red local.
- El fallo de un proveedor (HTTP, tiempo agotado, JSON roto) queda en `VinylSearchReport.Errors` y en `ProviderHealth`, y el resto continúa.
- Las claves nunca se escriben en los registros.
- Duplicados: el SHA-256 de cada descarga evita analizar dos veces la misma foto, y el dHash agrupa las que son casi iguales.
- La memoria es acotada:
  - La caché de análisis (`AnalysisCache`) guarda en memoria unos 120 análisis y se vacía al superarlos.
  - La detección trabaja sobre una copia de 640 px como máximo (`DiscDetector.WorkingSide`).
  - El recorte se hace siempre desde el original.

## Detección y extracción (`DiscDetector`)

Todo es visión artificial clásica en C#: no hay OpenCV, ni red neuronal, ni GPU. El proceso:

1. **Bordes**: Sobel sobre luminancia y croma, con supresión de no máximos.
2. **Centros candidatos**: votación tipo Hough a lo largo de la normal de cada borde. Los máximos locales se agrupan.
3. **Contorno**:
   - Desde cada centro se busca, por programación dinámica sobre un perfil polar, el borde exterior más coherente.
   - Se ajusta una elipse (Halíř-Flusser con RANSAC), así que se aceptan discos inclinados.
   - Hacia fuera, la elipse crece concéntricamente si el borde continúa.
4. **Anillos**:
   - Se mide la etiqueta central (tamaño y contraste), el orificio central, los surcos (variación periódica radial), el brillo irisado de los discos ópticos, la transparencia y la uniformidad.
   - La proporción entre la etiqueta y el disco, el tamaño relativo del orificio y la zona central transparente con anillo de apilado ayudan a separar un vinilo de un CD.
   - Los DVD y Blu-ray se reconocen por el brillo irisado o uniforme y por lo que dice la edición o la descripción.
5. **Puntuación** en log-odds de cada evidencia, sumada a lo que dice la procedencia (`DiscHints`: formato de la edición, descripción del producto o fuente):
   - Ninguna evidencia sola basta; una forma circular no es suficiente.
   - No se exige que estén todas, porque una foto promocional puede no mostrar surcos ni orificio.
6. **Varios discos**:
   - Cada disco es un candidato.
   - Se descartan los duplicados y las elipses fantasma contenidas dentro de un disco más completo.
   - Un disco tapado por otro se marca como superpuesto o incompleto.
   - El orden de los discos no se inventa: solo se numeran según su posición en la foto.
7. **Perspectiva**:
   - Una transformación afín lleva la elipse a un círculo.
   - Si el eje menor es menos de la mitad del mayor, la inclinación se considera demasiado fuerte para corregirla con fiabilidad: no se corrige y el disco no se ofrece como válido.
   - Los picture discs y las formas especiales no se deforman: la máscara sigue su silueta y no un círculo ideal.
8. **Fondo**:
   - Máscara alfa con el borde suavizado (antialias de alrededor de un píxel).
   - Lo que tapa el disco (manos, fundas, objetos) queda fuera cuando difiere del anillo que lo rodea.
   - En un disco transparente o translúcido no se interpreta la superficie como fondo. Si se ve el fondo a través, el resultado queda marcado («translúcido») y baja de calidad.
   - Nunca se rellena lo que no se ve.
9. **Textura**:
   - PNG cuadrado y transparente con el disco centrado y un margen mínimo.
   - Tamaño de 512, 1024 o 2048 según la resolución real del disco en la foto, sin ampliar nunca (un disco de menos de 512 px conserva su tamaño). Por debajo de 500 px se indica «resolución limitada».
   - El orificio central, cuando se detecta, queda transparente, como el agujero del modelo 3D de `ShelfRecords.cs`.

`IDiscSegmenter` (en `DiscDetector.Segmenter`) permite añadir más adelante un segmentador como SAM 2 en un proceso aparte. No se incluye: su tamaño (modelos de 40 MB a 900 MB más PyTorch) y la GPU que pide no encajan con la instalación estándar. Sin él, todo funciona igual.

## Evaluación (`DiscEvaluator`)

Cada disco recibe una de estas clases:

- Alta confianza.
- Confianza media.
- Confianza baja.
- Incompleto.
- Formato incierto.
- No válido.

La puntuación es explicable: `Reasons` lista cada factor con su peso, y la interfaz lo muestra. Se valoran:

- Coincidencia con el álbum y con la edición.
- Probabilidad de vinilo.
- Resolución real.
- Visibilidad, calidad del contorno e inclinación.
- Objetos superpuestos.
- Calidad de la extracción.

Lo que se descarta y lo que no se aplica solo:

- Un CD, DVD, Blu-ray, una etiqueta suelta o un objeto redondo cualquiera es «No válido» y nunca aparece entre los resultados.
- «Formato incierto» se oculta salvo que el usuario marque «Mostrar inciertos». Nunca se aplica automáticamente.
- El completado automático (`VinylArtworkSearch.Automatic`) solo aplica un vinilo o picture disc de alta confianza.

## Interfaz

**Pestaña «Arte del vinilo»** del administrador de imágenes de un álbum:

- La búsqueda empieza sola al abrir la pestaña. Los botones «Búsqueda ampliada» y «Búsqueda profunda» la llevan más lejos, y «Cancelar» la detiene.
- Los discos aparecen conforme se procesan (una cola que la interfaz vacía cada 0,35 s).
- Filtros: proveedor, edición, calidad y «Mostrar inciertos».
- Cada tarjeta muestra:
  - El disco procesado y su confianza.
  - El proveedor y la edición.
  - La resolución y el estado (recortado, perspectiva corregida, parcialmente oculto, translúcido). Si la foto tenía varios discos, cuál de ellos es.
- Al abrir un disco:
  - Vistas: el disco en uso junto al procesado, la foto original, o la comparación entre la original y el procesado.
  - Acciones: «Abrir la página de origen», «Reintentar el procesamiento» y «Usar este disco».
  - Si había otra imagen, se pide confirmación antes de reemplazarla, como en el resto del administrador.
- Lo que elige el usuario queda como manual y la búsqueda automática nunca lo sustituye (`MusicStore.AutomaticMay`).

**Completado automático** («Completar el álbum» y la biblioteca):

- Solo consulta Discogs y MusicBrainz, en la búsqueda rápida y sin ampliar.
- Solo aplica un disco de alta confianza. Si no hay, dice cuántos quedan para revisar a mano.

**Ajustes › Proveedores de imágenes › Álbumes › Vinilo**:

- Discogs, MusicBrainz · Cover Art Archive y Bing con interruptor (solo para el vinilo), orden por arrastre o ▲ ▼, y «Restablecer el orden predeterminado».
- Estado y último error de cada proveedor en la última búsqueda, y su tarjeta con la clave y «Comprobar la conexión».
- Nivel predeterminado, «ampliar sola» y «mostrar inciertos».

## Almacenamiento

- Ajustes: tabla `vinyl_search_settings` (JSON), de la migración 60; la restauración de fábrica la vacía. La tabla `vinyl_search_usage` de esa migración ya no se usa.
- La textura aplicada es la imagen «vinyl» del álbum en `MusicStore`, con su origen (proveedor, URL y edición · confianza).
- `music-art/vinyl/<álbum>/vinyl.json` (`VinylArchive`) guarda:
  - Proveedor y fuente, URL de la imagen y de la página, edición y fecha.
  - Dimensiones originales y procesadas, y las transformaciones.
  - Puntuación, razones, si la elección fue manual y el hash del original.
- La foto original solo se guarda si el proveedor lo permite (Cover Art Archive, con licencias abiertas). La de Discogs y la de la web no: Discogs pide no almacenar sus imágenes fuera de su servicio y las de la web son de sus titulares.
- Al cambiar o quitar el disco se borra su carpeta.

## Pruebas

- `VinylDetectionTests` (17 pruebas, 19 casos) y `SyntheticDiscs`: fotos dibujadas en el código, libres de derechos. Cubren:
  - Vinilo negro sobre blanco y sobre oscuro, de color, marmoleado, salpicado, transparente y picture disc.
  - Disco inclinado, con su funda, varios separados, superpuestos y parcialmente oculto.
  - CD, DVD y etiqueta suelta.
  - Funcionamiento sin segmentador.
- `VinylSearchTests` (15): respuestas simuladas de Discogs, MusicBrainz y CAA. Cubren:
  - 5, 10 y 20 ediciones; ediciones mixtas; álbum sin vinilo; título japonés; banda sonora.
  - Sin credenciales; proveedor caído; imagen corrupta; imagen duplicada; cancelación; selección manual; ajustes (y órdenes antiguos con fuentes retiradas); SSRF.
- Regresión con mando (`ProfilesScreen.Smoke.cs`): la pestaña del vinilo con una foto dibujada analizada por el detector real, la vista previa y la comparación, la búsqueda profunda, el completado automático y la página Álbumes › Vinilo de Ajustes.
- Las pruebas contra los servicios reales (`Category=Live`) no se han ejecutado: hace falta un token de Discogs.
