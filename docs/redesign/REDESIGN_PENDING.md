# Pendientes del rediseño

Problemas, bloqueos, dependencias y decisiones pendientes de la etapa de rediseño. Los pendientes de las fases originales siguen en [TECHNICAL_PENDING.md](../TECHNICAL_PENDING.md); aquí solo se repiten los que afectan al rediseño.

## Decisiones que necesitan al usuario

| ID | Decisión | Contexto | Bloquea |
| --- | --- | --- | --- |
| ~~P-R3-01~~ | ~~Revisión de R3 y autorización de R4~~ | El usuario aprobó la dirección visual de R3 y autorizó R4 el 2026-12-08 (D-R3-06) | — |
| P-R1-02 | Copias antiguas de los datos en `build/portable-90c015fc/data` y `build/portable-d036bd01/data` | El usuario decidió conservarlas por ahora (D-R2-09). No se limpia `build/` en general. | Limpieza de `build/` |
| P-R0-03 | Contenido comunitario y monitorización de rendimiento | Suspendidos (D-R0-01, D-R0-02). Reactivarlos requiere una decisión expresa. | — |

## Problemas abiertos

| ID | Problema | Evidencia | Estado |
| --- | --- | --- | --- |
| P-R0-01 | Especificaciones de R1 | Resuelto el 2026-12-08: el usuario las entregó | Cerrado |
| P-R0-02 | Dónde viven los datos reales | Resuelto en R1: carpeta persistente `user-data` del repositorio (D-R1-01) | Cerrado |
| P-R0-04 | Al cerrar la cola de música («MusicQueue») y la inspección de vinilo («VinylView») el foco intenta volver a un contenedor no enfocable y Godot avisa «This control can't grab focus». Con mando, el foco no vuelve al botón que abrió la ventana. | Preexistente (fase 8): aparece igual en `pre-redesign-r0`. `ShowMusicQueue(row)` en `ProfilesScreen.Music.cs` y `Close` en `ProfilesScreen.Vinyl.cs`. No hace fallar las pruebas si `Test.ps1` se ejecuta sin redirigir su salida dentro de PowerShell (ver R0.md, «Lección»). | **Corregido en R1** con la recuperación común del foco (`WindowLayer`); la regresión lo comprueba sin avisos |
| P-R0-05 | Godot termina con 0xC0000409 en `amdxx64.dll` al cerrar, después de pasar las pruebas | Preexistente desde el 2026-12-07 (TECHNICAL_PENDING). `Test.ps1` y `Package.ps1` lo advierten. | Abierto, externo (controlador AMD) |
| P-R0-06 | Restauración de respaldo intermitente en el portable | Reproducido en R2 en ventana real: «database is locked» cuando otra conexión leía durante la restauración | **Corregido en R2**: `LauncherBackups.CopyWhenFree` reintenta; prueba .NET `RestoreWaitsForAReadInProgressInsteadOfFailing` |

