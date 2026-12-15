# Guía de usuario de Project Launcher

Project Launcher es un launcher de videojuegos y multimedia para Windows 10 (1809 o posterior) y Windows 11. Se maneja con mando, teclado y ratón, y tiene tres interfaces que comparten la misma biblioteca: **Cuadrícula**, **Librero** y **XMB**. Está en español e inglés. *English version: [USER_GUIDE.en.md](USER_GUIDE.en.md) (`USER_GUIDE.md` junto al ejecutable).*

## 1. Instalación

- **Instalador** (`ProjectLauncher-Setup-<versión>.exe`): instala para tu usuario, sin permisos de administrador, en `%LOCALAPPDATA%\Programs\Project Launcher`.
  - Crea el acceso del menú Inicio. Si lo eliges, crea también uno en el escritorio y otro que arranca en modo consola.
  - Para actualizar, ejecuta el instalador nuevo: tus datos se conservan.
  - Se desinstala desde *Configuración › Aplicaciones*. Al desinstalar te pregunta si quieres borrar también tus datos; por defecto se conservan.
- **Versión portable:** descomprime la carpeta donde quieras y abre `ProjectLauncher.exe`.
- **Datos:**
  - **Instalador:** desde el rediseño (R2), los datos se guardan en `%LOCALAPPDATA%\Project Launcher\data` y los respaldos en `%LOCALAPPDATA%\Project Launcher\backups`. Así no dependen de la carpeta de instalación y se conservan al actualizar.
  - **Instalación anterior con los datos junto al programa:** se copian allí una sola vez, sin borrar el original.
  - **Versión portable:** guarda los datos en la carpeta `data`, junto al ejecutable, y los respaldos en `backups`.

## 2. Primer inicio

**Arranques siguientes:** el asistente solo aparece la primera vez. Después, el launcher muestra siempre el **selector de perfiles** (también con un solo perfil): cada perfil es un avatar redondo; elige el tuyo (o «Nuevo perfil», que solo pide sus propios datos) y entrarás en tu interfaz de inicio. Para repetir el asistente: **Menú universal › Usuario y configuración › Sistema › Repetir asistente**.

1. El asistente va paso a paso, con una barra de progreso (Atrás vuelve al paso anterior):
   - **Perfil:** el idioma, el nombre y el avatar (uno de los doce incluidos, uno de los **avatares de personajes**, la inicial del nombre o una imagen tuya, que se recorta al centro). «Avatares de personajes» abre una pantalla con una fila por categoría (PlayStation, Xbox, Nintendo, Persona, Hololive, Marvel…): arriba y abajo cambian de categoría, izquierda y derecha recorren la fila, Confirmar lo elige y vuelve, y Atrás vuelve sin cambiarlo. Las imágenes vienen con el launcher y funcionan sin conexión. Aquí también puedes **restaurar un respaldo**.
   - **Interfaces:** una tarjeta por interfaz con su vista previa real; activa las que usarás y elige con cuál arrancar.
   - **Apariencia y contenido:** tamaño del texto, contraste y movimiento, y los tipos de recursos que quieres (carátulas, lomos, manuales, música…) y cuándo descargarlos.
   - **Listo:** el resumen y «Guardar perfil».
   El avatar se cambia después en **Ajustes › Usuarios y perfiles › Ajustes del perfil**.

**Tutoriales:** la primera vez que abres cada interfaz aparece su tutorial sobre la propia interfaz. Te pide hacer cada cosa (moverte, inspeccionar, abrir las opciones, buscar y abrir el menú universal), te muestra el botón o la tecla del dispositivo que usas y espera a que lo hagas. Atrás lo omite. Se repite en **Ajustes › Interfaces › Tutorial de …**.

2. Añade tus juegos en **Biblioteca de juegos**: archivos y accesos directos, carpetas de ROM, enlaces, y los juegos instalados de **Steam** y **Epic Games**. Al importar ROM eliges la consola de una lista y el launcher ya sabe qué archivos buscar; **Otra plataforma…** permite escribir cualquier otra.
3. Para jugar ROM, añade tus emuladores ya instalados en **Menú universal › Usuario y configuración › Emuladores**.
   - Elige un **perfil** (DuckStation, PCSX2, Dolphin…) y luego su ejecutable: el nombre, los argumentos y las consolas se rellenan solos.
   - `{rom}` en los argumentos es la ruta del juego.
   - Cada plataforma puede tener varios emuladores y uno predeterminado.
   - Cada juego puede usar otro emulador o argumentos propios.

Cada perfil tiene su configuración, su tiempo de juego, sus favoritos y su música. Al cambiar de perfil cambia todo eso.

## 3. Controles

