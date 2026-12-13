# Especificación de diseño vigente

Decisiones visuales y funcionales **aprobadas o pedidas por el usuario**, organizadas por sistema. Es la referencia para que una corrección no contradiga lo ya decidido. **No describe el estado de implementación** (ver [PROJECT_STATUS.md](PROJECT_STATUS.md) y [PENDING.md](PENDING.md)).

- Las marcas **(U)** son decisiones del usuario; **(T)**, decisiones técnicas tomadas dentro de la especificación, que el usuario puede cambiar. Entre paréntesis va el identificador original (D-…, R<n>-…) para buscar el detalle en el [archivo histórico](archive/INDEX.md).
- **Prevalencia:** una instrucción nueva del usuario sustituye a lo escrito aquí. Al aplicarla, actualiza este documento (cambia la regla y anota la fecha) en lugar de añadir una excepción.

## Principios generales (U)

- Las tres interfaces (Cuadrícula, Librero 3D, XMB) ocupan toda la ventana, sin recuadros grises, márgenes genéricos ni barra superior de navegación (D-R1-03). Cada una tiene su propia identidad visual, navegación, animaciones y sonidos.
- Comparten datos y sistemas: biblioteca, metadatos, proveedores, ejecución, emuladores, música, tráilers, descargas, almacenamiento, estadísticas, configuración y recursos.
- Componentes universales, iguales en las tres: menú universal, configuración, opciones del juego, buscador, teclado virtual, administrador de recursos, descargas, confirmaciones, estadísticas y perfiles.
- Todo se usa con mando, teclado y ratón. Indicaciones de controles permanentes, discretas, contextuales (solo del contexto activo) y con el estilo de cada interfaz.
- No se eliminan funcionalidades para simplificar. Español e inglés en todo texto visible. Windows 10 (1809+) y 11. El usuario nunca reconstruye su biblioteca ni reconfigura por un cambio.
- Resoluciones de 720p a 4K, ultrapanorámicas, ventana redimensionable, pantalla completa y sin bordes, con escalado automático.
- Confirmar lanza el juego directamente en las tres interfaces; la ficha se abre con su propio botón.
- Un juego no instalado se atenúa y muestra icono de descarga.
- Cambio de interfaz desde el menú universal, instantáneo, sin reiniciar y conservando música, descargas y ajustes; vuelve al inicio de la nueva interfaz (R16). Al volver de un juego se conservan interfaz y selección.
- **Suspendidos (U, D-R0-01, D-R0-02):** contenido comunitario (accesos, opciones y procesos ocultos; el código se conserva) y monitorización de rendimiento para el usuario. La importación manual de recursos propios sí se mantiene. No reactivar sin decisión expresa.

## Controles (U, D-R1-02, D-R2-07)

| Acción | Xbox | PlayStation | Teclado |
| --- | --- | --- | --- |
| Ejecutar | A | Cruz | Enter |
| Inspeccionar | X | Cuadrado | I |
| Opciones del juego | Y | Triángulo | O |
| Buscador | View | Share / Create | Ctrl+F |
| Menú universal | Menu | Options | Tab (F1 y F2 como alternativos) |
| Regresar o cancelar | B | Círculo | Esc |

- Las teclas son las mismas en todas las interfaces, actuales y futuras (instrucción del usuario: Ctrl+F y Tab sustituyen a F3 y F6). Tab abre el menú antes de mover el foco en una interfaz; dentro de una ventana sigue moviendo el foco. Un atajo puede llevar Ctrl, Mayús o Alt.
- Símbolos según el dispositivo; asignaciones personalizables; no actúan mientras se escribe ni provocan doble acción bajo una ventana; las no aplicables se desactivan.
- Regresar en el nivel principal de una interfaz no hace nada; en los demás contextos regresa un nivel (D-R2-04).
- En la XMB, Triángulo abre el menú lateral de PS3 (D-R6-05).
- **Navegación lógica (instrucción del usuario):** izquierda y derecha recorren la fila en la que están los controles (una fila de botones da la vuelta; una cuadrícula sigue en orden de lectura); arriba y abajo cambian de fila conservando la columna, y de la última fila a la primera. Las ventanas entran en sus botones por Aplicar. Un campo de texto forma fila con sus botones (Teclado, Explorar…). Nada lleva a controles tapados por una inspección o ventana. `SetFocusCycle`/`SetFocusRows` (`ProfilesScreen.PreferenceDialogs.cs`) lo aplican a todas las ventanas; la regresión con mando audita cada control que recibe el foco (`ProfilesScreen.NavigationAudit.cs`).
- **Mantener pulsado:** una dirección mantenida en el mando (cruceta o stick) se repite tras 0,34 s y cada vez más rápido, en menús, ventanas, listas e interfaces; el teclado usa la repetición del sistema. Entrar o salir de un submenú no se repite. Las ventanas emergentes siguen abiertas si la aplicación pierde el foco (otra ventana, otro monitor, Alt+Tab). **Foco (2026-12-13):** el mando lo leen todas las aplicaciones a la vez; mientras el lanzador no tiene el foco (un juego en marcha, otra ventana) no atiende al mando ni repite una dirección mantenida, y vuelve a hacerlo al recuperarlo.