| P-R1-03 | Sin prueba con un mando físico de las asignaciones nuevas, ni con monitores reales de 1440p, 4K o ultrapanorámicos | La regresión inyecta eventos y simula esos tamaños con ventanas mayores que el monitor de 1920×1080 | Pendiente de comprobación del usuario |
| P-R1-04 | El escalado solo afecta al texto; las piezas con tamaño fijo en píxeles (casillas de la Cuadrícula, tarjeta del Librero, filas de la XMB) no crecen en 4K | Estirado de Godot desactivado; `UiScaleFor` escala el tema. **Cuadrícula resuelta en R3**: iconos, píldoras y presentación escalan con la altura de la ventana. | R5, R6 y R17 |
| P-R1-05 | Encuadre de la cámara del Librero en 16:9 a pantalla completa: el mueble queda desplazado a la derecha | Captura `screenshots/R1/r1-shelf.png` | R5 |
| ~~P-R2-02~~ | ~~El aviso de apariencia y el de recursos desactivados siguen siendo diálogos de Godot~~ | Resuelto en R12: ventanas universales pequeñas y centradas | — |
| P-R2-03 | El selector de perfiles y el asistente son provisionales; el selector solo muestra la inicial del nombre como avatar | Especificación de R2, secciones 8 y 23 | Resuelto en R15 |
| P-R2-04 | Las pantallas completas abiertas desde el menú (biblioteca, emuladores, controles, almacenamiento, música…) conservan su contenido interno anterior; solo su regreso se integró | Especificación de R2, sección 11 | R8, R12, R13, R14 |
| P-R2-05 | El menú universal y las ventanas no se probaron con un mando físico ni en monitores reales mayores de 1080p | La regresión simula las pulsaciones y redimensiona la ventana | Comprobación del usuario |
| P-R4-01 | ~~Coste de la sonda de reflejos sin medir~~ **Cerrado en R4.1:** diferencia dentro del ruido (5,47 frente a 5,32 ms de GPU) | R4.1.md, apartado 5 | — |
| P-R4-02 | ~~El Librero no conoce la región~~ **Cerrado en R4.1:** `PhysicalAssignment.Region` | R4.1.md, apartado 5 | — |
| P-R4-03 | ~~Discos superpuestos en el multidisco~~ **Cerrado en R4.1:** hoja abatible | Capturas r41-04 a r41-06 | — |
| P-R4.1-01 | Posición de los soportes de Switch, Vita, 3DS y PSP, colores de Vita y Xbox One e interior de la GameCube japonesa y de la big box, aproximados (sin fotografía real examinada) | R4.1.md, apartado 3 | Afinar si el usuario aporta referencias |
| P-R4-04 | Inspección y lector de manual sin probar con un mando físico | La regresión inyecta eventos | Comprobación del usuario |
| P-R2-06 | La prueba base en ventana real de R2 (código de R1) se quedó 28 minutos sin avanzar, justo antes de cargar LibVLC | Ocurrió una sola vez. En esa ejecución se detectaron 4 mandos en lugar del simulado. Siete ejecuciones posteriores en ventana real, sin bloqueo. Causa sin identificar. | Abierto, en observación; `Test.ps1` lo corta a los 30 minutos con un error claro |
| P-R3-02 | La Cuadrícula no se ha probado con un mando físico, en un televisor ni en monitores reales mayores de 1080p | La regresión inyecta eventos y simula tamaños; las capturas son de una ventana de 1920×1080 | Comprobación del usuario |
| P-R3-03 | Con pocos juegos, el desplazamiento horizontal en la cuadrícula completa deja columnas vacías a la derecha (los elementos van por columnas, D-R3-05) | Captura `r3-02` | Abierto, se puede ajustar tras la revisión del usuario |
| P-R3-04 | Meter un juego en una carpeta dentro del diseño libre deja su celda vacía (no se compacta, según §9) | Visto al preparar las capturas | Comportamiento esperado; revisar con el usuario si prefiere cerrar el hueco |
| P-R3-05 | Las ventanas internas de la Cuadrícula (Personalizar Cuadrícula, icono por juego, editor de carpetas y de widgets) usan los formularios universales de R2, no un diseño propio | Especificación §15: no rediseñar pantallas internas. R12 no las rediseñó: se priorizó la pantalla de Ajustes | R18 |
| ~~P-R3-06~~ | ~~Transición de ejecución, sonidos y tráilers de la Cuadrícula sin prueba específica~~ | Resuelto al cerrar R3: la regresión los comprueba (modos presentación, ventana y pantalla completa; cortina; sonidos y su interruptor) | — |
| P-R3-07 | Detalles menores de la Cuadrícula para el pulido final (R18): columnas vacías en horizontal con pocos juegos (P-R3-03), hueco al archivar en carpeta (P-R3-04), recorte del título en «Imagen completa» sin icono cuadrado, reproductor embebido algo más alto que la presentación en ventanas muy pequeñas, ventanas internas con formularios universales (P-R3-05) | Anotados al aprobar R3 | R18 (y R12 para las ventanas) |
| P-R1-06 | El botón guía puede quedar reservado por Windows (Game Bar) | Comportamiento del sistema; Menu y F6 son el acceso principal | Informativo |

## Dependencias externas que siguen bloqueadas

- Credenciales o claves (no se piden hasta que el usuario lo indique): RetroAchievements, IGDB, ScreenScraper, TheGamesDB, RAWG, MobyGames, SteamGridDB, catálogos poseídos de Steam y Epic.
- Instalaciones de prueba de GOG, Xbox, Ubisoft, EA, Battle.net, Amazon e itch.io.
- Publicación: licencia, firma, canal de actualizaciones, revisión legal de YouTube y de los plugins GPL de LibVLC.