| Acción | Mando (Xbox) | Teclado |
| --- | --- | --- |
| Moverse | Cruceta o stick izquierdo | Flechas |
| Confirmar / jugar | A | Enter |
| Volver | B | Esc (en el nivel principal de una interfaz no hace nada) |
| Inspeccionar | X | I |
| Opciones del juego | Y | O |
| Buscar | Vista (View) | Ctrl+F |
| Menú universal | Menú (Start); también el botón Xbox / PS / Home | Tab |
| Ajustes (alternativo) | Paleta 1 | F1 |
| Menú universal en Cambiar de interfaz (alternativo) | Paleta 2 | F2 |
| Mini reproductor (menú rápido de música fuera de las interfaces) | R3 | F5 |

- **Indicaciones:** en la esquina inferior derecha de cada interfaz se muestran los controles disponibles, con los símbolos de tu mando (Xbox, PlayStation, Nintendo o genérico) y tus asignaciones. Puedes pulsarlas con el ratón.
- **Sin barra superior:** desde el rediseño (R1) las interfaces ocupan toda la ventana. La biblioteca, la búsqueda, la música, las opciones de la interfaz y el cambio de interfaz están en el **menú universal**.

- **Las paletas son opcionales:** todo lo que abren F1 y F2 también está en el menú universal.
- **Personalizar:** **Menú universal › Usuario y configuración › Controles** permite:
  - elegir la convención occidental u oriental (confirmar con A o con B) o una propia;
  - elegir los símbolos (Xbox, PlayStation o Nintendo) y si navegar con la cruceta, el stick o ambos;
  - **reasignar cada atajo** a otro botón y otra tecla: pulsa el botón del atajo y después el botón o la tecla nuevos; Esc cancela.
- **Conflictos:** si dos atajos comparten botón o tecla, o usas uno reservado (Confirmar, Volver, cruceta, hombros, flechas, Enter…), el programa lo avisa y no guarda hasta que lo resuelvas. **Restablecer atajos** vuelve a la asignación automática.
- **Mando y ratón:** si mueves el ratón, aparece el cursor; si vuelves al mando, se oculta.
- **Avisos:** al conectar o desconectar un mando aparece un aviso breve.
- **Mientras juegas:** cuando otra ventana tiene el foco (el juego que abriste, por ejemplo), el programa no responde al mando; vuelve a hacerlo al regresar a él.

## 4. Las tres interfaces

En las tres interfaces, **Confirmar** inicia el juego seleccionado, **Opciones del juego** (Y / O) abre su ficha, recursos y ajustes, **Inspeccionar** (X / I) muestra su caja en 3D y **Buscar** (View / Ctrl+F) abre el buscador sobre la interfaz: juegos, música y aplicaciones con sus imágenes. Elegir un juego vuelve a la interfaz con ese juego seleccionado; Atrás la deja como estaba.

### Editar la interfaz

Pulsa **F4**, mantén **Opciones** en el mando o haz clic en el lápiz de **Editar**. También puedes entrar desde las opciones de la interfaz. Vuelve a pulsar F4 o el botón de Opciones para pasar de las herramientas a la escena y volver. En una pantalla pequeña, desplázate por la lista para ver todas las herramientas.

- Elige una sección y usa − y + para ajustar un valor. Pulsa el nombre del valor para restablecerlo. Las opciones avanzadas incluyen texturas y controles adicionales.
- En **Cuadrícula**, elige **Organizar**, entra en la escena y arrastra una tarjeta o pulsa Confirmar para tomarla y volver a colocarla. Atrás cancela el movimiento. Usa el atajo de música para marcar varias. Mantén una sobre otra y suéltala para agruparlas. El diseño libre se edita sobre la biblioteca completa. Los huecos y el espacio de cada página dependen del tamaño de los iconos.
- En **Librero** y **XMB**, elige **Mover** y usa las flechas o la rueda del ratón. Confirma para colocar o pulsa Atrás para cancelar. En la cámara de exploración usa las flechas, Q/E o los botones superiores y arrastra con el ratón para girar.
- Mantén **Inspeccionar** para comparar. Usa **Deshacer** y **Rehacer** o Ctrl+Z y Ctrl+Y. En **Vista limpia**, pulsa una tecla para volver.
- **Guardar** conserva los cambios para el perfil activo. **Descartar** recupera el diseño inicial. En **Mis diseños** puedes guardar copias con nombre, cargarlas e importar o exportar ajustes JSON. Las imágenes externas deben permanecer en sus rutas y los juegos se identifican por su biblioteca local.

### Cuadrícula

- **Navegar:** iconos cuadrados con la selección resaltada por un contorno luminoso. Mantén una dirección para avanzar rápido. Arriba se muestra la presentación del juego seleccionado (imagen, logotipo y datos) o, en la cuadrícula completa, su nombre en una píldora.
- **Menú › Opciones de Cuadrícula › Personalizar Cuadrícula:**
  - distribución (presentación superior o cuadrícula completa) y altura de la presentación;
  - cinco tamaños de icono; desplazamiento horizontal, vertical o por páginas;
  - fondo de color, degradado, imagen propia o imagen del juego seleccionado;
  - formato de los iconos (automático, imagen completa o logotipo sobre fondo) y su fondo;
  - apertura de las carpetas, forma de mostrar los tráilers, sonidos e indicadores.