## Menú universal y ventanas (U, R2, D-R2-10)

- Identidad inspirada en PS5, idéntica sobre las tres interfaces: oscura, transparencias moderadas, bordes redondeados, iconos con texto, selección clara; sin aspecto de Godot ni emojis como iconos.
- Panel lateral derecho del 35 % del ancho a toda la altura; se desliza desde la derecha. Fondo **poco** desenfocado y oscurecido, para que la interfaz siga reconocible. Textos e iconos algo mayores pensando en un televisor. Engranaje para la configuración.
- **Once secciones en este orden (instrucción del usuario, 2026-12-12):** Biblioteca de juegos, Música, Aplicaciones, Buscar, Cambiar de interfaz, Opciones de la interfaz activa, Ajustes rápidos (audio, rendimiento, monitor, Windows; sin Energía, que está en Salir y energía), Descargas, Usuario y configuración, Mostrar escritorio, Salir y energía. Biblioteca de juegos no incluye «Organización y colecciones» (están en las opciones de la interfaz). Música no es un submenú: abre directamente la biblioteca de música. Submenús en el mismo panel con pila y selección restaurada. La música y las animaciones siguen; la entrada va solo al menú. No existe «Perfiles locales» y no debe volver (D-R2-03).
- Ventanas: comunes, ajustadas al contenido, anidables, centradas; solo la activa se ve activa (las de debajo se atenúan y conservan su estado). Acciones destructivas con Cancelar por defecto y protección frente a pulsaciones residuales. Los avisos muestran detalles técnicos solo a petición. Confirmaciones y avisos nuevos con `ShowConfirm` / `ShowNotice`.
- Animaciones: menú 250 ms al abrir y 200 al cerrar; submenú 150; ventanas 180/150 con fundido; selección 100; interrumpibles y con movimiento reducido.
- Opciones del juego: ventana centrada con encabezado (imagen, nombre, plataforma, tienda, estado) y solo acciones del juego (D-R2-06); «Organizar videojuego» para todos los compatibles.
- Explorador de archivos propio con mando para respaldos, biblioteca y avatar; Atrás sube un nivel; no se usan los selectores de Godot (D-R18-01).

## Configuración (R12)

- Pantalla completa inspirada en PS5: categorías a la izquierda, opciones con valor y descripción breve a la derecha (U). «Usuario y configuración» y F1 la abren (T, D-R12-01). Valores simples se cambian en el sitio (T).
- Opciones específicas del juego en ventanas centradas; confirmaciones pequeñas y centradas; opciones de energía en el menú; ajustes rápidos de audio, rendimiento y monitor (U).
- Las opciones de cada interfaz se abren en el menú universal sobre la interfaz a la que afectan (T, D-R12-03).
- Opciones del contenido comunitario completamente ocultas (U). No eliminar configuraciones funcionales.

## Cuadrícula (iiSU y Cocoon Frontend; R3)

- Referencia principal iiSU, complementaria Cocoon. Distribución A: presentación superior de altura ajustable (imagen panorámica, logotipo, nombre, metadatos) + cuadrícula; B: cuadrícula completa con el nombre discreto del seleccionado.
- Iconos cuadrados redondeados (imagen completa o logotipo sobre color, degradado o imagen), configurables por juego, sin deformar, sin nombres permanentes; marcador cuidado si falta arte. Cinco tamaños; widgets de varias celdas.
- Navegación horizontal, vertical o por páginas; selección siempre visible con contorno luminoso animado; repetición al mantener. En horizontal se ordena por columnas (T, D-R3-05).
- Fondo: color, degradado, imagen propia o del juego; por defecto degradado claro «Nube» con trama de puntos (T, D-R3-02).
- Organización: juegos mezclados, ordenación, orden manual, colecciones, carpetas (miniaturas, imagen o aspecto de consola; apertura expandida, en ventana o a pantalla completa), favoritos, filtros y huecos deliberados persistentes. Modo de edición visualmente distinto.
- Indicadores de favorito, instalación y progreso. Tráilers en la presentación, en ventana o a pantalla completa; nunca automáticos. Transición de ejecución con logotipo. Sonidos inspirados en consolas portátiles.

## Librero 3D (R5)

