# Pendientes activos

Registro único de pendientes. Sustituye a `TECHNICAL_PENDING.md` y `redesign/REDESIGN_PENDING.md` (consolidados el 2026-12-10; el texto original está en Git, ver [archive/INDEX.md](archive/INDEX.md)). Se conservan los identificadores originales. Un pendiente se cierra aquí (tachado con la fecha y el commit) o se borra solo cuando está resuelto y verificado.

**Prioridad:** Alta (afecta al uso o puede perder datos) · Media (afecta a la calidad o falta verificarlo) · Baja (pulido o mejora).
**Estado:** Abierto · Revisión usuario (lo decide o valida el usuario) · Hardware (necesita equipo o intervención física) · Bloqueado (credenciales, terceros o publicación) · Observación (sin reproducir de forma fiable).

Las causas que no se han confirmado se indican como hipótesis.

## Estabilidad y técnicos

| ID | Descripción | Sistema | Prior. | Estado | Reproducción / dependencias |
| --- | --- | --- | --- | --- | --- |
| P-R0-05 | Cierre con 0xC0000409 en `amdxx64.dll` 32.0.21045.29003, desplazamiento `0xdc4db5`, al terminar el proceso. También en `testhost.exe` (pruebas .NET, sin Godot). Los arranques y cierres reales con ventana salen limpios con Vulkan y D3D12; desactivar la decodificación por hardware de LibVLC no lo evita. **Hipótesis (sin confirmar):** representación de PDF de Windows (`Windows.Data.Pdf`, usa Direct3D). No afecta a los datos. | Windows / GPU | Media | Observación | Ocurre siempre al final de la regresión con mando sin ventana (`Test.ps1`, `Package.ps1`), que lo avisan solo si la prueba ya pasó. Registro de Windows: evento 1000 de Aplicación. Validar con otro controlador AMD u otra GPU. |
| P-R2-06 | La prueba en ventana real se quedó una vez 28 min sin avanzar antes de cargar LibVLC (4 mandos detectados en vez del simulado). Siete repeticiones sin bloqueo. | Pruebas | Baja | Observación | `Test.ps1` lo corta a los 30 min con un error claro. |
| P-TP-01 | Una vez «Vulkan device was lost» (`VK_EXT_device_fault`) en la regresión en ventana real; la repetición pasó. | GPU AMD | Baja | Observación | Sin reproducción. |
| P-R17-01 | Librero con 5000 juegos: fotograma aislado de ~270 ms al bajar de estante y p95 de 25 ms navegando (igual que antes de R17). **Hipótesis:** reconstrucción del estante o caja flotante. | Librero | Media | Abierto | `scripts/Benchmark.ps1` (informe `build/benchmark-5000-*.json`). |
| P-R17-02 | Tras 50 cambios de interfaz siguen apareciendo ~34 objetos de Godot cada 50 cambios (memoria de vídeo y estática estables). Origen sin investigar. | Interfaces | Baja | Abierto | `Benchmark.ps1` (100 cambios de interfaz). |
| P-R1-04 | El escalado afecta al texto y a la Cuadrícula; otras piezas de tamaño fijo (tarjeta del Librero, filas de la XMB) no crecen en 4K. | Interfaces | Media | Abierto | Comprobar en un monitor 4K real (ver P-R1-03). |
| P-R11-02 | El panel junto al televisor necesita ~140 px a su derecha; en ventanas muy estrechas vuelve a la franja inferior. | Televisor | Baja | Abierto | Ventana estrecha. |
| P-R6-04 | El icono de descarga de los juegos no instalados en la XMB solo se comprueba con su función auxiliar (no hay juego de tienda sin instalar en la regresión). | XMB | Baja | Abierto | — |
| P-R7-04 | En la regresión, «Imágenes y modelo 3D» se pulsa con el mando en la Cuadrícula pero con clic simulado en Librero y XMB (la pulsación del mando no llegaba; causa sin investigar). | Pruebas | Baja | Abierto | `ProfilesScreen.Smoke.cs`, comprobación de R7. |
| P-R10-02 | La apertura del reproductor de la XMB por inactividad (10 s) no tiene comprobación propia (comparte código con la apertura a petición). | XMB | Baja | Abierto | — |
| P-R4.2-03 | Un `ps1-pal.glb` propio del usuario no se migra solo (renombrar a `cd-jewel.glb`); igual con `ds-eu.glb` → `ds-case.glb` (P-R4.2-04). | Modelos físicos | Baja | Abierto | Solo afecta a modelos GLB personalizados antiguos. |
| P-TP-02 | Optimizar los archivos fuente (PNG) conservando perfiles ICC, transparencia y animación: por evaluar. | Recursos | Baja | Abierto | — |