- **Icono de un juego:** Opciones del juego › Organizar › Icono en la Cuadrícula… elige su formato y fondo.
- **Editar diseño:**
  - coloca los elementos donde quieras y deja huecos, que se conservan;
  - Confirmar toma un elemento y lo suelta en otra celda (sobre otro se intercambian; sobre una carpeta, el juego entra en ella);
  - con el ratón se arrastra; Atrás termina la edición.
- **Carpetas:** manuales o automáticas por filtro; con miniaturas, una imagen propia o el color de una plataforma; se abren dentro de la cuadrícula, en una ventana o a pantalla completa.
- **Widgets y accesos directos:** reloj, último juego, tiempo jugado, imagen o GIF, una aplicación o música (álbum o lista). Algunos admiten varios tamaños.
- **Indicadores:** favorito, progreso y «no instalado» (icono atenuado con una flecha de descarga).

### Librero

- **La habitación:** los juegos se colocan en estantes, con la caja de su formato físico y sus medidas reales.
- **Navegar:**
  - arriba y abajo cambian de estante;
  - izquierda y derecha recorren la fila;
  - la cámara se desliza a cada selección.
- **Zoom:** con los hombros, + y - o Ctrl + rueda.
- **Opciones:**
  - ordena por título, año, jugado recientemente o a mano;
  - crea colecciones;
  - personaliza la habitación (materiales, colores, texturas e iluminación con ciclo de día y noche);
  - decora la base con pósteres, stickers y widgets.
- **Mueble de vinilos y tornamesa:** al final de los estantes está el mueble de vinilos, con las bandas sonoras arriba y los álbumes abajo.
  - El vinilo elegido sale de su compartimento y flota delante del mueble.
  - **Confirmar** lo reproduce: la vista sube a la tornamesa, el disco se coloca en el plato y la canción se oye cuando baja la aguja. Al lado aparece la lista de canciones. Abajo vuelve al mueble. Confirmar sobre el álbum que ya suena no lo empieza de nuevo: solo sube a la tornamesa.
  - Bajo la tarjeta del álbum están la línea de tiempo, **Aleatorio**, Anterior, Reproducir/Pausar, Siguiente, **Repetir el álbum**, **Repetir la canción** y el volumen. Con teclado o mando, **derecha** desde las canciones va a esos controles: izquierda y derecha los recorren, Confirmar pulsa, arriba y abajo cambian el volumen y Atrás vuelve a las canciones.
  - **Inspeccionar** muestra la funda y el disco: gíralos libremente o usa los hombros (Q / E) para ver la portada, el reverso, el lomo o el disco.
  - En **Opciones del vinilo › Imágenes del vinilo** puedes buscar la portada, la contraportada y el arte impreso en el disco de vinilo. La ventana muestra los resultados a medida que responden los proveedores, primero las ediciones en vinilo, luego CD, otros formatos y digital. Cada resultado dice su formato, año, país, edición y proveedor; «revisar» marca las imágenes que el proveedor no asegura (compruébalas antes de usarlas). Filtra por proveedor, formato, país, año, edición o resolución. Las imágenes pequeñas (menos de 500 px de lado) se descartan solas. La pestaña Contraportada muestra también las portadas, al final y marcadas «portada», por si quieres usar una.
  - **Elegir automáticamente** busca la imagen de la pestaña y la aplica; **Completar el álbum** busca las tres que falten. Las imágenes que eliges tú (de los resultados o de un archivo) nunca se reemplazan solas: «Elegir automáticamente» es la forma de devolver esa imagen a la búsqueda automática.
  - Todos los álbumes se muestran como vinilo: si el álbum solo salió en CD o digital, la funda usa su portada y contraportada, y el disco conserva su diseño predeterminado. La imagen del propio CD nunca se usa.
  - En **Opciones › Mueble de vinilos…** eliges el material del mueble y la tornamesa: clásica de madera, DJ metálica o retro de maleta.
- **Televisor:** reproduce los vídeos del juego. Al elegir uno, la cámara se acerca al televisor, que se enciende, y vuelve al librero cuando lo cierras.
  - En **Opciones › Televisor…** eliges el modelo (CRT panorámico 16:9, CRT 4:3, CRT con mueble de madera, LCD u OLED), el mueble (color, material y textura), la relación de aspecto y los efectos: curvatura, líneas de barrido, máscara de fósforo y esquinas oscuras en los de tubo; nitidez y reflejo en los modernos.

### XMB

- **Navegar:**
  - izquierda y derecha cambian de categoría (plataformas, colecciones y música);
  - arriba y abajo recorren sus elementos.