- Habitación prediseñada (cuatro presets; por defecto «estudio del coleccionista», nogal oscuro y pared verde botella, T), personalizable en materiales, colores y texturas; pósteres y pegatinas; luz natural simulada **sin ventanas visibles y sin ciclo día/noche** (U). No debe parecer un escenario vacío ni una demo técnica.
- Un librero grande de madera oscura; una fila por consola o colección; se extiende en horizontal. Cajas juntas **mostrando solo los lomos**; huecos vacíos. Cada estante con **placa metálica con nombre y logotipo**. Juegos, colecciones y estantes se pueden mover. Tarjetas sin lomo físico se muestran de frente.
- Cámara frontal recta centrada en el juego, desplazamientos suaves, tres zooms; sin exploración libre: se pasa de un mueble a otro con desplazamientos de cámara. Perspectiva con FOV estrecho de 26° (T).
- La caja seleccionada sale **completamente** del estante y flota delante, con panel flotante (nombre, plataforma, año, valoración, estado). Ejecutar con fundido a negro.
- Espacios para el mueble musical y el televisor. Sonido de selección discreto; sin ambiente sonoro.

## XMB (fiel a PS3; R6, R10)

- Fondo de ondas animado de color personalizable; el color cambia según el mes y se oscurece de noche (T, D-R6-01); temas prediseñados y personalizados. Sin botones rectangulares, tarjetas ni paneles innecesarios.
- Categorías horizontales por plataforma o colección con **logotipos originales** de las consolas (U, autorizados para uso personal; no sustituirlos por texto). Solo se ven los iconos de las categorías no seleccionadas. Selección fija mientras se desplazan los elementos.
- Reloj y fecha arriba a la derecha; controles abajo. Sonidos clásicos de PS3 (U, D-PLAN-02; el usuario los importa, mientras tanto tonos propios).
- Tras 3 s sobre un juego: fondo, logotipo, caja 3D girando a la derecha, datos y música asociada. Animación de lanzamiento inspirada en PS3 y selección conservada al volver.
- Música: una categoría «Música» con carpetas Bandas sonoras, Álbumes y Playlists (T, D-R10-01). Reproductor musical de PS3 sobre el visualizador (T, D-R10-03). Visualizadores inspirados en PS3 y reproductores de los 2000, elegibles o alternos, **exclusivos de la XMB** (U).
- Tráilers como fondo de la interfaz, con pantalla completa.

## Cajas, discos, cartuchos y manuales (R4)

- Objetos realistas estilizados, proporciones y materiales convincentes; reutilización y rendimiento antes que detalle milimétrico. Mismo modelo cuando la diferencia física es pequeña; color, transparencia o arte por materiales (U). Mismos modelos en las tres interfaces.
- PlayStation 1: solo jewel NTSC estándar y jewel multidisco; sin modelo PAL (U, D-R4.2-01). Las cajas de plástico (keep case) tienen esquinas rectas con solo el pequeño bisel del moldeado, y portada, contraportada y lomo llegan a ras del borde, sin huecos (U, 2026-12-12). La long box se retiró (U, 2026-12-12): una edición «long box» o una elección antigua usan la jewel. En la jewel, la portada cubre toda la tapa, también la franja de la bisagra, sin las costillas moldeadas: el interior ya no se ve ahí (U, 2026-12-12). Se retiró la caja europea de DS; se conserva la japonesa de GameCube.
- Disco universal de 120 mm (CD, DVD, Blu-ray; PS1 con reverso negro); dos manuales universales (cuadrado y rectangular); sin manuales ficticios (U).
- **Extracción universal (U, D-R4.2-02):** el objeto sale, la caja se desliza a la izquierda hasta desaparecer, el objeto queda en el centro y se inspecciona libremente; al guardar, la caja vuelve. Sin intersecciones visibles.
- La portada de la caja es independiente del manual; el manual es otro objeto con su propio recurso (U, D-R4.2-06). Arte recortado al centro, nunca estirado. Portada provisional con nombre y consola si falta arte. Recursos independientes por disco en multidisco (U).
- Inspección a pantalla completa sobre la interfaz desenfocada, suelo con reflejo discreto, luz de estudio fija, panel de información plegable, lector de manual a doble página con paso animado.
- Medidas físicas clasificadas como verificadas, aproximadas o personalizadas, con su fuente; nunca marcar como verificada una aproximada.

## Biblioteca musical (R8)

