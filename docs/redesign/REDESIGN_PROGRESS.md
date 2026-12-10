# Progreso del rediseño

Registro de las fases R0–R18: tareas completadas, pendientes y evidencia. El historial de las fases originales sigue en [PROGRESS.md](../PROGRESS.md).

## R0 · Auditoría, respaldo y preparación (2026-12-08, Claude Code) · cerrada

Detalle, pruebas y criterios de finalización en [R0.md](R0.md).

| Tarea | Estado |
| --- | --- |
| Estado de Git revisado (árbol limpio, sin cambios ajenos) | Hecho |
| Punto de restauración: etiqueta `pre-redesign-r0` sobre `3818753` | Hecho |
| Respaldo de los datos reales del usuario fuera de Git (`backups/R0-pre-redesign-20261208`) | Hecho |
| Línea base de compilación y pruebas sobre el commit etiquetado | Hecho: compilación correcta, 223/223 .NET, regresión con mando correcta |
| Problema preexistente de foco detectado en la regresión (P-R0-04) | Documentado, programado para R2/R8 |
| Auditoría funcional y técnica, inventario de pantallas | Hecho: [REDESIGN_AUDIT.md](REDESIGN_AUDIT.md) |
| Suspensión del contenido comunitario (`LauncherFeatures.CommunityContent`) | Hecho y verificado en la regresión |
| Suspensión de la monitorización de rendimiento (`LauncherFeatures.PerformanceMonitor`) | Hecho y verificado en la regresión |
| Revisión de la separación entre presentación y funcionamiento | Hecho; refactorización programada por fases (sin cambios de arquitectura en R0) |
| Documentación de la etapa en `docs/redesign/` y actualización de AGENTS, CLAUDE, HANDOFF y guías de usuario | Hecho |
| Compilación, pruebas completas, portable y prueba de arranque | Hecho: 223/223 .NET, regresión correcta sin ventana y en escritorio, portable `build/portable-d036bd01`, arranque con copia de los datos reales |

Commits: `34ca83f` (código y regresión) y `942fccb` (documentación), más el registro de identificadores.

## R1 · Estructura visual general y navegación (2026-12-08, Claude Code) · cerrada y aprobada por el usuario

Detalle, pruebas y limitaciones en [R1.md](R1.md).

| Tarea | Estado |
| --- | --- |
| Carpeta persistente `user-data` para las compilaciones de desarrollo (`DataLocations`), con pruebas aisladas | Hecho y verificado (7 pruebas .NET, portable real) |
| Migración de los datos reales con respaldo (`backups/R1-pre-migration-20261208`) e integridad SQLite | Hecho: 25 juegos, 57 tablas iguales, originales conservados |
| Interfaces a ventana completa, sin recuadro gris ni márgenes | Hecho y verificado en la regresión |
| Barra superior compartida eliminada; sus funciones, en el menú universal y en los atajos | Hecho y verificado |
| Estilos independientes (`LauncherStyles`): Cuadrícula, Librero, XMB y Universal | Hecho (valores provisionales) |
| Atajos aprobados (A, X/I, Y/O, View/F3, Menu/F6, B) con símbolos por dispositivo y asignaciones personalizadas | Hecho y verificado con mando simulado |
| Buscador desde las tres interfaces, con regreso a la interfaz y la selección | Hecho y verificado |
| Indicaciones contextuales de controles | Hecho (presentación provisional) |
| Cambio de interfaz desde el menú universal sin cortar la música | Hecho y verificado |
| Capa común de ventanas (`WindowLayer`) y recuperación del foco; P-R0-04 corregido | Hecho y verificado |
| Resoluciones 720p–4K, ultrapanorámica, pantalla completa y sin bordes | Hecho; verificado con ventana real, las mayores que el monitor simuladas |
| Refactorización incremental de `ProfilesScreen` (Shell, WindowLayer, LauncherStyles) | Hecho; resto programado (R1.md, apartado 11) |
| Pruebas: `Test.ps1 -Desktop` | 230/230 .NET, motor, regresión sin ventana y en escritorio, Windows y WebView2 correctos |
| Portable `build/portable-68277225` y capturas `screenshots/R1` | Hecho |

Commits: `491084d` (user-data y migración), `797f167` (estructura, navegación, ventanas y foco), `4ac8542` (estilos, tarjeta del Librero y capturas), `461218e` (mensaje de protección) y `065c862` (documentación).

## R2 · Menú universal y ventanas flotantes (2026-12-08, Claude Code) · cerrada y aprobada por el usuario

Detalle, pruebas y limitaciones en [R2.md](R2.md).