- **Presentación:** tras unos segundos en un juego aparece su presentación 3D, con su música si la tiene.
- **Menú de opciones (Triángulo / Y):** abre una banda a la derecha. Su primera entrada, **Opciones del juego…**, abre las opciones del juego. Atrás la cierra.
- **Tema y apariencia…:** «Color del mes» (predeterminado, como en PS3), «Clásico azul», «Oscuro» o «Personalizado», con el color de las ondas, el fondo, el brillo y una imagen propia.
- **Logotipos de las categorías…:** descarga los logotipos originales de las plataformas desde Wikimedia Commons (solo para tu instalación), o elige una imagen propia para cada categoría. También aparecen en las placas del Librero.
- El portable personal usa los sonidos de navegación de PS3 de forma predeterminada. Ajusta el volumen en la configuración general de audio de la interfaz.
- **Jugar:** el icono crece y la pantalla se oscurece mientras el juego se inicia. Al volver, sigue seleccionado el mismo juego.
- **Icono de descarga:** marca los juegos de tienda que no están instalados.
- **Música:** una categoría con tres carpetas: Bandas sonoras, Álbumes y Playlists (primero «Canciones favoritas» y «Descargadas»). Confirmar entra en una carpeta, en un álbum o en una playlist; Atrás sube un nivel. Tras unos segundos en un álbum aparecen su funda y su vinilo en 3D.
- **Reproductor:** al elegir una canción, el menú se aparta y queda el reproductor sobre el visualizador. También se abre desde Opciones › **Reproductor de música** o tras 10 segundos sin tocar nada.
  - Confirmar pausa o reanuda; izquierda y derecha cambian de canción; LB / RB (o Q / E) cambian de visualizador.
  - Atrás, arriba o abajo devuelven el menú, y la música sigue sonando. Con el ratón, usa los botones del reproductor.
- **Visualizadores:** ocho, solo en la XMB: Ondas, Espectro, Túnel, Partículas, Geometría, Espacio, Remolino y Magnetosfera. En Opciones › **Preferencias de música…** eliges el predeterminado y si cambian solos cada 30 segundos.

## 5. La ficha, la inspección y el manual

- **Ficha:** datos (con búsqueda en Wikidata o en tu propia biblioteca), tus datos personales (favorito, valoración, estado), recursos, bandas sonoras, vídeos, emulador e historial de partidas.
- **Inspección 3D:**
  - gira la caja con la cruceta o el stick derecho;
  - acerca con los gatillos o la rueda;
  - Confirmar abre la caja, saca el disco o el cartucho y juega.
- **Formato físico:** el formato y sus medidas se pueden cambiar por juego.
- **Imágenes y modelo 3D** (opciones del juego, en las tres interfaces): abre el administrador de recursos a pantalla completa.
  - Las pestañas muestran la imagen actual de cada recurso y siguen el formato físico del juego: conjuntos, portada, contraportada, lomo, un disco por pestaña, etiqueta del cartucho, manual, música…; cambia de pestaña con LB/RB o RePág/AvPág.
  - A la izquierda, **En tu estante**: la imagen que usa ahora el juego, de dónde viene y los lomos de sus vecinos.
  - A la derecha, las versiones encontradas (la búsqueda empieza sola), la mejor coincidencia primero, con región, tipo, proveedor y calidad. Filtra por región, tipo o proveedor (F lleva a los filtros). Elige una versión para verla ampliada junto a la actual y pulsa **Usar esta**; Atrás vuelve a las versiones. Si ya había una imagen, se pide confirmación. Portada y contraportada también ofrecen las carátulas completas encontradas; al usar una se recorta su lado. Si guardaste antes una carátula completa, aplicar portada, lomo o contraportada la elimina, y se avisa antes. Los botones de la vista previa siempre quedan a la vista. El folleto digital de los juegos de PC usa la portada.
  - **Conjuntos**: aplica de una vez la portada, contraportada, lomo y discos de una misma edición de LaunchBox.
  - **Caja 3D** (solo juegos de PC): activado, el juego se muestra como Big Box de PC; desactivado, como folleto digital. Vale solo para ese juego, sea cual sea el ajuste general.
  - También puedes usar un archivo de tu equipo o quitar la imagen. Un disco sin etiqueta propia usa la del disco 1.