## Verificación con hardware o entorno real

| ID | Descripción | Sistema | Prior. | Estado | Requisitos |
| --- | --- | --- | --- | --- | --- |
| P-R1-03 | Sin prueba con un mando físico (asignaciones, menú universal, Cuadrícula, inspección, lector de manuales, explorador de archivos). También P-R2-05, P-R3-02, P-R4-04. | Controles | Alta | Hardware | Mando Xbox, PlayStation o Nintendo. Lista en [TESTING.md](TESTING.md). |
| P-R1-03b | Sin monitores reales de 1440p, 4K, ultrapanorámicos ni televisor (solo simulados con ventanas grandes). | Interfaces | Media | Hardware | Monitor o TV. |
| P-TP-03 | Windows 10 (y 1809 para el PDF): todo se verificó en Windows 11 (YouTube, yt-dlp, Deno, LibVLC, vídeo, integración con Windows). | Windows | Media | Hardware | Equipo con Windows 10. |
| P-R17-03 | Rendimiento solo medido en el equipo de referencia (Ryzen 7 5700X, RX 6600). Sin medidas en otras GPU, gráficos integrados ni equipos lentos; sin medir música y vídeo, ni a 1920 × 1080 exactos en pantalla completa. | Rendimiento | Media | Hardware | `Benchmark.ps1` en otro equipo; AV1 a 1080p en equipos lentos. |
| P-R16-01 | Sonido real, música ambiental y fundidos sin comprobar escuchándolos en ventana real. | Sonido | Media | Revisión usuario | Portable con altavoces. |
| P-TP-04 | Narrador o NVDA con una persona (los nombres accesibles se auditan en la regresión). | Accesibilidad | Media | Hardware | Lector de pantalla. |
| P-TP-05 | Emulador real instalado; instalación de un juego de tienda no instalado (el URI de instalación de Epic no está documentado). Un juego que se lanza fuera de su carpeta registrada queda sin duración medida. | Ejecución | Media | Hardware | Emulador y juego no instalado. |
| P-TP-06 | Unidad exFAT real para la compresión de recursos (solo NTFS probado). | Almacenamiento | Baja | Hardware | Unidad exFAT. |
| P-TP-07 | Volumen por aplicación en Windows estable (Insider 26300 no lo ofrece). | Windows | Baja | Hardware | — |
| P-TP-08 | Pregunta interactiva de la desinstalación (solo se probaron los modos silenciosos). | Instalador | Baja | Hardware | `InstallerTest.ps1` no la cubre. |
| P-TP-09 | Primer render con caché de shaders fría en otras GPU (OpenGL incluido). | Rendimiento | Baja | Hardware | — |
| P-TP-10 | Bandas sonoras: la pantalla de búsqueda se pulsó solo contra un proveedor simulado; contra YouTube real se probó el código (buscar, vista previa, importar, asociar). | Música | Media | Revisión usuario | Ficha › Bandas sonoras… › Buscar. |
| P-R18-02 | No se ejecutaron en R18 `Test.ps1 -Desktop`, la batería .NET completa, `InstallerTest.ps1`, `YouTubeLive.ps1` ni `Benchmark.ps1` (solo se ejecutan si el usuario lo pide). | Pruebas | Media | Revisión usuario | Ver [TESTING.md](TESTING.md). |
| P-R8-01 | `YouTubeLive.ps1` falló en R8 al comprobar el tráiler dentro de la XMB (marco 331×215, vídeo 23×28). R11 cambió el tráiler de la XMB a fondo y entonces pasó entero; no se ha repetido desde R11. | XMB / vídeo | Baja | Observación | `YouTubeLive.ps1`. |

## Revisión visual y decisiones del usuario