| Tarea | Estado |
| --- | --- |
| Identidad universal inspirada en PS5 (`UniversalTheme`, iconos SVG propios, filas, indicador, fondo desenfocado) | Hecho y verificado en la regresión |
| Menú universal en un panel lateral derecho del 35 %, con 11 secciones y submenús en pila | Hecho y verificado con mando simulado y teclado |
| «Perfiles locales» eliminada y sus funciones reubicadas | Hecho y verificado (cada función se alcanza desde el menú en la regresión) |
| B, Círculo y Esc sin acción en el nivel principal | Hecho y verificado en las tres interfaces |
| Asistente, selector de perfiles y nuevo perfil separados | Hecho y verificado con datos aislados |
| Opciones del videojuego con encabezado y 10 acciones | Hecho y verificado |
| Ventana flotante, confirmación y aviso comunes, con animaciones | Hecho y verificado |
| F1 y F2 como atajos alternativos del menú | Hecho y verificado |
| Datos de la versión instalada en LocalAppData, con traslado seguro | Hecho y verificado con `InstallerTest.ps1` (instalación real por usuario, LOCALAPPDATA redirigido) |
| Restauración de respaldo intermitente (P-R0-06) | Corregida y verificada con una prueba .NET nueva |
| Pruebas | 234/234 .NET, regresión de 652 comprobaciones sin ventana y en ventana real, motor, Windows y WebView2 correctos |
| Capturas `screenshots/R2` (12, a 1920×1080) | Hecho |
| Portable `build/portable-621ba2f7` | Generada y verificada contra `user-data` sin escribir en ella |
| Documentación | Hecho |
| Ajustes tras la revisión (D-R2-10): fondo más suave, textos e iconos mayores, engranaje, solo la ventana activa resaltada, indicaciones del contexto activo, esquinas, Organizar para todos los juegos | Hecho y verificado con la regresión en ventana real (R2.md, apartado 15) |

## R3 · Rediseño de la Cuadrícula (2026-12-08, Claude Code) · aprobada por el usuario (dirección visual), cerrada

Detalle en [R3.md](R3.md).

| Tarea | Estado |
| --- | --- |
| Aprobación de R2 registrada (D-R2-11) y especificación de R3 documentada | Hecho |
| Respaldo previo de `user-data` (`backups/R3-pre-grid-20261208`, copia SQLite en caliente; integridad ok, esquema 34, 25 juegos) | Hecho |
| Investigación de referencias (iiSU, Cocoon) | Hecho (R3.md, apartado 3) |
| Superficie virtualizada, iconos dibujados, selección luminosa, presentación superior, fondos y píldoras | Hecho y verificado con la regresión y las capturas |
| Dos distribuciones, cinco tamaños, tres desplazamientos, cuatro fondos, formato de icono global y por juego | Hecho y verificado (regresión) |
| Carpetas (tres aspectos y tres aperturas), widgets de varias celdas, accesos a aplicaciones y música, edición con huecos | Hecho y verificado (regresión) |
| Indicadores (favorito, progreso, no instalado) | Hecho y verificado (regresión y captura r3-14) |
| Transición de ejecución con logotipo, sonidos propios, tráilers en tres modos | Verificado en el cierre (regresión, 691 comprobaciones); la prueba nueva encontró y corrigió una cortina de lanzamiento sin anclar |
| Migración 35 con conservación de los datos de la 34 | Hecho y verificado (.NET) |
| Corrección de «database is locked» con `busy_timeout` | Hecho y verificado (.NET, falla sin el cambio) |
| Rendimiento medido (`Benchmark.ps1`) | Hecho: 195–209 FPS navegando, p95 ≤ 9,1 ms con 500 y 5 000 juegos |
| 24 capturas reales (`GridGallery.ps1`) | Hecho: `screenshots/R3/` |
| `Test.ps1 -Desktop`, portable y documentación | Hecho (ver R3.md); portable `build/portable-3551ac9a` |

Commits: `39b2e59` (especificación), `b1dc8da` (Cuadrícula), `940cb83` (ajustes, SQLite y capturas) y el de la documentación y las capturas.

## R4 · Cajas, discos, cartuchos y manuales (2026-12-08, Claude Code) · aprobada por el usuario (2026-12-09)

Detalle en [R4.md](R4.md).

| Tarea | Estado |
| --- | --- |
| Aspecto por consola (`PhysicalLooks`), formatos PSP y Vita | Hecho y verificado (.NET y regresión) |
| Geometría nueva: cajas huecas, jewel, cartón, discos, UMD, cartuchos, manual, portada provisional | Hecho y verificado (regresión, exportación GLB, capturas) |
| Escena de inspección a pantalla completa, luz de estudio, suelo con reflejo y sombra, panel plegable, indicaciones | Hecho y verificado (regresión y capturas) |
| Cierre secuenciado, manual extraíble, giro del objeto extraído | Hecho y verificado (regresión) |
| Lector de manual a doble página con paso animado | Hecho y verificado (regresión y captura r4-20) |
| Librero con colores por consola | Hecho (sin captura: R4 no rediseña el Librero) |
| 20 capturas (`PhysicalGallery.ps1`) | Hecho: `screenshots/R4/` |
| `Test.ps1 -Desktop`, portable y documentación | Ver R4.md, apartado 10 |

Commits: `8910caf` (modelos, sesión anterior), `dcd85d8`, `f813d50`, `4d1caa3` y el de cierre.

## R4.1 · Fidelidad física de los modelos 3D (2026-12-08, Claude Code) · aprobada por el usuario con R4.2 (2026-12-09)

Detalle en [R4.1.md](R4.1.md): referencias reales, modelos (biseles, ejes, pozos, pinzas, soportes de tarjeta, hoja multidisco, bolsillos, UMD y cartuchos con su contorno, caja de cartón con bandeja), materiales y SSAO, interfaz de inspección, P-R4-01 a P-R4-03 cerrados. 66 capturas en `screenshots/R4.1/`. Regresión con mando ampliada (hoja multidisco).