## Validaciones que siguen pendientes

- Revisión visual del usuario: XMB, TV, vinilos y tornamesa, visualizadores (el rediseño las sustituyó en R6, R9, R10 y R11). Falta que el usuario valide R6, R9, R10 y R11 con las capturas o el portable.
- Windows 10 y Windows 10 1809 (PDF), otras GPU y gráficos integrados, unidad exFAT, volumen por aplicación en Windows estable, Narrador o NVDA con una persona, pregunta interactiva al desinstalar.
- Emuladores reales instalados; instalación de un juego no instalado (URI de Epic).
- Interfaz de bandas sonoras pulsada contra YouTube real.

## Trabajo técnico programado para fases posteriores

Detalle en [REDESIGN_AUDIT.md](REDESIGN_AUDIT.md), «Refactorización necesaria y su programación», y en [REDESIGN_ROADMAP.md](REDESIGN_ROADMAP.md).

- ~~R1: raíz a pantalla completa, navegación común sin barra superior, base de temas.~~ Hecho (R1.md).
- ~~R2: trasladar `ShowUniversalMenu` y `CreatePreferencesDialog` a componentes universales sobre `WindowLayer` y `UniversalTheme`.~~ Hecho (R2.md).
- R8: el navegador de música usa `BeginInterface` sin tipo de interfaz.
- ~~R2: componentes universales (ventana flotante, confirmación, lista).~~ Hecho (R2.md). El teclado virtual queda para R13.
- R3, R5, R6: extracción de cada interfaz a su propio nodo o clase.
- R13: buscador global.
- R16: notificaciones y sonidos por interfaz.
- R17: carátulas asíncronas del Librero, apertura con 5000 juegos, cambio de página de la Cuadrícula.
- Unificar «GridWidgetAdd» y «ShelfDecorationAdd» cuando se rediseñen R3 y R5.

## R4.2 · PlayStation 1

- ~~P-R4.2-01 · Etiqueta distinta por disco en los multidisco~~ · resuelta en R7 (D-R7-02).
- P-R4.2-02 · Apertura real de la long box sin fuente documental; confirmar con fotografías o con el usuario.
- P-R4.2-03 · Un `ps1-pal.glb` del usuario no se migra automáticamente (renombrar a `cd-jewel.glb`).
- P-R4.2-04 · Igual que P-R4.2-03 con un `ds-eu.glb` del usuario (renombrar a `ds-case.glb`).

## R5 (2026-12-09)

- P-R5-01 · R5-08.3: unificar los diálogos de añadir decoración de la Cuadrícula y del Librero. Se deja para R12 (ventanas de opciones).
- P-R5-02 · R5-09: la cámara, la selección y los diálogos siguen en `BuildShelf`. Ya se extrajo la habitación (`ProfilesScreen.ShelfRoom.cs`).
- P-R5-03 · La luz de ventana proyectada es sutil y solo se aprecia en algunas zonas. El aspecto lo valida el usuario.
- P-R5-04 · Los logotipos de plataforma no vienen incluidos. Las placas los muestran solo si el usuario los importa («Logotipo del estante…»). Los rellena R6.
- P-R6-01 · **Usuario:** aportar los sonidos originales de PS3 (archivos `snd_*.wav` u `.ogg`) e importarlos desde Triángulo → «Sonidos de la XMB…». Hasta entonces suenan los tonos propios.
- P-R6-02 · R6-01: las proporciones, tiempos y colores de los meses son aproximados. Ajustarlos cuando el usuario revise la fase o aporte capturas de PS3.
- P-R6-03 · R6-12.1: la navegación y la presentación siguen en el cierre de `BuildXmb`. Ya se extrajeron los diálogos, el menú lateral, el kit, los temas, los logotipos y los sonidos.
- P-R6-04 · El icono de descarga de los juegos no instalados solo se comprueba con su función auxiliar: la regresión no tiene ningún juego de tienda sin instalar en la XMB.
- P-R6-05 · Antes de publicar, revisar `LICENSING.md`: los logotipos son marcas registradas, Xbox Series usa CC BY-SA, y los sonidos originales no pueden distribuirse.

## R7 (2026-12-10)