- **Juegos de PC** (menú universal › Ajustes › Recursos gráficos): elige si los juegos de PC sin formato propio se muestran como folleto digital (por defecto) o como Big Box de PC. Si los datos del juego indican su edición (big box, DVD, caja jewel), se usa esa.
- **Proveedores de imágenes** (menú universal › Ajustes › Recursos gráficos):
  - **LaunchBox**: pulsa «Descargar la base» (unos 110 MB) para buscar sus portadas, lomos, discos y conjuntos en tu equipo.
  - Activa, desactiva y ordena LaunchBox, SteamGridDB, Wikimedia Commons, MusicBrainz/Cover Art Archive, Discogs, iTunes, Fanart.tv, TheAudioDB, Deezer y Bing Imágenes (búsqueda web con el título y la parte buscada). Cada proveedor dice qué imágenes de álbum ofrece y su estado; **Comprobar** hace una búsqueda real.
  - SteamGridDB, Discogs y Fanart.tv solo funcionan si introduces tu propia clave gratuita; se guarda cifrada en tu usuario de Windows y no entra en las copias de seguridad.
    - **Discogs:** inicia sesión en discogs.com › Settings › Developers › «Generate new token» y pega el token.
    - **Fanart.tv:** crea una cuenta en fanart.tv, abre tu perfil › API y copia tu «Personal API Key».
    - iTunes, Deezer, TheAudioDB y MusicBrainz/Cover Art Archive no necesitan clave.
  - **Orden del arte musical:** elige Portada, Contraportada o Vinilo y ordena sus proveedores. El formato de la edición cuenta antes que el proveedor (vinilo, CD, otros, digital).
  - **Completar la biblioteca** busca las portadas, contraportadas y vinilos que falten en todos los álbumes, sin tocar los que elegiste tú.
  - **Formato y estante**: formato, región, edición, número de discos y en qué estante se muestra el juego (por ejemplo, un juego de PC entre los de PlayStation 2). El juego se sigue ejecutando igual.
- **Leer manual:** abre el PDF, CBZ o imagen del juego y recuerda la página por perfil.

**Biblioteca de juegos** (menú universal › Biblioteca de juegos › Administrar biblioteca) ocupa la pantalla: busca por título y filtra por origen, plataforma, colección, favoritos y estado, e instalación; **Ver como cuadrícula / lista** cambia la vista. Confirmar un juego abre su ficha: la caja 3D a la izquierda y las pestañas General, Metadatos, Recursos, Emulación, Vídeos y Soundtracks.

## 6. Música

- **Abrir:** el menú universal (**Música**) o, fuera de las interfaces, el menú rápido (R3 / F5) abre la biblioteca **Música**, con su propio aspecto oscuro. A la izquierda están las secciones Álbumes, Bandas sonoras, Playlists, Favoritos, Buscar y Estadísticas.
- **Álbumes:** cada álbum se ve como una portada cuadrada con su nombre y artista. Al confirmar se abre con la portada grande y sus canciones; B / Esc vuelve a las portadas.
- **Reproducir:** la barra de abajo muestra la canción, los controles, el progreso y el volumen. El botón de pantalla completa (o **Reproductor completo** en el mini reproductor) abre el reproductor grande, con los colores de la portada. La música sigue sonando al volver a los juegos, y cada canción nueva se anuncia unos segundos arriba a la derecha.
- **Playlists:** «Canciones favoritas» y «Descargadas» se crean y se actualizan solas. Tus playlists pueden llevar una imagen propia; si no, se genera un mosaico con sus portadas.
- **Sin conexión:** ✓ indica que una canción está en tu equipo y la nube que se escucha en línea. **Quitar descarga** borra el archivo descargado y la canción vuelve a escucharse en línea.
- **Importar:**
  - desde carpetas locales;
  - **desde YouTube**, con dos opciones (necesita yt-dlp, que el propio programa descarga y verifica):
    - **Bandas sonoras:** elige un juego de tu biblioteca o escribe el nombre de otro juego; las sugerencias aparecen mientras escribes, una por consola, porque a veces cada consola tiene su propia banda sonora. La búsqueda tiene en cuenta el nombre y la consola y muestra listas oficiales y no oficiales; elige una, revisa sus canciones e impórtala. Se guarda en Bandas sonoras.
    - **Música:** busca por canción, álbum o artista e importa los álbumes o listas que quieras. Se guarda en Álbumes.
    - También puedes **pegar un enlace** de vídeo, lista o álbum.
- **Varias versiones de un juego:** si importas la banda sonora de un juego en dos consolas (por ejemplo, PlayStation 2 y Game Boy), aparecen juntas en una sola tarjeta de Bandas sonoras; al abrirla, los botones de versión pasan de una a otra.
- **YouTube:**
  - las canciones se escuchan en streaming, o descargadas en la máxima calidad disponible para escucharlas sin conexión;
  - el streaming y la descarga de YouTube son para uso personal; revisa sus condiciones.
- **Bandas sonoras de un juego:** en la ficha, **Bandas sonoras…** busca la del juego por su nombre y te deja escuchar antes de importar. Cada juego puede tener varias asociadas.

## 7. Vídeos

En la ficha, **Vídeos del juego** reúne los tráileres, anuncios, entrevistas y documentales:

- **Añadir:** desde archivos, enlaces de YouTube o una búsqueda.
- **Descargar:** los vídeos de YouTube se pueden descargar para verlos sin conexión.
- **Cómo se abren:** desde las opciones del juego (Y / O) › **Vídeos**, con la miniatura, el título y la duración de cada uno. Nunca se reproducen solos.
- **Dónde se ven:**
  - Cuadrícula: en la presentación de arriba, en una ventana o a pantalla completa.
  - Librero: en el televisor, con los controles en un panel a su lado.
  - XMB: como fondo, detrás del menú, o a pantalla completa.