## R4.2 · Reconstrucción por consola: PlayStation 1 (2026-12-09, Claude Code) · implementada, pendiente de la aprobación visual

Detalle en [R4.2-PS1.md](R4.2-PS1.md). Jewel PAL retirado (migración 36), long box de cartón con jewel dentro, disco universal, manuales universales, arte sin deformar y extracción universal. 38 capturas en `screenshots/R4.2-PS1/` (`PhysicalGallery.ps1 -Set ps1`).

- `Test.ps1 -Desktop` (Windows 11, 2026-12-09): 243/243 pruebas .NET; regresión con mando correcta sin ventana y en ventana real (con el aviso conocido 0xC0000409 al cerrar, P-R0-05); Windows y WebView2 correctos.
- `Package.ps1`: `build/portable-fd0e4ddf/ProjectLauncher.exe`.

## R4.2 · Resto de consolas (2026-12-09, Claude Code) · aprobada por el usuario; R4 cerrada (D-R4-CIERRE)

Detalle en [R4.2-formats.md](R4.2-formats.md). En PS1, la portada de la caja y el manual pasan a ser independientes (D-R4.2-06). Se retira la caja europea de DS (D-R4.2-07, migración 37). Todos los formatos se revisaron con la extracción universal; galería `PhysicalGallery.ps1 -Set formats` con 119 capturas en `screenshots/R4.2-formats/`.

- `Test.ps1 -Desktop` (Windows 11, 2026-12-09): 243/243 .NET; regresión con mando correcta sin ventana y en ventana real (con el aviso conocido 0xC0000409 al cerrar); Windows y WebView2 correctos.
- `Package.ps1`: `build/portable-751a23a3/ProjectLauncher.exe`.

## Planificación de R5 a R18 (2026-12-09, Claude Code) · hecha

R4 cerrada y aprobada por el usuario (D-R4-CIERRE). Las especificaciones de R5 a R18 se documentaron en `R5.md`–`R18.md`, con sus tareas, el contraste con las funciones existentes (REDESIGN_AUDIT), las dependencias, los criterios de aceptación y las aclaraciones (P-PLAN-01 a 07). El protocolo de avance está en REDESIGN_MASTER (sección 2 ter).

## R5 · Librero 3D y habitación (2026-12-09, Claude Code) · implementada, pendiente de la revisión del usuario

- **Hecho:** detalle por tarea en [R5.md](R5.md), sección 12. Decisiones D-R5-01 a D-R5-06; pendientes P-R5-01 a P-R5-04.
  - Habitación procedural (`ProfilesScreen.ShelfRoom.cs`) con cuatro presets.
  - Librero de nogal oscuro con placas de latón y logotipos.
  - Cámara en perspectiva siempre de frente, con tres zooms.
  - Caja flotante con el modelo R4 y una cartela junto a ella (nombre, plataforma, año, valoración y estado).
  - Juegos no instalados atenuados.
  - Fundido a negro al ejecutar.
  - Pósteres en la pared, pegatinas en la base y luz natural sin ciclo automático.
- **Datos:**
  - Migración 38: `shelf_decorations.place` y tabla `shelf_logos`.
  - Las preferencias anteriores se adaptan: `Clock` pasa a `Off`, y las superficies que seguían por defecto pasan al estudio.
- **Pruebas (Windows 11):**
  - `Test.ps1 -Desktop`: 245/245 .NET (dos pruebas nuevas del Librero). Regresión con mando correcta sin ventana y en ventana real, con comprobaciones nuevas (cámara en perspectiva, placas, caja flotante y luz sin ciclo). Windows y WebView2 correctos. Godot sigue cerrándose con 0xC0000409 después de terminar la prueba.
  - `Benchmark.ps1` en RX 6600 / Ryzen 7 5700X, 1680×1050. Navegar es pulsar la cruceta cada 3 fotogramas.

    | Juegos | Abrir | Reposo | Navegando | Antes de R5 (F12-06) |
    |---|---|---|---|---|
    | 500 | 759 ms | 450 FPS | 294 FPS · p95 8,6 ms · peor 108 ms | 604 ms · 951 FPS · navegando p95 6,5 ms, peor 129 ms |
    | 5000 | 940 ms | 513 FPS | 96 FPS · p95 25,9 ms · peor 285 ms | 1304 ms · 916 FPS · navegando p95 23,9 ms, peor 237 ms |

    - Se corrigieron dos causas medidas: la disponibilidad se leía del disco por cada caja y paso (ahora se guarda en caché por carga), y las placas se reconstruían en cada paso (ahora se crean una vez con la habitación y no proyectan sombra).
    - El reposo baja por la oclusión ambiental y la iluminación nueva, pero queda muy por encima de 60 FPS.
    - El peor fotograma sigue siendo el primer paso a un estante nuevo, por la decodificación síncrona de carátulas que ya existía antes de R5 (para R17).
- **Capturas** (5, en `screenshots/R5/`, con `scripts/PhysicalGallery.ps1 -Set shelf`; 168 juegos de prueba con el arte de Hades):
  1. Estudio con zoom normal.
  2. Estudio con zoom lejano.
  3. Estudio con zoom cercano.
  4. Salón de día.
  5. Sala nocturna.