- P-R7-01 · SteamGridDB y Discogs están integrados, pero solo se probó su respuesta sin clave. La búsqueda real con clave queda pendiente de que el usuario introduzca una (Menú universal › Ajustes › Recursos gráficos › Proveedores de imágenes). No se piden claves (P-PLAN-05).
- P-R7-02 · ScreenScraper queda bloqueado: necesita credenciales de desarrollador del programa, que concede ScreenScraper.
- P-R7-03 · ~~LaunchBox y The Cover Project no se integran~~ Revisión 2026-12-10: LaunchBox integrado con su base descargada (D-R7-06); The Cover Project descartado por el usuario.
- P-R7-04 · En la regresión, las opciones del juego se abren directamente para el juego de prueba. En la Cuadrícula la fila «Imágenes y modelo 3D» se pulsa con el mando; en el Librero y la XMB, con un clic simulado, porque ahí la pulsación del mando en ese momento no llegaba a la fila y no se investigó la causa. Revisarlo en R12 (ventanas de opciones).
- P-R7-05 · El aspecto de la vista a pantalla completa (según la imagen de referencia del usuario) lo valida el usuario con las capturas.
- P-R7-06 · La búsqueda en Bing depende de que Bing siga sirviendo su página a clientes que se identifican honestamente; si cambia su HTML o bloquea, el proveedor lo indica y deja de usarse (D-R7-07). Reevaluar antes de distribuir.
- P-R7-07 · La dirección de la página de cada juego en LaunchBox (`/games/dbid/<id>`) no está verificada contra la web; solo se usa para «Ver origen».
- P-R7-08 · La regresión comprueba los conjuntos con un conjunto simulado; con la base real solo lo comprueba `ProvidersLive.ps1` (búsqueda de piezas), no la aplicación de un conjunto real.

## R18 (2026-12-10) · relación final de pendientes no resueltos

Resueltos en R18: P-R12-01, P-R13-01, P-R14-03 y P-R15-01 (explorador de archivos propio) y P-R16-02 (Librero vacío).

- P-R18-01 · **0xC0000409 (P-R0-05) sigue abierto, externo.** Mismo desplazamiento de `amdxx64.dll` también en `testhost.exe` (sin Godot); arranques y cierres reales limpios con Vulkan y D3D12. Detalle en [R18.md](R18.md), «0xC0000409». Validar con otro controlador AMD u otra GPU.
- P-R18-02 · No se ejecutaron `Test.ps1 -Desktop`, la batería .NET completa, `InstallerTest.ps1`, `YouTubeLive.ps1` ni `Benchmark.ps1` (D-PLAN-03: solo si el usuario lo pide, aunque R18 §11 las liste). Son la verificación final antes de dar el rediseño por cerrado.
- P-R18-03 · Decisiones de diseño que esperan al usuario (no se cambiaron por no estar especificadas): columnas vacías en horizontal con pocos juegos y hueco al archivar en carpeta (P-R3-03, P-R3-04), ventanas internas de la Cuadrícula con formularios universales (P-R3-05), vista de lista o cuadrícula de la biblioteca solo durante la sesión (P-R13-04), historial de descargas (P-R14-01), fecha de cada escucha (P-R14-02).
- P-R18-04 · Pulido pendiente de su revisión visual: proporciones y aspecto de R5 a R17 (P-R6-02, P-R7-05, P-R8-04, P-R9-01, P-R9-03, P-R10-01, P-R11-01, P-R13-03, P-R14-04, P-R15-04, P-R16-03, P-R17-04), resaltado 3D del tutorial (P-R15-02), pantallas internas con el formulario anterior (P-R12-02, P-R13-02).
- P-R18-05 · Técnicos abiertos: fotograma aislado del Librero con 5000 juegos (P-R17-01), objetos de Godot residuales (P-R17-02), bloqueo único en ventana real (P-R2-06), escalado de piezas fijas (P-R1-04).
- P-R18-06 · Hardware y entorno (lista de comprobación del usuario en R18.md): mando físico, monitores mayores y televisor, Windows 10, otras GPU, Narrador o NVDA, emulador real, juego de tienda no instalado, unidad exFAT.
- P-R18-07 · Bloqueados por credenciales o publicación (sin cambios): tiendas y catálogos, metadatos con clave, SteamGridDB y Discogs (P-R7-01), ScreenScraper (P-R7-02), actualizaciones, licencias antes de distribuir (P-R6-05, YouTube y Bing).