- Álbumes y bandas sonoras separados; portadas cuadradas con álbum y artista debajo; álbum abierto con portada grande y lista. Barra inferior y reproductor a pantalla completa con colores de la portada. Con mando o teclado (2026-12-12), los controles de la barra forman una fila: izquierda y derecha pasan por encima de la línea de tiempo y del volumen hasta Cola y Pantalla completa; Confirmar sobre una barra empieza a ajustarla (se tiñe del color de acento) y Confirmar o Atrás terminan. En el reproductor a pantalla completa los botones son una fila que da la vuelta; arriba va a la línea de tiempo, abajo al volumen, y desde cualquiera de las dos se vuelve a Pausar.
- Favoritos y playlists con imagen propia o generada; playlists automáticas «Canciones favoritas» y «Descargadas» (U, 2026-12-10). Indicadores offline. **Sin letras.**
- La música continúa al volver a los juegos; aviso temporal al cambiar de canción.
- **Mini reproductor (instrucción del usuario, 2026-12-12):** mientras suena música, cada interfaz muestra abajo a la izquierda, en la línea de las indicaciones y con el estilo de la interfaz, portada, canción, progreso y Anterior, Pausar/Reanudar, Siguiente, Reproducción actual y Reproductor completo (los controles que antes estaban en el menú universal). El ratón lo usa sin quitar la selección a la interfaz. El atajo de música (R3 / F5, personalizable) entra en él sobre Pausar; izquierda y derecha lo recorren; Atrás, arriba, abajo o el atajo vuelven a la selección; los demás atajos salen de él y actúan sobre la interfaz. Fuera de las interfaces el atajo sigue abriendo el menú rápido de música. En la XMB sustituye a la línea del reproductor y se aparta mientras está el reproductor de PS3 (que conserva su línea). En la XMB, Reproductor completo abre ese reproductor de PS3 (la vista del visualizador que aparece tras unos segundos sin tocar nada), pasando a la categoría Música si hace falta; en Cuadrícula y Librero abre el reproductor completo universal.
- Al buscar la banda sonora de un juego, el usuario elige entre varios resultados.
- **Importar desde YouTube (U, 2026-12-11):** dos opciones, **Bandas sonoras** y **Música** (y, aparte, pegar un enlace).
  - Bandas sonoras → juego de la biblioteca (lista filtrable; la búsqueda empieza sola) o juego que no está en la biblioteca (sugerencias de Wikidata mientras se escribe, una por consola: «Persona 5 · PlayStation 3», «Persona 5 Royal · PlayStation 4»…). La búsqueda usa nombre y consola (casilla «Tener en cuenta la consola»; las consolas de PC no se nombran), muestra álbumes oficiales de YouTube Music y listas no oficiales; el resultado seleccionado muestra su lista de canciones y se importa tras confirmar. Va a Bandas sonoras.
  - Música → buscador por canción, álbum o artista; lo importado va a Álbumes (solo se ofrecen tipos de álbum).
  - Cada banda sonora guarda juego y consola. Las de un mismo juego en varias consolas comparten una tarjeta en Bandas sonoras («2 versiones · PlayStation 2, Game Boy»); dentro, botones de versión para pasar de una a otra. En la XMB quedan juntas y con su consola. Juego y consola se editan en «Editar…».

## Vinilos y tornamesa (R9)

- Mueble combinado para vinilos y tornamesa, personalizable; álbumes y bandas sonoras separados; se ven los lomos. El vinilo elegido sale y flota; inspección con rotación libre y posiciones fijas.
- Colores originales del vinilo si hay recurso; si no, generado con la paleta de la portada (T, D-R9-03). Nunca se sustituye por CD.
- **Representación universal con vinilos (instrucción del usuario, 2026-12-13):** todo álbum se muestra como vinilo, se haya publicado o no en vinilo. La funda lleva la portada y la contraportada de la mejor edición disponible (vinilo, CD, otro físico o digital, y los CD se identifican como tales); el disco solo lleva fotos de un vinilo real y, sin ellas, su etiqueta generada. La imagen del disco CD («Arte del CD», `cd.png`) ya no viste la funda ni el disco: sin portada o contraportada la funda queda lisa con el texto del reverso.
- Varias tornamesas (clásica, DJ, retro; T). Colocación animada, brazo y aguja, disco girando. Cámara superior inclinada y panel con álbum y canciones. Cambiar de canción es inmediato; cambiar de álbum anima el cambio de vinilo. La música sigue al salir. **Instrucción del usuario (2026-12-13), sustituye a «la animación nunca retrasa la música»:** la canción de un álbum nuevo empieza a la vez, pero no se oye ni corre su tiempo hasta que la aguja baja sobre el disco (o, como mucho, 5–6 s); con movimiento reducido suena enseguida. Confirmar sobre la funda del álbum que ya suena no lo reinicia: solo sube a la tornamesa.
- Instrucción del usuario (2026-12-12): la tornamesa se apoya algo a la izquierda y adelantada sobre el mueble, sin tocar la pared (la tapa de la maleta retro abre casi vertical) ni la funda en su atril de la derecha. Las canciones del álbum están en su propia tarjeta a la izquierda: arriba y abajo recorren la lista, Confirmar reproduce la elegida (o pausa la que suena), un clic también; izquierda y derecha ya no cambian de canción; Atrás (o abajo desde la última) vuelve al compartimento. Sin controles flotantes sobre la tornamesa. Las indicaciones del mueble usan teclas y palabras como las del pie de la interfaz. La cámara sobre la tornamesa queda centrada en todos los zooms. La tecla de opciones sobre una funda o la tornamesa abre las **opciones del vinilo** (reproducir, inspeccionar, imágenes y editar álbum); «Imágenes del vinilo» abre el gestor de recursos con portada, contraportada y **Arte del vinilo**, que busca y guarda la imagen impresa en el disco. La búsqueda web usa el título, el artista y las palabras `vinyl record disc`. Los resultados aparecen conforme responde cada proveedor, con un límite de espera por consulta. Cambiar de pestaña o repetir la búsqueda cancela las consultas anteriores.