- **Durante el vídeo:** la música se pausa. Sobre el televisor, la XMB o la pantalla completa, los controles se ocultan a los 3 segundos y vuelven al tocar cualquier botón.
- **Al terminar:** el reproductor se queda en el último fotograma y la música sigue. Confirmar lo vuelve a ver; Atrás lo cierra.

## 8. Windows

- **Menú universal (Menú / Tab, o botón Guía):**
  - **Forma:** un panel a la derecha de la pantalla, sobre la interfaz oscurecida. La música sigue sonando.
  - **Navegación:** cada sección se abre en el mismo panel; B / Esc o ← vuelven a la sección anterior con la misma opción seleccionada, y Menú / Tab lo cierra.
  - **Secciones, por orden:**
    1. Biblioteca de juegos: administrar, importar, metadatos en lote y estadísticas.
    2. Música: abre directamente la biblioteca de música.
    3. Aplicaciones.
    4. Buscar.
    5. Cambiar de interfaz.
    6. Opciones de interfaz: las de la interfaz activa (por ejemplo, Opciones de Cuadrícula), incluidas sus carpetas, colecciones y orden.
    7. Ajustes rápidos: audio, rendimiento gráfico (límite de fotogramas, reducir movimiento y bajo consumo, que se guardan al momento), monitor y ajustes de Windows.
    8. Descargas.
    9. Usuario y configuración: abre **Ajustes** a pantalla completa (ver abajo).
    10. Mostrar escritorio.
    11. Salir y energía (siempre con confirmación).
- **Mini reproductor:** mientras suena música, abajo a la izquierda de cada interfaz aparece un mini reproductor con la canción, su progreso y los botones Anterior, Pausar/Reanudar, Siguiente, Reproducción actual y Reproductor completo. Con el ratón basta con llevar el puntero hasta él. Con el mando, R3 (con el teclado, F5) entra en él; izquierda y derecha recorren sus botones, Confirmar los usa y B / Esc (o el mismo botón) vuelve al juego seleccionado. En la XMB se aparta mientras está abierto su reproductor propio.
- **Ajustes** (Usuario y configuración, o F1):
  - **Forma:** una pantalla completa con las categorías a la izquierda y, a la derecha, las opciones de la elegida, cada una con su valor actual y una descripción.
  - **Categorías:** Usuarios y perfiles (incluido el idioma), Interfaces (interfaz de inicio, interfaces activas y opciones de la interfaz), Pantalla y accesibilidad, Sonido, música y vídeo, Controles, Emuladores, Biblioteca y metadatos, Recursos gráficos, Almacenamiento y descargas, Windows y energía, y Sistema (respaldo, repetir asistente, acerca de).
  - **Navegación:** arriba y abajo recorren las categorías; → o Confirmar entra en sus opciones; ← o Atrás vuelve a la categoría, y Atrás otra vez sale al menú (o a la interfaz si entraste con F1).
  - **Valores simples** (tamaño del texto, contraste, movimiento, fotogramas, idioma, interfaz de inicio): Confirmar pasa al siguiente valor y se guarda al momento.
  - **Calidad gráfica** (en Pantalla y accesibilidad y en los ajustes rápidos): bajo, medio, alto o ultra, o cada opción por separado (sombras, suavizado de bordes, reflejos, oclusión ambiental, filtrado anisotrópico y resolución de las texturas). Se aplica al momento y vale para todo el equipo. «Alto» es el predeterminado; «bajo» quita sombras y efectos pero no cambia la composición. El **tamaño máximo de la caché** de imágenes está en Almacenamiento y descargas.
  - **Sonido, música y vídeo:** el volumen de cada categoría (sonidos de la interfaz, música ambiental, música, música de los juegos y tráilers), la música ambiental de cada interfaz y el juego de sonidos (diseñado, suave o personalizado). Para el personalizado, pon en la carpeta de sonidos archivos `move`, `confirm`, `back`, `error`, `open` o `launch` (.wav, .ogg o .mp3), o en sus subcarpetas `grid`, `shelf` o `xmb` para una sola interfaz. La música ambiental calla cuando suena otra música, un tráiler o un juego. Los sonidos de la interfaz se activan en **Controles**.
- **Notificaciones:** tarjetas pequeñas arriba a la derecha durante 5 segundos (canción nueva, descarga completada, mando conectado…). No suenan, no se guardan y no aparecen mientras juegas.
  - **El resto** abre su ventana o su pantalla de siempre; al cerrarla vuelves a la misma opción de Ajustes.