## R17 (2026-12-10)

- P-R17-01 · El Librero con 5000 juegos tiene un fotograma aislado de unos 270 ms al bajar de estante y un p95 de 25 ms navegando (igual que antes de R17); falta localizarlo (probablemente la reconstrucción del estante o la caja flotante).
- P-R17-02 · Tras los primeros 50 cambios de interfaz siguen apareciendo unos 34 objetos de Godot cada 50 cambios (la memoria de vídeo y la estática se mantienen); investigar su origen.
- P-R17-03 · Sin medición de la reproducción multimedia (música y vídeo) ni a 1920 × 1080 exactos o en pantalla completa; solo en el equipo de referencia (otras GPU y gráficos integrados sin validar).
- P-R17-04 · Validar con la revisión del usuario el aspecto de «alto» (ahora con MSAA en el Librero) frente a las capturas aprobadas.

## R16 (2026-12-10)

- P-R16-01 · El sonido real, la música ambiental y los fundidos no se han comprobado en una ventana real (`-Desktop` no se ejecutó en la fase); validar al escuchar el portable.
- ~~P-R16-02 · Encuadre del Librero vacío~~ · resuelta en R18: muestra la habitación entera (captura r18-05).
- P-R16-03 · La música ambiental y los sonidos son aproximaciones propias a las referencias (PS3, PSP, DS); validar con la revisión del usuario.

## R15 (2026-12-10)

- ~~P-R15-01 · La imagen propia del avatar se elige escribiendo su ruta~~ · resuelta en R18: botón «Explorar…» con el explorador propio.
- P-R15-02 · En el Librero y la XMB el tutorial resalta el título del elemento seleccionado, no el objeto 3D.
- P-R15-03 · No hay descarga de avatares desde ningún servicio (no especificada); si se quiere, es una ampliación.
- P-R15-04 · El aspecto del selector, del asistente y del tutorial es aproximado a las referencias (PS4/PS5); validar con la revisión del usuario.

## R14 (2026-12-10)

- P-R14-01 · Las descargas completadas no se guardan entre sesiones (D-R14-02).
- P-R14-02 · La música no guarda la fecha de cada escucha; una gráfica mensual de música exigiría registrarla desde ahora (decisión del usuario).
- ~~P-R14-03~~ · resuelta en R18 (explorador propio). Era: P-R13-01 sigue: los dos selectores de archivos de Godot (respaldo y archivo de la biblioteca) no se sustituyeron en esta fase.
- P-R14-04 · Las gráficas son aproximadas a las referencias (PS5, Windows, resúmenes anuales); validar el aspecto con la revisión del usuario.

## R13 (2026-12-10)

- ~~P-R13-01~~ · resuelta en R18 (explorador propio). Era: los dos selectores de archivos de Godot (P-R12-01) siguen: no se hizo el explorador de archivos propio con mando. Se propone para R14 (almacenamiento).
- P-R13-02 · La edición y la revisión de metadatos en lote conservan su pantalla anterior, sin el estilo universal; también las pantallas de importación y de edición del título.
- P-R13-03 · La caja 3D de la ficha se ve algo pequeña en su panel; ajustar el encuadre con la revisión del usuario.
- P-R13-04 · La vista de lista o cuadrícula de la biblioteca no se guarda entre sesiones.

## R12 (2026-12-10)

- ~~P-R12-01~~ · resuelta en R18 (explorador propio `ShowFileBrowser`). Era: quedan dos selectores de archivos de Godot (`FileDialog`): exportar o importar un respaldo y elegir un archivo en la biblioteca. Sustituirlos exige un explorador de archivos propio con mando; se propone para R13 (gestión de biblioteca).
- P-R12-02 · El contenido de las pantallas de Controles, Emuladores, Almacenamiento, Respaldo y Acerca de sigue siendo el formulario anterior (P-R2-04); ya se abren y vuelven desde Ajustes. Su rediseño: R13 y R14.
- P-R12-03 · La galería de capturas de R2 (`r2-06-settings`) mostraba la página de ajustes del menú, que ya no existe; no se regeneró.

