# Fase 8

Biblioteca musical. Requisitos de origen: [MUSIC_LIBRARY.md](MUSIC_LIBRARY.md), [MULTIMEDIA.md](MULTIMEDIA.md), [INTERFACE_SHELF.md](INTERFACE_SHELF.md), [INTERFACE_XMB.md](INTERFACE_XMB.md) y el punto 8 de [ROADMAP.md](ROADMAP.md).

| ID | Criterio | Evidencia prevista |
| --- | --- | --- |
| F8-01 | Biblioteca independiente de los juegos con archivos locales (MP3, OGG, Opus, FLAC, WAV, M4A, AAC, WMA, AIFF, APE, WavPack) | Pruebas del núcleo: escaneo, agrupación por álbum y disco, arte de carpeta y embebido |
| F8-02 | Separación obligatoria de bandas sonoras (juegos, películas, series, anime, otros medios) y álbumes (álbum, single, EP, recopilación, concierto) en la interfaz y las estadísticas | Pruebas del núcleo; regresión: pestañas separadas |
| F8-03 | Clasificación obligatoria al importar con sugerencia corregible; reclasificar mueve las estadísticas | Pruebas del núcleo; regresión del diálogo de clasificación y de la edición |
| F8-04 | Listas personalizadas que mezclan categorías; cada canción cuenta en su categoría original | Pruebas del núcleo; regresión de listas |
| F8-05 | Favoritos de álbumes y canciones; estadísticas por canción, álbum y artista, por perfil | Pruebas del núcleo; regresión de favoritos y estadísticas tras una escucha real |
| F8-06 | Metadatos automáticos desde las etiquetas, editables; sin letras | Prueba de LibVLC; regresión del editor |
| F8-07 | Reproducción en segundo plano al navegar, con prioridad sobre la música de los juegos; pausa al lanzar un juego y reanudación al volver (propuesta, desactivable) | Regresión: la música sigue entre pantallas, cede la XMB y se pausa al jugar |
| F8-08 | Acceso por la sección Música y por un menú rápido | Regresión: botón Música de las tres interfaces y atajo F5 o botón del mando |
| F8-09 | Cuadrícula: app moderna con las dos secciones, controles, cola, búsqueda, aleatorio y repetición | Regresión con mando |
| F8-10 | Funda y vinilo 3D inspeccionables en todas las interfaces; arte de portada, reverso y vinilo; arte de CD solo para portada y reverso; diseño generado con los colores de la portada; un vinilo por álbum | Regresión de la inspección |
| F8-11 | Librero: mueble de vinilos con dos compartimentos, materiales personalizables y tornamesa; animación de extraer el vinilo y colocarlo; giro, brazo y controles flotantes; inspeccionar otros álbumes durante la reproducción | Regresión con mando |
| F8-12 | XMB: dos categorías de música, reproductor de estilo PS3 y visualizadores (ondas, espectro, túnel, partículas, geometría, espacio) con cambio manual o automático, reactivos al audio | Regresión con mando |
| F8-13 | YouTube: importar listas, embed oculto y descargas por álbum o pista | Pruebas del núcleo con un yt-dlp simulado; regresión con mando de la importación, el streaming y las descargas. Pendiente la prueba contra YouTube real |

## Estado

Fase cerrada el 2026-12-07. F8-13 se implementó el mismo día, tras la autorización del usuario (ver DECISIONS); falta su prueba contra YouTube real. Todo lo demás está verificado con `Test.ps1 -Desktop` (sin ventana y en escritorio) y con la regresión del portable `build/portable-ad1b1033`, que importa y reproduce música con LibVLC.

### Commits

- **Núcleo (90d667c, esquema 29):** `MusicStore`, `MusicQueue` y el motor LibVLC (`ProjectLauncher.Media.Windows`), cubiertos por `MusicTests`.
- **Sección Música, reproductor global y vinilo (65f16b0).**
- **Librero (b66b0b6).**
- **XMB (07e3adb).**
- **Arte del CD en las fundas (posterior).**

### Evidencia por criterio

- **F8-01:**
  - El escaneo agrupa por carpeta de álbum. Las subcarpetas CD1 y Disc2 cuentan como discos del mismo álbum.
  - Separa los álbumes etiquetados de una carpeta compartida.
  - Toma el arte de la carpeta (cover, back, vinyl, cd) y el embebido.
  - Sin etiqueta de título, el nombre del archivo se limpia («01 Aurora.wav» → «Aurora»).
  - Formatos admitidos: MP3, OGG, Opus, FLAC, WAV, M4A, AAC, WMA, AIFF, APE y WavPack.
- **F8-02:**
  - Pestañas separadas en la sección Música, el Librero y la XMB.
  - Estadísticas por sección.
- **F8-03:**
  - Diálogo de clasificación obligatoria, con la sugerencia preseleccionada y una casilla por álbum.
  - Reclasificar desde «Editar…» mueve las estadísticas; la regresión lo comprueba con una escucha real.