### Arte musical: proveedores, prioridades y búsqueda automática (instrucción del usuario, 2026-12-13)

- **Solo tres imágenes:** portada, contraportada y vinilo (el disco con su etiqueta). Libretos, lomos, fundas interiores, fotos de artista, logotipos, fondos, pegatinas, cajas y discos de CD y material promocional se filtran (el «CDart» de TheAudioDB y Fanart.tv, el «Medium» de un CD, las cajas 3D).
- **Proveedores integrados:** MusicBrainz + Cover Art Archive (un proveedor para el usuario; MusicBrainz identifica grupo de ediciones, ediciones, país, fecha y formato; el archivo da las imágenes clasificadas), Discogs (token), iTunes, Fanart.tv (clave; usa el MBID del grupo que da MusicBrainz), TheAudioDB (clave gratuita pública «123») y Deezer. Bing sigue disponible solo en la búsqueda manual. **No integrados**, con su motivo en Ajustes: VGMdb (desafío de Cloudflare a todo cliente automático; la réplica vgmdb.info no responde), Spotify (Client ID/Secret y su política solo permite mostrar las portadas junto a su contenido, sin recortarlas) y Bandcamp (sin API pública; robots.txt prohíbe /search y /api).
- **Prioridad:** el formato de la edición pesa más que el proveedor: vinilo, CD, otros físicos, digital y formato desconocido; después la coincidencia del título, la edición de la portada elegida (para la contraportada), el proveedor y la resolución. Orden predeterminado por imagen: portada Discogs, MusicBrainz/CAA, iTunes, Fanart.tv, TheAudioDB, Deezer (Bing al final); contraportada Discogs, MusicBrainz/CAA, TheAudioDB; vinilo Discogs, MusicBrainz/CAA. Se cambia en Ajustes › Recursos gráficos › «Orden del arte musical» (tabla `music_artwork_priority`). Un proveedor solo aparece en las imágenes que ofrece.
- **Validación:** el título se compara sin mayúsculas, acentos, signos ni palabras como «Original Soundtrack»; un número distinto (Persona 3 / Persona 5) o un paréntesis que no sea de edición («Covers, Vol. 3», «Drumless Edition», «Live») es otro álbum y se descarta. Es «para revisar» (se muestra, nunca se aplica sola) lo que no es seguro: otro artista acreditado, un título solo parecido o en otra escritura (alias), fotos de CAA «Raw/Unedited», con marca de agua o comentario de caja/pegatina, todas las fotos secundarias de Discogs (no dicen qué parte muestran) y Bing. El vinilo de CAA solo sale de ediciones enteramente en vinilo.
- **Búsqueda automática:** «Elegir automáticamente» (restablece la selección automática de esa imagen y la busca) y «Completar el álbum» en el gestor de imágenes del álbum, y «Completar la biblioteca» en Ajustes. Cada imagen se busca por separado en todos los proveedores activos a la vez y se aplica la mejor no dudosa; la misma imagen no se usa en dos partes y no se vuelve a descargar la que ya está. Sin resultado, se conserva el aspecto predeterminado y el mensaje dice la causa real.
- **Calidad (2026-12-13):** el tamaño real de cada imagen se lee de su cabecera (los primeros bytes, con una petición parcial); las que tienen el lado corto por debajo de 500 px se descartan y el proveedor lo dice («solo imágenes de baja calidad»). Una imagen cuyo tamaño no se puede leer se ofrece sin dato de tamaño, y la búsqueda automática la comprueba tras descargarla y prueba la siguiente si es pequeña.
- **Portadas en la contraportada (2026-12-13):** la pestaña Contraportada ofrece también las portadas encontradas, después de las contraportadas y marcadas «portada», para elegir a mano; la búsqueda automática nunca pone una portada como contraportada.
- **Selecciones manuales:** `music_art_origins` guarda por álbum e imagen si la eligió el usuario y su origen. Lo elegido en el gestor, un archivo propio o una imagen anterior a este cambio cuenta como elección del usuario y la búsqueda automática nunca lo reemplaza; solo rellena huecos o lo que ella misma puso.
- **Estados de un proveedor:** encontrado; sin resultados; no conoce el álbum; tiene el álbum sin esa imagen; necesita clave; clave incorrecta; límite de consultas (429, o 503 con Retry-After como el «busy» de MusicBrainz); servicio no disponible (500, 502, 503, 504); sin conexión o sin respuesta (DNS, TLS, tiempo agotado); respuesta inesperada o error interno. Las pausas y errores del servidor se reintentan con espera progresiva respetando Retry-After; tras un fallo la búsqueda automática deja descansar al proveedor (30 s que se duplican hasta 10 min, o lo que pida Retry-After) y vuelve a usarlo sola; la búsqueda manual siempre lo intenta. El fallo de uno no detiene a los demás.
- **Resultados:** cada tarjeta muestra formato (vinilo, CD…), año, país, «revisar» si procede, álbum, artista, edición, proveedor y calidad; filtros por proveedor, formato, país, año, edición y resolución (los que no tienen valores no se muestran; un dato que el proveedor no da no se inventa). Caché de 30 minutos por búsqueda y de una hora para la identificación de MusicBrainz.
- Instrucción del usuario (2026-12-13): sobre la tornamesa no aparece el mini reproductor. Debajo de la tarjeta del álbum hay otra con la línea de tiempo (posición y duración), Aleatorio, Anterior, Reproducir/Pausar, Siguiente, Repetir el álbum, Repetir la canción (los modos se iluminan cuando están activos) y el volumen. Con teclado o mando (2026-12-13), derecha desde las canciones va a los controles, izquierda y derecha los recorren (izquierda desde el primero vuelve a las canciones), Confirmar pulsa, arriba y abajo cambian el volumen y Atrás vuelve a las canciones; el botón de texto Reproducir/Pausa de la tarjeta desaparece en esa vista. La canción que suena se marca con iconos dibujados de reproducción o pausa, no con símbolos de texto que Windows pinta como emojis azules (también en la línea de reproducción de la XMB, que indica «En pausa»). Al cambiar las imágenes o los datos del álbum que suena, el reproductor lo vuelve a leer: el disco de la tornamesa, su color y la portada del mini reproductor se actualizan.
- **Zonas, zoom y decoraciones del Librero (instrucción del usuario, 2026-12-12):** los gatillos superiores (LB/RB; Q y E en el teclado) pasan entre tres zonas: televisor ← librero de juegos → mueble de vinilos (los extremos se detienen). En la zona del televisor la cámara lo encuadra sin reproducir; el panel dice «Televisor» con el juego elegido en el librero y sus vídeos, Confirmar abre sus tráilers, la tecla de opciones abre las opciones del televisor y derecha o Atrás vuelven al mismo juego. Los gatillos inferiores manejan el zoom (RT acerca, LT aleja, un paso por pulsación; + y − siguen en el teclado); en el modo decorar los hombros siguen girando y los gatillos escalando. Al colocar decoraciones, la tecla de inspeccionar (X / I) o Supr quita la que se está colocando. «Quitar decoración…» aparece siempre que haya decoraciones: en el modo decorar quita la elegida y fuera de él pide cuál en una lista.
- **Botones del panel (instrucción del usuario, 2026-12-12):** Jugar, Inspeccionar y Vídeos del panel del Librero solo se ven con teclado y ratón; con mando se ocultan (las indicaciones dicen qué hace cada botón) y vuelven al usar el teclado o el ratón. Los vinilos no tienen botón de Vídeos.
- **Vista previa en vivo (instrucción del usuario, 2026-12-12):** las opciones de las interfaces muestran cada cambio al momento (listas, casillas, colores y barras): Librero (vista y orden, habitación, mueble de vinilos, iluminación, televisor), Cuadrícula (personalizar) y XMB (tema y apariencia, presentación). Aplicar lo conserva; cerrar sin aplicar lo deshace. Una imagen o textura nueva escrita en un campo de ruta se aplica al pulsar Aplicar. En el Librero la cámara va a la parte que se edita mientras la ventana está abierta (el mueble o la tornamesa, el televisor, el librero o toda la habitación para paredes, suelo e iluminación) y vuelve a donde estaba al cerrarla.