## R11 (2026-12-10)

- P-R11-01 · Los cinco televisores son geométricos y sus proporciones aproximadas, sin capturas reales de referencia; el usuario los valida con las capturas.
- P-R11-02 · El panel junto al televisor necesita unos 140 px a la derecha; en ventanas muy estrechas vuelve a la franja inferior.
- P-R8-01 queda **resuelto**: `YouTubeLive.ps1` pasa entero con el tráiler como fondo de la XMB.

## R10 (2026-12-10)

- P-R10-01 · Sin capturas reales del reproductor ni de los visualizadores de PS3: la disposición y los colores son aproximados; el usuario los valida con las capturas.
- P-R10-02 · La apertura del reproductor por inactividad (10 s) no tiene comprobación propia en la regresión; comparte el código con la apertura a petición, que sí la tiene.
- P-R10-03 · Durante R10 se lanzó por error la batería .NET completa con un parámetro que `Test.ps1` no tiene (`-NoDotnet`). Para ejecutar solo la prueba con mando, usar `-Filter` con una clase pequeña de la fase.

## R9 (2026-12-10)

- P-R9-01 · Los tres modelos de tornamesa son geométricos y sus proporciones son aproximadas; el usuario los valida con las capturas.
- P-R9-02 · Ningún álbum de prueba tiene imagen del disco: el vinilo con sus colores originales solo se comprobó en el código, no en una captura.
- P-R9-03 · En la vista de la tornamesa el panel tapa en parte la funda que está de pie junto a ella.

## R8 (2026-12-10)

- P-R8-01 · `YouTubeLive.ps1`: todas las comprobaciones de música pasan, pero la del tráiler dentro de la XMB falla («the XMB streams the trailer inside its layout»: el marco mide 331×215 y el escenario del vídeo, 23×28). Es ajena a R8 (vídeo de la XMB, R6). Revisar en la fase de vídeos o al revisar R6.
- P-R8-02 · No se ejecutó `-Desktop` en R8 (instrucción del usuario, D-PLAN-03); la reproducción real se comprobó con `YouTubeLive.ps1`.
- P-R8-03 · El aviso de canción es la versión mínima; R16 lo completa (cola de avisos, otros tipos).
- P-R8-04 · El aspecto de la biblioteca (inspirado en Apple Music) lo valida el usuario con las capturas.

## Planificación R5–R18 (2026-12-09): aclaraciones y contradicciones

Detectadas al desglosar la especificación. No se inventa ninguna decisión: cada una indica cómo se procede mientras el usuario no diga otra cosa.

| ID | Asunto | Cómo se procede | Fase |
| --- | --- | --- | --- |
| P-PLAN-01 | El ciclo automático de día y noche (fase 6) contradice «No implementar ciclos automáticos de día y noche» | Prevalece la especificación más reciente: se retira el modo automático y se conservan la luz de día y de noche fijas | R5 |
| P-PLAN-02 | El TV y el mueble musical ya existen y funcionan; R5 solo pide reservarles espacio | Se mantienen funcionales en sus espacios; su rediseño es de R9 y R11 | R5 |
| P-PLAN-03 | El proyecto no incluye logotipos de plataformas; el usuario autoriza los originales para uso personal | R5 crea el almacén y la importación manual; R6 los obtiene, documenta su fuente y escribe `LICENSING.md` | R5, R6 |
| P-PLAN-04 | ~~La autorización expresa cubre los logotipos, no los sonidos originales de PS3~~ | **Resuelta (2026-12-09, D-PLAN-02):** el usuario quiere los sonidos originales de PS3, con la misma autorización y las mismas condiciones que los logotipos | R6, R16 |
| P-PLAN-05 | R7 pide credenciales configurables; AGENTS.md prohíbe pedirlas hasta que el usuario lo indique | Se ofrece dónde introducirlas, sin solicitarlas; sin ellas el proveedor queda bloqueado y documentado | R7 |
| P-PLAN-06 | «Mostrar siempre el selector al iniciar» cuando solo hay un perfil | Se muestra también con un solo perfil (confirmado en R15) | Resuelto en R15 |
| P-PLAN-07 | Tarjetas de código sin lomo frente a «mostrar únicamente los lomos» | Se siguen mostrando de frente: no tienen lomo físico | R5 |