- **Opciones del juego (Y / O):** muestran el juego (imagen, plataforma, tienda, estado) y sus acciones: jugar, inspeccionar, ficha, imágenes y modelo 3D, tráilers, banda sonora, favoritos, organizar, ajustes del juego y eliminar de la biblioteca. **Eliminar de la biblioteca** pide confirmación y no desinstala el juego ni toca sus archivos.
- **Modo consola** (en los ajustes o con el acceso «modo consola»):
  - abre el launcher a pantalla completa y oculta la barra de tareas;
  - al cerrar el launcher, la barra vuelve, aunque el programa haya fallado o Explorer se haya reiniciado.
- **Inicio con Windows:** el launcher puede arrancar al iniciar sesión.

## 9. Contenido comunitario (suspendido)

- **Suspendido desde diciembre de 2026:** el menú universal ya no lo muestra y el launcher no instala ni usa paquetes. Los paquetes ya instalados se conservan en la carpeta `data/packages` y pueden volver si la función se reactiva. Lo que sigue describe la función conservada.
- **Paquetes `.plpack`:** añaden modelos 3D de cajas, televisores y tornamesas, plantillas, materiales, decoraciones y widgets.
- **Al instalar:** el launcher valida cada paquete y muestra su licencia y su atribución. Si lo rechaza, explica el motivo y no instala nada.
- **Editor de widgets:** crea widgets propios con el mando y los exporta como paquete.
- **Paquete oficial:** viene incluido y es de dominio público (CC0).

## 10. Accesibilidad y apariencia

- **Apariencia** (en **Ajustes › Pantalla y accesibilidad**, o en los ajustes del perfil):
  - **Tamaño del texto** (100 a 145 %);
  - **Alto contraste**;
  - **Reducir movimiento**: la cámara y los modelos dejan de animarse;
  - **Límite de FPS**;
  - preajustes **Estándar**, **Lectura** y **Bajo consumo**.
- **Lectores de pantalla:** todos los controles tienen un nombre accesible. El Librero y la XMB anuncian el juego seleccionado.
- **Teclado en pantalla:** todos los textos se pueden escribir con el mando con el teclado de estilo PS5 (QWERTY con ñ, símbolos y acentos, sugerencias). □ borra, △ pone un espacio, L1/R1 mueven el cursor, L2 pone mayúscula, R2 o Start confirman y ○ cancela; también acepta el teclado físico y el ratón. En los buscadores aparece solo al llegar con el mando.

## 11. Datos, respaldos y almacenamiento

- **Dónde están tus datos:** el instalador y el portable guardan los datos en la carpeta `data`, junto al ejecutable. Las compilaciones de desarrollo del repositorio usan la carpeta común `user-data` de su raíz.

- **Respaldo y restablecimiento:** exporta e importa una copia de tus datos, que incluye los perfiles, la biblioteca, la música, los paquetes y los ajustes.
- **Elegir archivos y carpetas:** el botón «Explorar…» de los respaldos, de la biblioteca (ejecutables, ROM y carpetas) y de la imagen del avatar abre el explorador del launcher, que se usa igual con mando, teclado y ratón. Confirmar entra en una carpeta o elige el archivo; Atrás sube un nivel y, desde las unidades, cierra. Solo se muestran los archivos del tipo pedido. Al guardar un respaldo escribes el nombre (también con el teclado en pantalla) y, si ya existe, se pide pulsar otra vez para reemplazarlo.
- **Almacenamiento:** una barra muestra lo que ocupa cada tipo de contenido (carátulas, discos y manuales, imágenes, música, vídeos y cachés) y una lista los recursos que más ocupan; Confirmar abre ese juego en su pestaña Recursos. También vacía la caché y comprime los recursos.
- **Descargas:** tarjetas agrupadas en En curso, Pendientes, Con error y Completadas, con progreso, velocidad y tiempo restante. Desde ahí se descarga ahora, se reintenta, se cancela (también la música y los vídeos de YouTube) y se quitan las completadas.

## 12. Acerca de y licencias

**Menú universal › Usuario y configuración › Sistema › Acerca de** muestra:

- la versión;
- los créditos;
- los avisos de terceros;
- las licencias del motor Godot.

Los textos completos de las licencias están en la carpeta `licenses`, junto al ejecutable.

## 13. Problemas frecuentes

- **Un juego no arranca:** el motivo aparece en pantalla y el detalle en `data/logs/launch.log`.
- **YouTube deja de funcionar:** actualiza yt-dlp desde **Música › Importar… › Desde YouTube…**.
- **El mando no responde al botón Guía:** Windows puede reservarlo para la Game Bar. Usa el botón Menú (Start) o Tab.

## 14. Más detalles

En **Recursos del juego → Editar imagen** puedes recortar, girar, escalar y ajustar el brillo, el contraste y la saturación. Arrastra en la vista previa o ajusta los márgenes por píxel. Con el mando usa arriba y abajo para cambiar de control, e izquierda y derecha para ajustar un deslizador. **Restaurar original** recupera la imagen asociada antes de editarla.