## Televisor y tráilers (R11)

- Librero: CRT panorámico 16:9 por defecto sobre mueble bajo de madera; otros modelos (CRT 4:3, CRT con mueble, LCD, OLED). Apagado sin uso; encendido y apagado realistas según el tipo; **sin sonidos artificiales**. Cámara se acerca al TV; opción de ampliar a toda la ventana. Efectos CRT y modernos configurables y relación de aspecto configurable; la luz de la habitación no cambia; audio sin distorsión. Panel junto al TV; controles que se ocultan tras unos segundos.
- Comunes: tráilers desde las opciones del juego, **nunca automáticos al seleccionar**; miniaturas, título y duración; varios por juego; la música se pausa y se reanuda al terminar; al terminar se queda en el reproductor; indicadores discretos de carga y descarga.

## Administrador de recursos gráficos (R7)

- Diseño moderno inspirado en PS5; resultados en cuadrículas con ampliación y vista previa; pestañas por tipo de recurso adaptadas al modelo físico; comparación actual/nuevo con confirmación antes de reemplazar; importación local.
- Formato físico por juego, variantes regionales y ediciones especiales, modelos personalizados. Un juego puede presentarse en el estante de otra plataforma sin cambiar su plataforma real ni su ejecución (T, D-R7-05). Portada y manual separados.
- Proveedores con prioridad, credenciales configurables (sin pedirlas al usuario) y búsqueda manual; cada uno muestra su estado en la sesión y un botón «Comprobar» que hace una búsqueda real. No se fingen integraciones que requieren credenciales no disponibles. The Cover Project descartado (U). Bing Imágenes por excepción de uso personal (U, D-R7-07).
- **Búsquedas por pestaña (instrucción del usuario, 2026-12-12):** no hay pestañas de carátula completa ni de interior. Portada y contraportada muestran además los resultados de carátula completa, marcados como tales; al usar uno se recorta su lado (contraportada a la izquierda, portada a la derecha) según las medidas del formato. Una carátula completa guardada antes se elimina al aplicar portada, lomo o contraportada (o un conjunto con esas piezas), y la confirmación lo dice antes («Al aplicarla se eliminará la carátula completa que ya descargaste»); la herramienta «Dividir carátula» sigue disponible para las guardadas. La tarjeta es un banner 92:43 (SteamGridDB pide las cuadrículas de 920×430 y 460×215, Bing filtra las anchas). Los resultados cuya forma se conoce y no encaja se descartan: tarjetas fuera de 1,7–2,75 y lomos que no sean tiras estrechas (Bing da la forma por su miniatura). Las capturas no se piden a SteamGridDB. No hay pestaña de folleto: el folleto digital de los juegos de PC imprime la portada.
- **Juegos de PC (instrucción del usuario, 2026-12-12):** Ajustes › Recursos gráficos › «Juegos de PC» elige la presentación por defecto de los juegos de PC sin formato propio: folleto digital (por defecto) o Big Box de PC; la edición indicada en los metadatos (big box, DVD, jewel) sigue mandando. Son de PC las plataformas PC/Windows/DOS y los juegos de ejecutable, Steam y Epic; las ROMs de PC ya no usan la caja virtual, que queda para consolas sin formato conocido. En el administrador de recursos, el interruptor «Caja 3D» de cada juego de PC (donde estaba «Bloquear este juego», que se eliminó junto con su función) fija Big Box o folleto para ese juego, sin depender del ajuste. El modelo GLB propio queda oculto en «Formato y estante»; su código se conserva y un GLB ya puesto se sigue usando.