- **Portable:** `build/portable-59af8024/ProjectLauncher.exe` (su prueba de mando es correcta).

## R6 · Interfaz XMB de PlayStation 3 (2026-12-09, Claude Code) · implementada, pendiente de la revisión del usuario

- **Hecho:** detalle por tarea en [R6.md](R6.md), sección 12. Decisiones D-R6-01 a D-R6-06; pendientes P-R6-01 a P-R6-05. Licencias en [LICENSING.md](LICENSING.md).
  - Barra y columna con la selección fija, deslizamiento suave y halo; sin botones ni paneles visibles.
  - Logotipos originales de 35 plataformas, descargados de Wikimedia Commons a petición y mostrados en blanco (`PlatformLogos.cs`, `XmbKit.WhiteLogo`). Se comparten con las placas del Librero.
  - Ondas de seda con el color del mes (`XmbKit.WavesShader`, `XmbThemes`) y cuatro temas con brillo.
  - Tipografía M PLUS 1p (OFL) incrustada.
  - Reloj arriba a la derecha, icono de descarga y presentación a los 3 s (fondo, logotipo, caja girando, datos y música).
  - Menú lateral de PS3 con Triángulo (`ProfilesScreen.XmbOptions.cs`).
  - Sonidos de la XMB: los originales que importe el usuario o tonos propios (`XmbSounds`, `XmbSoundFiles`).
  - Animación de lanzamiento que no retrasa el juego.
- **Datos:** sin migración. `xmb_preferences` guarda los campos nuevos (tema, brillo, sonidos y volumen) en su JSON. Si un perfil tenía colores propios, pasa a «Personalizado».
- **Corregido durante la fase:**
  - La galería no reconocía el modo `xmb`.
  - Commons sirve ahora las miniaturas desde `thumb.wikimedia.org` y se acepta ese servidor (prueba nueva).
  - Los destellos de las ondas se veían como cuadrados.
  - El logotipo relleno de Windows salía vacío (comprobación nueva en la regresión).
- **Pruebas (Windows 11, RX 6600):**
  - `Test.ps1 -Desktop`: 248/248 .NET, con tres pruebas nuevas de la XMB: temas, logotipos y sonidos.
  - Regresión con mando correcta sin ventana y en ventana real. `CheckXmbR6` comprueba:
    - el reloj;
    - que no haya paneles;
    - la selección fija;
    - los sonidos;
    - el icono de descarga;
    - el lanzamiento;
    - los temas;
    - la importación de sonidos;
    - los logotipos;
    - el menú lateral.
  - Windows y WebView2 correctos. Godot sigue cerrándose con 0xC0000409 tras terminar la prueba (fallo conocido).
- **Capturas** (5, en `screenshots/R6/`, con `scripts/PhysicalGallery.ps1 -Set xmb`; logotipos reales descargados de Commons, 7 de 7):
  1. Barra y columna (tema del mes).
  2. Presentación.
  3. Menú lateral.
  4. Tema oscuro.
  5. Lanzamiento (tema clásico).

  Hizo falta repetir la galería: la primera pasada generó por error el conjunto antiguo de R4.1, que se borró, y la segunda tenía los logotipos vacíos. Las capturas que quedan son las cinco definitivas.
- **Portable:** `build/portable-1bd26a3d/ProjectLauncher.exe` (motor, arranque y prueba de mando correctos).

## R7 · Administrador de recursos gráficos y variantes físicas (2026-12-10, Claude Code) · implementada, pendiente de la revisión del usuario

- **Hecho:** detalle por tarea y evaluación de proveedores en [R7.md](R7.md), sección 12. Decisiones D-R7-01 a D-R7-05; pendientes P-R7-01 a P-R7-05.
  - Administrador de recursos (`ProfilesScreen.ResourceManager.cs`) desde «Imágenes y modelo 3D» en las opciones del juego, en las tres interfaces: pestañas según el formato físico, cuadrícula de resultados, vista ampliada con comparación, confirmación, archivos locales, banda sonora y «Formato y estante».
  - Proveedores con interfaz común (`ArtworkProviders.cs`): Commons, MusicBrainz/Cover Art Archive, SteamGridDB y Discogs; orden, activación y claves opcionales cifradas (DPAPI).
  - Etiqueta propia por disco, visible en el modelo 3D (cierra P-R4.2-01).
  - Estante de presentación: un juego de PC puede vivir en el estante de otra consola y seguir ejecutándose como juego de PC.
  - Modelo GLB propio por formato desde el administrador.
- **Datos:** migración 39 (`artwork_providers`, `game_display_platforms`). Las etiquetas de disco existentes pasan a ser la del disco 1 sin migrar datos. Las claves viven en `credentials/providers.dat`, fuera de la base de datos y de las copias.
- **Corregido durante la fase:**
  - Al elegir una pestaña sin señal, el grupo de botones no soltaba las demás y se veían varias activas.
  - Al reconstruir las pestañas, Godot renombraba las nuevas porque las viejas seguían en el árbol.
  - Importar en el disco 2 la misma imagen del disco 1 borraba la del disco 1.