| ID | Descripción | Sistema | Prior. | Estado |
| --- | --- | --- | --- | --- |
| P-REV-01 | Revisión personal del aspecto de R5 a R18 (Librero, XMB, recursos, música, vinilos, visualizadores, televisor, ajustes, buscador, descargas, estadísticas, perfiles, animaciones, calidad gráfica). Proporciones y colores aproximados sin referencia real: P-R6-02 (XMB, meses), P-R7-05, P-R8-04, P-R9-01, P-R10-01, P-R11-01, P-R13-03 (caja 3D de la ficha pequeña), P-R14-04, P-R15-04, P-R16-03, P-R17-04 (MSAA de «alto»), P-R5-03 (luz de ventana sutil), P-R4.1-01 (soportes y colores aproximados). | Todas | Alta | Revisión usuario |
| P-R3-03 | Con pocos juegos, el desplazamiento horizontal deja columnas vacías (orden por columnas, D-R3-05). | Cuadrícula | Baja | Revisión usuario |
| P-R3-04 | Meter un juego en una carpeta en el diseño libre deja su celda vacía (no se compacta). | Cuadrícula | Baja | Revisión usuario |
| P-R3-07 | Recorte del título en «Imagen completa» sin icono cuadrado; reproductor embebido algo más alto que la presentación en ventanas muy pequeñas. | Cuadrícula | Baja | Abierto |
| P-R1-05 | Encuadre del Librero en 16:9 a pantalla completa (en R1 el mueble quedaba desplazado a la derecha). R5 rehízo la cámara; falta confirmarlo en la revisión personal. | Librero | Baja | Revisión usuario |
| P-R5-01 | Unificar los diálogos de añadir decoración de la Cuadrícula y del Librero (se dejó para R12; no consta que se hiciera). | Cuadrícula / Librero | Baja | Abierto |
| P-R3-05 | Ventanas internas de la Cuadrícula (personalizar, icono por juego, carpetas, widgets) con formularios universales, sin diseño propio. | Cuadrícula | Baja | Revisión usuario |
| P-R12-02 | Contenido interno de Controles, Emuladores, Almacenamiento (parcial), Respaldo y Acerca de con el formulario anterior (P-R2-04). | Configuración | Media | Revisión usuario |
| P-R13-02 | Edición y revisión de metadatos en lote, importación y edición del título con la pantalla anterior. | Biblioteca | Media | Revisión usuario |
| P-R13-04 | La vista de lista o cuadrícula de la biblioteca solo dura la sesión (guardarla exige una migración). | Biblioteca | Baja | Revisión usuario |
| P-R14-01 | Las descargas completadas no se guardan entre sesiones (D-R14-02). | Descargas | Baja | Revisión usuario |
| P-R14-02 | La música no guarda la fecha de cada escucha: una gráfica mensual exigiría registrarla desde ahora. | Estadísticas | Baja | Revisión usuario |
| P-R15-02 | En Librero y XMB el tutorial resalta el título del elemento, no el objeto 3D. | Tutoriales | Baja | Abierto |
| P-R15-03 | Descarga de avatares desde un servicio: no especificada; sería una ampliación. | Perfiles | Baja | Revisión usuario |
| P-R9-02 | El vinilo con la imagen original del disco solo se comprobó en el código (ningún álbum de prueba la tiene). | Vinilos | Baja | Abierto |
| P-R9-03 | En la vista de la tornamesa el panel tapa en parte la funda de pie. | Vinilos | Baja | Abierto |
| P-R5-02 / P-R6-03 | La cámara, la selección y los diálogos del Librero siguen en `BuildShelf`; la navegación de la XMB en el cierre de `BuildXmb` (deuda técnica, sin efecto visible). | Librero / XMB | Baja | Abierto |
| P-R6-01 | El usuario puede importar los sonidos originales de PS3 (`snd_*.wav`/`.ogg`) desde Triángulo › «Sonidos de la XMB…»; mientras tanto suenan tonos propios. | XMB | Baja | Revisión usuario |
| P-R1-02 | Copias antiguas de datos en `build/portable-90c015fc/data` y `build/portable-d036bd01/data` (y otras carpetas `data` de portables anteriores): se conservan por decisión del usuario. | Datos | — | Revisión usuario |
| P-R1-06 | El botón guía puede quedar reservado por Windows (Game Bar); Menu y Tab son el acceso principal. | Controles | Baja | Informativo |

## Bloqueados (credenciales, terceros o publicación)