## Buscador y teclado virtual (R13)

- Buscador en ventana centrada sobre la interfaz, resultados en cuadrículas de imágenes separados en juegos, música y aplicaciones; acceso desde el menú y con su botón. Elegir un juego lo selecciona en la interfaz (T, D-R13-01).
- Teclado inspirado en PS5, QWERTY, ventana centrada, completo con mando y compatible con teclado físico y ratón; uno solo para todo el programa.

## Biblioteca y gestión (R13)

- Acceso desde el menú universal; vistas de lista y cuadrícula; edición masiva en pantalla propia; caja 3D junto a la información en la ficha; edición de metadatos con pestañas; integración del administrador de recursos. Iconos originales de las aplicaciones externas (iconos del shell de Windows).
- **Plataformas de ROM y perfiles de emulador (instrucción del usuario, 2026-12-13):** la importación de una ROM o de una carpeta de ROM ofrece en una lista las consolas con caja 3D que se emulan desde un archivo (`RomPlatforms.cs`), y cada una sabe qué archivos busca (PS1 `.cue/.chd/.pbp/.ecm`, PS3 y PS4 el `EBOOT.BIN` de la carpeta del juego, cuyo título es el nombre de esa carpeta, etc.). «Otra plataforma…» conserva el nombre y las extensiones libres. PS5, Xbox One, Xbox Series y PS Vita tienen caja pero ningún emulador abre un archivo de juego, así que quedan en «Otra plataforma…». El editor de emuladores tiene perfiles con los argumentos de los emuladores principales (DuckStation, PCSX2, RPCS3, shadPS4, PPSSPP, Project64, Dolphin, Cemu, Ryujinx, Eden, melonDS, Azahar, xemu, Xenia Canary): rellenan nombre, argumentos y consolas (predeterminado si ninguna otra lo es) y solo falta elegir el ejecutable.

## Descargas, almacenamiento y estadísticas (R14)

- Descargas en tarjetas con imagen, barra, porcentaje, velocidad y tiempo restante **medidos** (nunca estimados sin datos); cancelar y reintentar; activas, pendientes, completadas y fallidas diferenciadas. Un solo administrador.
- Almacenamiento con gráficas por tipo y listas detalladas; resalta lo que ocupa mucho; conserva caché, limpieza y deduplicación.
- Estadísticas de juegos y música separadas, solo con lo registrado.

## Perfiles, asistente y tutoriales (R15)