- **Pruebas (Windows 11, D-PLAN-03: solo las de la fase):**
  - `Test.ps1 -Filter` (ResourceManagerTests, PhysicalFormatTests, Shelf, XmbTests): 29/29, con la regresión con mando sin ventana completa. `CheckResourceManagerR7` comprueba:
    - que se abre desde Cuadrícula, Librero y XMB;
    - las pestañas de un jewel multidisco y su paso con LB/RB y AvPág;
    - la proporción de la portada;
    - la búsqueda, la vista ampliada con comparación y el uso de un resultado en el disco 2;
    - el archivo local y la confirmación antes de sustituir (con Cancelar seleccionado);
    - que portada y manual siguen separados;
    - el orden de los proveedores y sus claves ocultas;
    - el cambio de estante sin cambiar la plataforma;
    - la etiqueta propia de cada disco en el modelo 3D.
  - Batería .NET completa una vez sin mando, por la migración 39: 255/255.
  - `scripts/ProvidersLive.ps1` contra los servicios reales: 5/5 (MusicBrainz/CAA busca y descarga, Commons busca, SteamGridDB y Discogs responden 401 sin clave, ScreenScraper 403).
  - No se ejecutó `-Desktop`: la fase no toca la ventana, Windows ni WebView2.
- **Capturas** (5, en `screenshots/R7/`, con `scripts/PhysicalGallery.ps1 -Set resources`; las búsquedas responden con el arte de prueba, sin red):
  1. Resultados de búsqueda.
  2. Vista ampliada con comparación.
  3. Pestaña «Disco 2».
  4. Formato y estante.
  5. Proveedores.
- **Portable:** `build/portable-eb92a541/ProjectLauncher.exe`.

### R7 · Revisión del usuario (2026-12-10, Claude Code) · implementada, pendiente de su validación

- **Pedido:** aspecto de su imagen de referencia, pantalla completa, LaunchBox y The Cover Project, búsqueda web automática, claves fuera del administrador.
- **Hecho** (detalle en [R7.md](R7.md), «Revisión del usuario»):
  - administrador a pantalla completa con migas, pestañas con miniatura, bloqueo, «En tu estante» con procedencia y vecinos, versiones con insignias, región, tipo, proveedor y calidad, filtros y búsqueda automática;
  - pestaña Conjuntos (edición completa de LaunchBox);
  - LaunchBox con su base descargada e indexada en el equipo (`LaunchBoxArtwork.cs`, D-R7-06);
  - Bing Imágenes como búsqueda web por excepción del usuario (D-R7-07); Google bloqueado; The Cover Project descartado por el usuario;
  - migración 40: bloqueo por juego y procedencia (D-R7-08);
  - proveedores y claves en Menú universal › Ajustes › Recursos gráficos › Proveedores de imágenes, con la descarga de LaunchBox.
- **Corregido durante la revisión:**
  - Godot cerraba la ventana con Atrás antes de que saliera de la vista ampliada: la ventana a pantalla completa deja de ser «popup» para Godot y la cierra el Atrás universal.
  - La lectura del XML de LaunchBox se saltaba el elemento siguiente tras uno desconocido.
  - Maquetación: la página entera se desplazaba, el contador se partía letra a letra, la insignia se deformaba dentro del marco y las imágenes desbordaban sus tarjetas.
- **Pruebas (D-PLAN-03):**
  - `Test.ps1 -Filter` (ResourceManagerTests, PhysicalFormatTests, Shelf, XmbTests): 32/32, con la regresión con mando sin ventana completa.
  - Batería .NET completa una vez sin mando (migración 40): 258/258.
  - `ProvidersLive.ps1`: 7/7 (LaunchBox real: descarga, índice y búsqueda; Bing real). En un intento anterior MusicBrainz falló una vez de forma transitoria (límite de consultas mientras se hacían otras pruebas) y pasó al repetirlo.
  - No se ejecutó `-Desktop`.
- **Capturas** (5, `screenshots/R7/`, arte de prueba, sin red): versiones de la portada, vista ampliada, conjuntos, disco 2, proveedores.
- **Portable:** `build/portable-e2105f01/ProjectLauncher.exe`.

### R8 · Biblioteca musical de la Cuadrícula (2026-12-10, Claude Code) · implementada, pendiente de la revisión del usuario

- **Hecho** (detalle en [R8.md](R8.md), sección 12):
  - biblioteca con estilo propio (D-R8-01): Álbumes, Bandas sonoras, Playlists, Favoritos, Buscar y Estadísticas, con portadas cuadradas y vista de álbum;
  - barra inferior y reproductor a pantalla completa con los colores de la portada (D-R8-05);
  - playlists automáticas «Canciones favoritas» y «Descargadas»; imagen propia o mosaico generado;
  - marcas sin conexión por canción y por álbum; quitar descarga (D-R8-03);
  - aviso de cambio de canción, versión mínima (D-R8-04);
  - menú universal: reproductor completo y buscar música;
  - migración 41 (D-R8-02).