| ID | Descripción | Estado |
| --- | --- | --- |
| P-BLK-01 | Catálogo poseído de Steam (clave de API y SteamID) y de Epic (sin vía documentada); otras tiendas (GOG, Xbox, Ubisoft, EA, Battle.net, Amazon, itch.io) sin instalaciones de prueba. | Bloqueado |
| P-BLK-02 | RetroAchievements, IGDB, ScreenScraper (P-R7-02, credenciales de desarrollador), TheGamesDB, RAWG, MobyGames: credenciales. No se piden hasta que el usuario lo indique. | Bloqueado |
| P-R7-01 | SteamGridDB y Discogs integrados; solo probada su respuesta sin clave. Falta la búsqueda real cuando el usuario introduzca una clave (Ajustes › Recursos gráficos › Proveedores de imágenes). | Bloqueado |
| P-R7-06 | Bing Imágenes depende de que Bing siga sirviendo su página a un cliente honesto (D-R7-07); P-R7-07: la URL de la página de LaunchBox no está verificada; P-R7-08: la aplicación de un conjunto real de LaunchBox solo se probó simulada. | Observación |
| P-BLK-03 | Publicación: licencia propia, firma de ejecutable e instalador, canal y clave de actualizaciones, inventario de plugins GPL de LibVLC, revisión legal de YouTube (streaming y descargas autorizados solo para uso personal), Bing, logotipos y sonidos (P-R6-05, `LICENSING.md`). No publicar sin autorización. | Bloqueado |
| P-BLK-04 | Modelos GLB de calidad artística con licencia compatible (cajas, TV, tornamesa siguen siendo procedurales). Medidas físicas aproximadas (jewel multidisco, GameCube NTSC/PAL, Blu-ray de PS4/PS5/Xbox, PS3, N64, Big Box y las consolas retro: NES, Super Nintendo, Neo Geo, Master System, Genesis, Game Boy, Game Boy Advance, Game Gear): pasan a verificadas con mediciones reales. | Bloqueado |
| P-BLK-05 | Metadatos musicales automáticos (títulos, pistas, años) sin proveedor evaluado. El arte del álbum ya tiene búsqueda automática (2026-12-13). | Abierto |
| P-MUS-01 | Arte musical: Discogs y Fanart.tv solo se probaron sin clave o con una clave incorrecta (responden «clave incorrecta»); falta una prueba real con claves válidas. VGMdb, Spotify y Bandcamp no son integrables (ver Ajustes). Las fotos secundarias de Discogs no se clasifican solas: quedan para revisión manual. La resolución exacta de Cover Art Archive e iTunes no se conoce hasta descargar la imagen. MusicBrainz sufre saturaciones del servidor completo (503 con `X-RateLimit-Who: global`): la búsqueda reintenta unos 25 s por consulta y después lo deja descansar. | Observación |
| P-R0-03 | Contenido comunitario y monitorización de rendimiento: suspendidos (D-R0-01, D-R0-02). Reactivarlos exige decisión expresa. | Suspendido |

| P-VIN-01 | Búsqueda de vinilos (2026-12-18): no se ha probado contra los servicios reales (no hay token de Discogs ni clave de Brave en este equipo). Tampoco con la lista de álbumes pedida: Persona 5, Persona 3 Reload, NieR:Automata, Silent Hill 2, Minecraft Volume Alpha, DOOM, Undertale, Hollow Knight, Random Access Memories y Discovery. Falta la comparación real entre el sistema anterior y el nuevo: candidatos, discos bien identificados, aprovechables, falsos positivos, solicitudes, tiempos y memoria. El registro escribe una línea `Vinyl search:` por búsqueda con esas cifras. | Observación |
| P-VIN-02 | La detección de vinilos solo se ha medido con fotos sintéticas. Las fotos reales (reflejos fuertes, fondos recargados, discos muy tapados) pueden dar más «formato incierto» o falsos negativos; ajustar los pesos de `DiscDetector` con un conjunto real. Tampoco se comprobó que `site:` funcione en la API de Brave (los resultados se filtran por dominio de todas formas). SAM 2 no se incluye: solo existe el punto de extensión `IDiscSegmenter`. | Observación |

## Riesgos conocidos (sin acción pendiente)

- YouTube cambia a menudo: yt-dlp y Deno se actualizan desde la aplicación; los enlaces de audio caducan y se resuelven de nuevo; una búsqueda de álbumes tarda 10–20 s. La marca «oficial» de un álbum es una heurística.
- Los vídeos locales se referencian sin copiarse: si se mueven, se avisa y se pueden quitar.
- El streaming pide H.264; si no existe, VP9 o AV1 con más CPU.