- Selector inspirado en PlayStation **mostrado siempre al iniciar**, también con un solo perfil (U); nombre y avatar; avatares predeterminados y propios. Biblioteca compartida, ajustes individuales.
- Asistente: pantallas completas minimalistas con la barra de progreso en cuatro segmentos; restaurar respaldo y repetirlo desde Ajustes. Aspecto según las imágenes de referencia del usuario (2026-12-12): cada paso en un panel enmarcado con cada sección precedida de su icono de línea. Perfil: avatar grande a la izquierda, idioma, nombre con «Teclado en pantalla» y una fila de avatares (la casilla «Elegir avatar» abre el selector completo; los predeterminados en mosaicos redondeados, el elegido con borde de acento y marca). Interfaces: tarjetas grandes con el dibujo, la casilla de activar en su esquina, que se iluminan con el acento al activarlas, y «Vista previa», que se llena de acento con el foco (sin «Configurar»: las opciones de cada interfaz solo existen sobre la interfaz). Listo: bandera junto al título, avatar, perfil, idioma, interfaces, inicio y texto con sus iconos, las interfaces elegidas en miniatura (la de inicio con el acento) y «Guardar perfil» lleno de acento. La indicación de Tab (menú) solo aparece donde la tecla lo abre, así que no en el primer asistente.
- **Avatares de personajes** (petición del usuario, 2026-12-12): unas 300 imágenes incluidas con el programa (`avatars/`, fuera de los datos y de la caché, disponibles sin conexión). La casilla «Avatares de personajes» (icono de colección, mismo estilo que «Elegir avatar», justo después) abre una pantalla propia con el diseño de los selectores de avatar de los servicios de streaming y el aspecto del launcher: título y «Volver» arriba, el nombre del personaje con foco a la derecha, una fila horizontal por categoría con su nombre encima, mosaicos cuadrados redondeados (el actual con borde de acento y marca) e indicaciones de control al pie. Arriba/abajo cambian de categoría manteniendo la columna, izquierda/derecha recorren la fila (sus extremos detienen), confirmar aplica y vuelve, Atrás vuelve sin cambios. Sin búsqueda, filtros ni paneles. Categorías: PlayStation, Xbox, Nintendo, Persona (P3–P5), Crash Bandicoot, Chainsaw Man (temporada 1 y película de Reze), Hololive (JP, EN, ID y DEV_IS por rama y generación; sin China ni HOLOSTARS), Koseki Bijou, Marvel, DC, Silent Hill, Daft Punk e Historia de los videojuegos. Las imágenes transparentes se ven sobre un degradado del color de su categoría.
- Tutoriales interactivos por interfaz, adaptados al dispositivo, que esperan la acción real y nunca inician un juego.

## Animaciones (R16)

- Arranque: logotipo sobre negro de 1–2 s sin esperas artificiales ni sonido; entrada con fundido desde negro. Cierre del launcher con fundido a negro. Regreso instantáneo tras cerrar un juego.
- Velocidad moderada; menú desde la derecha; ventanas y confirmaciones con fundido; buscador y teclado centrados; fundido cruzado entre juegos y música; indicadores discretos de carga y huecos mientras cargan recursos; altas y bajas al instante. Animaciones interrumpibles, aceleradas en navegación rápida, con movimiento reducido.

## Sonidos (R16)

- Cuadrícula: inspirados en portátiles; Librero: selección discreta; XMB: PS3; menú y ventanas: los de la interfaz activa. Errores discretos. **Sin sonido en notificaciones ni ambiente en la habitación.**
- Música ambiental distinta por interfaz; una fuente a la vez: juego > tráiler > música > ambiental (T, D-R16-01). Volumen independiente por categoría; paquetes de sonidos prediseñados y personalizados.

## Notificaciones (R16)

- Tarjetas pequeñas arriba a la derecha con icono y texto, 5 s, sin historial; ninguna mientras se juega. Errores importantes en ventanas sencillas con explicación clara. Pantallas vacías adaptadas a cada interfaz.

## Gráficos y rendimiento (R17)

- Resolución nativa hasta 4K, 60 FPS por defecto; perfiles bajo, medio, alto y ultra por equipo, aplicados al momento (T, D-R17-01). **Sin HDR, FSR, resolución dinámica, bloom ni monitor de rendimiento** (U).
- Recursos bajo demanda, caché limitada, sin fugas; suspensión del renderizado mientras se juega. Solo se presentan mediciones reales.

## Personalización

- Temas y fondos de cada interfaz (Cuadrícula: color, degradado, imagen; XMB: temas y color de ondas; Librero: presets, materiales, pósteres, logotipos de estante); iconos y arte por juego; modelos GLB propios (contrato en [ARCHITECTURE.md](ARCHITECTURE.md)); avatares; paquetes de sonidos; reasignación de controles.

## Excepciones de uso personal (U)

- **YouTube (2026-12-07):** streaming sin reproductor visible y descargas con yt-dlp para uso personal; sin credenciales, cookies ni vías para eludir restricciones. Reevaluar antes de distribuir.
- **Bing Imágenes (2026-12-10):** lectura de resultados con agente honesto, sin cookies ni reintentos; si pide verificación, se detiene. No autoriza eludir otras protecciones.
- **Logotipos y sonidos originales de PlayStation y consolas:** autorizados para la instalación personal; revisar en [LICENSING.md](LICENSING.md) antes de publicar.