- **Corregido durante la fase:** la pista de las barras de progreso y volumen no se veía sobre el fondo oscuro, y las indicaciones de botones tapaban el volumen y el tiempo de la barra inferior; la verificación real de YouTube buscaba el menú rápido fuera de la capa de ventanas.
- **Pruebas (D-PLAN-03):** `Test.ps1 -Filter` (Music, YouTubeMusic, Metadata, SettingsAndBackup) correctas, con la regresión con mando sin ventana completa; `YouTubeLive.ps1`: música correcta, falla una comprobación de vídeo de la XMB ajena a R8 (P-R8-01). Sin batería completa ni `-Desktop`, por indicación del usuario.
- **Capturas** (5, `screenshots/R8/`): álbumes, vista de álbum, playlists, reproductor completo, aviso sobre la Cuadrícula.
- **Portable:** `build/portable-63bda531/ProjectLauncher.exe`.

### R9 · Vinilos, mobiliario musical y tornamesa (2026-12-10, Claude Code) · implementada, pendiente de la revisión del usuario

- **Hecho** (detalle en [R9.md](R9.md), sección 12):
  - tres tornamesas (clásica, DJ, retro) con aguja (D-R9-01);
  - la funda elegida sale entera y flota;
  - la música empieza sin esperar a la animación y la vista sube a la tornamesa (D-R9-02);
  - cambio de canción inmediato y cambio de álbum animado;
  - panel con la lista de canciones;
  - vinilo con los colores de la portada (D-R9-03);
  - vistas preestablecidas en la inspección.
- **Corregido durante la fase:** la prueba con mando superaba el límite de 6000 iteraciones y Godot cerraba antes de terminarla (D-R9-04).
- **Pruebas (D-PLAN-03):** `Test.ps1 -Filter` (MusicTests, ShelfTests) 55/55, con la regresión con mando sin ventana completa, incluida la prueba de latencia. Sin batería completa ni `-Desktop`.
- **Capturas** (5, `screenshots/R9/`): mueble, tornamesa clásica, DJ, retro, vista «disco».
- **Portable:** `build/portable-cfa37d60/ProjectLauncher.exe`.

### R10 · Música y visualizadores de la XMB (2026-12-10, Claude Code) · implementada, pendiente de la revisión del usuario

- **Hecho** (detalle en [R10.md](R10.md), sección 12):
  - una sola categoría «Música» con las carpetas Bandas sonoras, Álbumes y Playlists (D-R10-01);
  - Playlists con «Canciones favoritas» y «Descargadas» primero;
  - reproductor de PS3 sobre el visualizador, sin paneles, al elegir canción, a petición o tras inactividad (D-R10-03);
  - visualizadores nuevos Remolino y Magnetosfera, ocho en total, exclusivos de la XMB (D-R10-02).
- **Corregido durante la fase:** Atrás devolvía el menú pero dejaba el reproductor encima; el tiempo y el nombre del visualizador no se veían (etiquetas sin ancho); la Magnetosfera saturaba la pantalla de blanco.
- **Pruebas (D-PLAN-03):** `Test.ps1 -Filter "FullyQualifiedName~MusicTests"` 47/47, con la regresión con mando sin ventana completa. Una ejecución con un parámetro inexistente lanzó por error la batería .NET completa (262/262, P-R10-03). Sin `-Desktop`.
- **Capturas** (5, `screenshots/R10/`): carpetas de Música, bandas sonoras, reproductor con Ondas, Magnetosfera, Remolino.
- **Portable:** `build/portable-5afb20bc/ProjectLauncher.exe`.

### R11 · Televisor y tráilers (2026-12-10, Claude Code) · implementada, pendiente de la revisión del usuario

- **Hecho** (detalle en [R11.md](R11.md), sección 12):
  - cinco televisores, el CRT panorámico por defecto (D-R11-01), sobre un mueble bajo de madera personalizable;
  - encendido y apagado según el tipo y efectos configurables;
  - cámara lenta al televisor y panel a su lado, con controles que se ocultan (D-R11-04);
  - tráiler como fondo de la XMB (D-R11-03);
  - al terminar se queda en el reproductor (D-R11-02);
  - selector con miniaturas y aviso de descarga.
- **Corregido durante la fase:** P-R8-01 (`YouTubeLive.ps1` falla en el tráiler de la XMB); el panel junto al televisor no cabía en ventanas pequeñas (los controles ahora pasan a dos líneas).
- **Pruebas (D-PLAN-03):** `Test.ps1 -Filter` (VideoTests, ShelfTests) 44/44, con la regresión con mando sin ventana completa; `YouTubeLive.ps1` con el tráiler real de *Sintel* (CC BY), todo correcto. Sin batería completa ni `-Desktop`.
- **Capturas** (5, `screenshots/R11/`): CRT panorámico, encendido, OLED, Cuadrícula, XMB.
- **Portable:** `build/portable-e13dcfac/ProjectLauncher.exe`.

### R12 · Configuración y opciones (2026-12-10, Claude Code) · implementada, pendiente de la revisión del usuario

- **Hecho** (detalle e inventario en [R12.md](R12.md), sección 12):
  - pantalla de Ajustes a pantalla completa con once categorías, valores y descripciones (D-R12-01);
  - valores simples que cambian en el sitio (D-R12-02);
  - pantallas y ventanas que vuelven a su opción; F1 abre Ajustes;
  - ajustes rápidos con rendimiento gráfico y energía (D-R12-04);
  - Apariencia y Recursos desactivados como ventanas universales (P-R2-02 resuelto);
  - nada comunitario en Ajustes.