Selecciona una **Carátula completa** y elige **Dividir carátula** para obtener portada, lomo y contraportada. Revisa la propuesta, ajusta ambos cortes si hace falta y guarda las tres piezas. La carátula completa se conserva.

En **Recursos y descargas** del asistente puedes elegir qué tipos necesita el perfil, cuándo descargar y cuánto queda por descargar de los enlaces en cola que ya informaron su tamaño. Para guardar un recurso desde un enlace directo, entra en **Recursos del juego → Añadir enlace HTTPS**. La cola se consulta en **Menú universal › Descargas**.

En **Menú universal › Usuario y configuración › Almacenamiento**, la caché de presentación muestra su tamaño por separado. Puedes vaciarla para recuperar espacio. La aplicación vuelve a generar las vistas cuando las necesita.

En unidades compatibles con la compresión de Windows, los recursos administrados nuevos se comprimen automáticamente sin cambiar su contenido. **Almacenamiento** indica el ahorro cuando Windows lo reporta.

**Usuario y configuración → Almacenamiento → Optimizar recursos guardados** reduce copias existentes cuando hay ahorro. **Preferir compresión portátil** usa la compresión interna de Project Launcher incluso en NTFS. La aplicación también recurre a ella si Windows rechaza la compresión nativa.

Para un juego importado desde Steam, abre **Recursos del juego → Buscar arte local de Steam**. Puedes revisar imágenes de la caché y elegir cuáles copiar a los tipos habilitados que todavía están vacíos.

**Menú universal › Usuario y configuración › Recursos gráficos › Región del arte** establece la preferencia global para el arte de Steam. Desde **Recursos del juego → Región del arte de este juego** puedes elegir una excepción o volver a heredar el ajuste global.

En **Recursos del juego → Buscar imágenes en Commons** puedes buscar por título o escribir `File:` seguido del nombre exacto. Abre la ficha para revisar la imagen y su licencia, elige el tipo de recurso y añádela a la cola. La búsqueda inicial admite PNG, JPEG y WebP con licencia CC0. En modo bajo demanda, inicia la descarga desde **Descargas de recursos**.

En **Fuentes de metadatos** puedes activar Biblioteca local o Wikidata, ordenar las sugerencias y decidir cuándo buscar. Biblioteca local aprovecha fichas de otras ediciones guardadas y funciona sin conexión. Abre **Ficha y metadatos** de un juego para revisar y confirmar sugerencias o editar los campos manualmente.

**Editar campos** abre un formulario desplazable con Guardar y Cancelar en el pie. La ficha admite fecha completa, franquicia, jugadores, modos, idiomas, clasificación de edad, región, formato, discos y datos técnicos, entre otros campos.

En **Ficha y metadatos → Mis datos del juego** puedes marcar un favorito, darle una valoración de 1 a 5 y elegir su estado. La biblioteca permite filtrar por favoritos o por estado del perfil activo.

Las coincidencias de Wikidata pueden incluir **Valoraciones externas** e identificadores de catálogo. Se guardan al confirmar la coincidencia y se pueden corregir en **Editar campos**.

En Biblioteca de juegos, **Revisar metadatos en lote** permite marcar una coincidencia por juego y aplicarlas juntas. **Editar metadatos en lote** permite elegir los juegos y cambiar un campo común. El diálogo muestra el valor y los juegos incluidos antes de guardar.

En Cuadrícula, Librero y XMB, **Confirmar** inicia el juego seleccionado. **Opciones del juego** (Y / O) → **Ficha, recursos y ajustes del juego** abre la ficha del juego, donde **Jugar** es la primera acción. Los EXE y accesos directos se ejecutan directamente, los enlaces cloud se abren en el navegador y los juegos de Steam o Epic se inician con su cliente; si no están instalados, el botón ofrece instalarlos. La ficha muestra el tiempo jugado que el programa pudo observar. Al terminar el juego, el launcher vuelve al frente con el mismo juego seleccionado. Los errores se resumen en pantalla y se detallan en `data/logs/launch.log`.

**Menú universal › Biblioteca de juegos › Estadísticas** muestra en gráficas el tiempo observado del perfil activo por plataforma, por mes (últimos 12 meses) y los juegos más jugados; las pestañas **Álbumes** y **Soundtracks** muestran las escuchas por artista, álbum y canción. La lista **Detalle** tiene todas las cifras en texto. En la ficha, **Historial de partidas** lista las sesiones de ese juego. Las partidas sin duración medible se cuentan aparte.

Para jugar ROM e imágenes de disco, añade tus emuladores ya instalados en **Menú universal › Usuario y configuración › Emuladores**: nombre, ejecutable, argumentos (`{rom}` es la ruta del juego) y plataformas. Cada plataforma puede tener varios emuladores y uno predeterminado. En la ficha de una ROM, **Emulador del juego** permite elegir otro emulador y argumentos propios para ese juego.