- **F8-04:** las listas mezclan secciones, se reordenan, se quitan canciones y se renombran.
- **F8-05:**
  - Favoritos de álbumes y de canciones.
  - Estadísticas por canción, álbum y artista, y por perfil.
  - Una escucha cuenta como reproducción al pasar 30 s o la mitad de la canción.
- **F8-06:**
  - Título, artista, álbum, género, año, pista, disco y duración salen de las etiquetas.
  - Editor de álbum y de canción, e imágenes de portada, reverso, vinilo y CD.
  - Sin letras.
- **F8-07:**
  - `LauncherMusic` suena al navegar entre pantallas.
  - La música propia de un juego en la XMB no suena mientras suena la biblioteca.
  - Pausa al lanzar un juego y reanudación al volver, con la propuesta activada por defecto y desactivable en «Preferencias de música».
  - La regresión lo comprueba con un lanzamiento real.
- **F8-08:**
  - Botón ♪ en la barra de Cuadrícula, Librero y XMB.
  - Menú rápido con F5 o con el botón de música del mando: R3, o L3 o el botón extra si R3 ya tiene uso.
- **F8-09:** la sección Música (la app moderna de la Cuadrícula) tiene:
  - Búsqueda, cola, aleatorio, repetición (no, todo o una), volumen y barra de progreso.
  - Todo guardado por perfil.
- **F8-10:**
  - Funda de 314 mm con portada y reverso; si faltan, usa el arte del CD.
  - Vinilo con el arte propio del vinilo o una etiqueta generada con los colores de la portada. Nunca usa el arte del CD.
  - Un vinilo por álbum.
  - Inspección para girar, acercar y sacar o guardar el vinilo desde las tres interfaces.
- **F8-11, el Librero:**
  - Mueble a la derecha del librero, con dos compartimentos, fundas de canto y la funda elegida girada mostrando su portada.
  - Se entra pulsando derecha al final de un estante.
  - Tornamesa arriba:
    - Al reproducir, la funda sale, el vinilo se posa en el plato, baja el brazo y el plato gira a 33⅓ rpm.
    - Controles flotantes sincronizados.
    - Se pueden inspeccionar otros álbumes y la funda actual durante la reproducción.
  - Material, color y textura del mueble configurables.
  - Con Reducir movimiento, el disco aparece colocado y el plato quieto.
- **F8-12, la XMB:**
  - Categorías Bandas sonoras y Álbumes con iconos propios; los álbumes se abren en canciones.
  - Funda y vinilo 3D a los tres segundos.
  - Reproductor de estilo PS3.
  - Visualizadores:
    - Seis: ondas, espectro, túnel, partículas, geometría y espacio.
    - Reaccionan al espectro real: el tono de prueba de 440 Hz da su pico en la banda de unos 450 Hz, también en el portable.
    - Cambio manual con LB y RB, o con Q y E, y cambio automático opcional cada 30 s.
    - El menú se aparta tras 10 s.
- **F8-13, YouTube (commit 16311e9), con yt-dlp:**
  - «Importar… › Desde YouTube…» acepta listas, álbumes de YouTube Music (`OLAK5uy_…`), vídeos, enlaces `youtu.be` y `music.youtube.com`, e identificadores de lista.
  - La lista se convierte en un álbum que pasa por la clasificación obligatoria. La portada sale de la miniatura de mayor tamaño.
  - Las canciones se guardan con la ruta `youtube:<id>`, se marcan «· YouTube» y suenan en streaming por LibVLC, sin reproductor visible. El enlace de audio se resuelve al reproducir y se reutiliza hasta que caduca.
  - Funcionan en las tres interfaces, en el menú rápido, en la tornamesa y en los visualizadores, porque pasan por `LauncherMusic`.
  - «Descargar canción» y «Descargar álbum» guardan el mejor audio que ofrece YouTube, sin recodificar ni usar ffmpeg, en `<datos>/music-downloads/<Artista - Álbum>/`. Después la canción apunta al archivo y suena sin conexión.
  - yt-dlp no se incluye en el paquete. Se descarga bajo petición desde la última versión en GitHub, se verifica con `SHA2-256SUMS` y se guarda en `<datos>/tools/yt-dlp.exe`. El mismo botón lo actualiza.
  - Verificado con `YouTubeMusicTests` (enlaces, análisis del JSON, caché de enlaces, descargas, rechazo de archivos fuera de la carpeta, argumentos y sumas) y con `CheckYouTubeMusic` de la regresión, que usa un yt-dlp simulado sin red.
  - **No verificado contra YouTube real:** el sistema de permisos de esta sesión bloqueó descargar y ejecutar yt-dlp (ver TECHNICAL_PENDING).

### Dependencias diferidas

- **Modelos oficiales o comunitarios de la tornamesa:** se cargarán con los paquetes comunitarios de la fase 11. La tornamesa actual es procedural.
- **Descarga automática de portadas, reversos y arte de vinilo, y metadatos en línea:** necesitan un proveedor con licencia o credenciales. Hoy el arte viene de la carpeta, de las etiquetas o del usuario.