- **Sin hacer en la fase:** ventanas internas de la Cuadrícula (P-R3-05, pasa a R18), dos selectores de archivos de Godot (P-R12-01), contenido interno de las pantallas de controles, emuladores, almacenamiento, respaldo y acerca de (P-R12-02).
- **Corregido durante la fase:** el nombre «Almacenamiento y descargas» se cortaba en la columna de categorías; la ventana de rendimiento gráfico no mostraba la selección.
- **Pruebas (D-PLAN-03):** `Test.ps1 -Filter` (ProfileStoreTests, SettingsAndBackupTests) 14/14, con la regresión con mando sin ventana completa, incluida la nueva `CheckSettingsR12`. Sin batería completa ni `-Desktop`.
- **Capturas** (5, `screenshots/R12/`). **Portable:** `build/portable-aa60d340/ProjectLauncher.exe`.

### R13 · Buscador, teclado virtual y gestión de biblioteca (2026-12-10, Claude Code) · implementada, pendiente de la revisión del usuario

- **Hecho** (detalle en [R13.md](R13.md), sección 12):
  - buscador global en ventana sobre la interfaz con secciones de juegos, música y aplicaciones (D-R13-01);
  - teclado estilo PS5 para todos los campos, con mando, teclado físico y ratón (D-R13-02);
  - biblioteca a pantalla completa en lista o cuadrícula con filtros de origen, plataforma, colección, favoritos y estado, e instalación;
  - ficha a pantalla completa con la caja 3D y pestañas (D-R13-03);
  - iconos originales de las aplicaciones externas (D-R13-04).
- **Sin hacer en la fase:** explorador de archivos propio (P-R13-01), estilo de las pantallas de lote, importación y título (P-R13-02).
- **Corregido durante la fase:** la XMB y el Librero no abrían la categoría del juego pedido sin categoría; la ventana del teclado quedaba con un píxel de alto al desactivar su desplazamiento; la caja 3D de la ficha salía cortada en el panel estrecho.
- **Pruebas (D-PLAN-03):** `Test.ps1 -Filter` (LibraryBrowsingTests, LibraryStoreTests, WindowsIntegrationTests) 33/33, con la regresión con mando sin ventana completa y la nueva `CheckGlobalSearchR13`. Sin batería completa ni `-Desktop`.
- **Capturas** (5, `screenshots/R13/`). **Portable:** `build/portable-1469c04b/ProjectLauncher.exe`.

### R14 · Descargas, almacenamiento y estadísticas (2026-12-10, Claude Code) · implementada, pendiente de la revisión del usuario

- **Hecho** (detalle en [R14.md](R14.md), sección 12):
  - descargas a pantalla completa en tarjetas por estado, con progreso, velocidad y tiempo restante medidos (D-R14-01), descargar ahora, reintentar, cancelar y quitar completadas; YouTube incluido (D-R14-02);
  - almacenamiento con barra apilada por tipo de contenido, recursos que más ocupan y las acciones existentes;
  - estadísticas de juegos y de música por separado con gráficas propias (D-R14-03) y solo datos registrados (D-R14-04).
- **Sin hacer en la fase:** historial de descargas entre sesiones (P-R14-01), música por mes (P-R14-02), selectores de archivos (P-R14-03).
- **Corregido durante la fase:** los bytes recibidos de una descarga en curso se quedaban en 0 mientras seguían en el búfer del archivo.
- **Pruebas (D-PLAN-03):** `Test.ps1 -Filter` (DownloadsStorageStatisticsTests, ResourceDownloadTests, MusicTests) 60/60 con la regresión con mando sin ventana completa y la nueva `CheckDownloadsStorageR14`; descarga real con cancelación y reintento (`ProvidersLive.ps1 -Filter ResourceQueueLiveTests`) 1/1. Sin batería completa ni `-Desktop`.
- **Capturas** (5, `screenshots/R14/`). **Portable:** `build/portable-40fc6628/ProjectLauncher.exe`.

### R15 · Perfiles, asistente y tutoriales (2026-12-10, Claude Code) · implementada, pendiente de la revisión del usuario

- **Hecho** (detalle en [R15.md](R15.md), sección 12):
  - selector inspirado en PlayStation con avatares grandes circulares, mostrado en cada inicio;
  - avatares: 12 propios, inicial o imagen del usuario recortada, guardados en la base y en los respaldos (D-R15-01);
  - asistente a pantalla completa en cuatro pasos con barra de progreso, tarjetas grandes de interfaces, restauración de respaldos y repetible (D-R15-02);
  - tutoriales interactivos por interfaz sobre la interfaz real, con indicaciones del dispositivo en uso, repetibles desde Ajustes (D-R15-03).
- **Sin hacer en la fase:** explorador de archivos para la imagen del avatar (P-R15-01), resaltado del objeto 3D en Librero y XMB (P-R15-02).
- **Corregido durante la fase:** el dibujo de la Cuadrícula en la tarjeta se salía de su recuadro; el resaltado del tutorial rodeaba toda la fila en lugar del juego seleccionado.
- **Pruebas (D-PLAN-03):** `Test.ps1 -Filter` (ProfileStoreTests, SettingsAndBackupTests) 15/15 con la regresión con mando sin ventana completa (asistente, avatar, tutoriales con teclado y mando, omisión, repetición desde Ajustes, restauración de respaldo). Sin batería completa ni `-Desktop`.
- **Capturas** (5, `screenshots/R15/`). **Portable:** `build/portable-d87d62f5/ProjectLauncher.exe`.

### R16 · Animaciones, sonidos y notificaciones (2026-12-10, Claude Code) · implementada, pendiente de la revisión del usuario

- **Hecho** (detalle en [R16.md](R16.md), sección 12):
  - arranque con el logotipo sobre negro sin esperas, cierre con fundido a negro, fundido cruzado entre juegos y música y animaciones aceleradas en la navegación rápida;
  - sonidos por interfaz (el menú y las ventanas con los de la interfaz activa), error discreto, juegos de sonidos diseñado, suave y personalizado;
  - música ambiental propia por interfaz con prioridad entre fuentes (D-R16-01) y volumen por categoría (D-R16-02);
  - notificaciones en tarjetas de 5 s, hasta tres, sin historial y ninguna durante el juego (D-R16-04); estados vacíos por interfaz.
- **Sin hacer en la fase:** comprobación en ventana real del sonido y los fundidos (P-R16-01), encuadre del Librero vacío (P-R16-02).
- **Corregido durante la fase:** el menú universal recordaba la fila tocada por la comprobación nueva (se reordenó la regresión); dos opciones nuevas de Ajustes no tenían descripción.
- **Pruebas (D-PLAN-03):** `Test.ps1 -Filter` (AudioAndNotificationTests, SettingsAndBackupTests) 11/11 con la regresión con mando sin ventana completa y la nueva `CheckAudioR16`. Sin batería completa ni `-Desktop`.
- **Capturas** (5, `screenshots/R16/`). **Portable:** `build/portable-183d913d/ProjectLauncher.exe`.

### R17 · Calidad gráfica y optimización (2026-12-10, Claude Code) · implementada, pendiente de la revisión del usuario

- **Hecho** (detalle y mediciones en [R17.md](R17.md), sección 12):
  - perfiles gráficos bajo, medio, alto y ultra con opciones individuales, del equipo y aplicados al momento (D-R17-01); «alto» por defecto; sin HDR, FSR, TAA, resolución dinámica ni bloom;
  - carátulas del Librero en segundo plano con mipmaps y lomos a su tamaño visible (D-R17-02); caché de imágenes con tamaño máximo configurable;
  - `Benchmark.ps1 -Quality` y 100 cambios de interfaz para detectar fugas.
- **Medido (5000 juegos, «alto»):** el Librero abre en 631–806 ms (antes 1047–1066) y navega a 96–97 FPS (antes 93–94); la memoria de vídeo y la estática quedan estables tras 100 cambios de interfaz.
- **Corregido durante la fase:** una variante de shader transparente bloqueaba 1,4 s la primera apertura; las texturas nuevas retenían memoria de vídeo hasta pasar el recolector de basura (hasta 994 MB en el Librero); fijar los atlas de sombras reservaba 40–70 MB sin usarse (D-R17-03).
- **Sin hacer en la fase:** P-R17-01 a P-R17-04.
- **Pruebas (D-PLAN-03):** `Test.ps1 -Filter` (GraphicsSettingsTests, SettingsAndBackupTests) 11/11 con la regresión con mando sin ventana completa y la nueva `CheckGraphicsR17`; `Benchmark.ps1` real. Sin batería completa ni `-Desktop`.
- **Capturas** (5, `screenshots/R17/`). **Portable:** `build/portable-4efb3dac/ProjectLauncher.exe`.

### R18 · Pruebas finales y correcciones visuales (2026-12-10, Claude Code) · implementada, pendiente de la revisión del usuario

- **Hecho** (detalle en [R18.md](R18.md), sección 12):
  - explorador de archivos propio con mando, teclado y ratón en lugar de los selectores de Godot (respaldos, biblioteca, avatar); Atrás sube un nivel; guardar confirma antes de reemplazar (D-R18-01);
  - Librero vacío con la habitación entera; ruta larga legible; cero avisos del compilador;
  - revisión visual por elemento, tabla de la auditoría R0 fila por fila (47 filas, ninguna perdida), clasificación de pruebas con la lista de comprobación física del usuario y relación final de pendientes (P-R18-01 a P-R18-07);
  - investigación de 0xC0000409: el mismo fallo de `amdxx64.dll` aparece en el proceso de pruebas .NET sin Godot; arranques reales limpios con Vulkan y D3D12; LibVLC descartado por experimento.
- **Corregido durante la fase:** Atrás cerraba el explorador en lugar de subir de carpeta; la regresión de R15 contaba el botón nuevo como avatar.
- **Pruebas (D-PLAN-03):** `Test.ps1 -Filter` (FileBrowsingTests, MetadataTests, SettingsAndBackupTests, ProfileStoreTests) 33/33 con la regresión con mando sin ventana completa y `CheckFileBrowserR18`; VideoTests 36/36, ResourceStoreTests 13/13 y MusicTests 47/47 sin mando; 6 arranques reales con ventana. **Sin** `-Desktop`, batería completa, `InstallerTest.ps1`, `YouTubeLive.ps1` ni `Benchmark.ps1` (P-R18-02).
- **Capturas** (5, `screenshots/R18/`). **Portable:** `build/portable-391b7270/ProjectLauncher.exe`.
