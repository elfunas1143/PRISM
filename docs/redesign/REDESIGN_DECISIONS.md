# Decisiones del rediseño

Decisiones aprobadas por el usuario durante la etapa de rediseño (R0–R18). Las decisiones de las fases originales siguen en [DECISIONS.md](../DECISIONS.md) y siguen vigentes salvo que una de aquí las sustituya expresamente. Las más recientes prevalecen.

## 2026-12-08 · Fase R0

### D-R0-01 · Suspensión del contenido comunitario

- **Decisión del usuario:** no implementar por ahora el sistema de contenido comunitario. No se continúa desarrollando durante el rediseño.
- **Qué se suspende:**
  - la entrada «Contenido comunitario» del menú universal;
  - las pantallas del administrador de paquetes («Packages», «PackageInstall», «PackageChoices», «PackageMaterials», «PackageRemoveConfirm») y el editor de widgets («WidgetEditor»), que ya no se abren;
  - la opción «Del contenido comunitario» al añadir un widget en la Cuadrícula o una decoración en el Librero;
  - la instalación automática del paquete oficial (`packages/*.plpack` junto al ejecutable) al arrancar;
  - el uso de modelos, plantillas, widgets y decoraciones de paquetes ya elegidos o colocados: se conservan en los datos, pero no se dibujan ni se cargan.
- **Qué se conserva:** todo el código (`CommunityPackages.cs`, `SafeArchive.cs`, `ProfilesScreen.Packages.cs`, `WidgetEditor.cs`, `OfficialPackage.cs`), sus 15 pruebas .NET, su regresión con mando (que activa el sistema temporalmente para comprobar que sigue funcionando), los paquetes instalados en `data/packages`, las tablas `community_packages` y `package_choices`, y el paquete oficial que `Package.ps1` sigue generando junto al ejecutable.
- **Qué no se ve afectado:**
  - la importación manual de modelos 3D desde la carpeta `models` (inspección y XMB);
  - la importación manual de imágenes y GIF, y los widgets básicos (reloj, último juego, tiempo jugado, imagen);
  - los materiales del Librero ya aplicados (se copiaron a las imágenes del launcher);
  - las descargas de metadatos y recursos gráficos, que no dependían del sistema comunitario;
  - los respaldos, que siguen incluyendo los paquetes.
- **No existían** consultas ni descargas automáticas exclusivamente comunitarias, ni notificaciones propias: el sistema era local.
- **Mecanismo:** `LauncherFeatures.CommunityContent` (`src/ProjectLauncher.Core/LauncherFeatures.cs`), con valor por defecto `CommunityContentDefault = false`.
- **Cómo reactivarlo en el futuro:**
  1. Poner `CommunityContentDefault = true` en `LauncherFeatures.cs`.
  2. En `ProfilesScreen.Smoke.cs`, `CheckCommunityPackages` y la comprobación del menú universal esperan hoy el sistema suspendido: volver a contar 9 entradas (10 si también vuelve el rendimiento) y quitar las comprobaciones de «suspendido».
  3. Revisar si el paquete oficial debe volver a instalarse al arrancar (lo hará solo) y si el rediseño cambió los nombres de los diálogos.
  4. Ejecutar `scripts/Test.ps1 -Desktop` y `scripts/Package.ps1`, y registrar la reactivación aquí.

### D-R0-02 · Suspensión de la monitorización de rendimiento para el usuario

- **Decisión del usuario:** Project Launcher no tendrá una función de monitorización de rendimiento destinada al usuario.
- **Qué existía:** una única pantalla, «Rendimiento» del menú universal («PerformancePanel»), con el uso del procesador, la memoria, la batería, la hora y los FPS del launcher, actualizada cada segundo solo mientras estaba abierta. No había indicadores superpuestos, temperaturas, GPU ni VRAM visibles, ni configuraciones propias.
- **Qué se suspende:** la entrada del menú universal y la pantalla. La recogida periódica era exclusiva de esa pantalla (un temporizador dentro del diálogo), así que deja de ejecutarse.
- **Qué se conserva:**
  - el código de la pantalla (`ShowPerformance` en `ProfilesScreen.Windows.cs`) y su comprobación en la regresión, que activa la función temporalmente;
  - `IWindowsSystem.Snapshot()`, que también da la batería a los widgets declarativos y es la base de un posible diagnóstico;
  - el límite de FPS, la configuración gráfica, la detección de hardware, los registros y la medición de desarrollo `scripts/Benchmark.ps1` (`ProfilesScreen.Benchmark.cs`).
- **Mecanismo:** `LauncherFeatures.PerformanceMonitor`, con valor por defecto `PerformanceMonitorDefault = false`.
- **Cómo reactivarlo:** poner `PerformanceMonitorDefault = true`, ajustar en la regresión el número de entradas del menú universal y la comprobación de «suspendido», y ejecutar las pruebas.
- **El rendimiento se sigue comprobando** durante el desarrollo con `scripts/Benchmark.ps1` (R17).

### D-R0-03 · Nueva etapa y nomenclatura

- El rediseño es una etapa independiente con fases R0 a R18 ([REDESIGN_ROADMAP.md](REDESIGN_ROADMAP.md)). Cada fase empieza con la autorización y las especificaciones del usuario, y el agente se detiene al terminarla.
- Los requisitos generales aprobados están en [REDESIGN_MASTER.md](REDESIGN_MASTER.md), sección 2.

### D-R0-04 · Punto de restauración

- Etiqueta local anotada `pre-redesign-r0` sobre el commit `3818753902c85dde4fa29d8537616b73a4610eac` (cierre de la fase 12). Para volver a ese estado sin perder trabajo: `git switch -c restaurar pre-redesign-r0`.

## 2026-12-08 · Fase R1

### D-R1-01 · Carpeta persistente `user-data`

- **Decisión del usuario:** los datos de las compilaciones de desarrollo viven en `ProjectLauncher/user-data/`, junto a `build/`, `backups/`, `docs/`, `src/` y `tests/`, y todas las compilaciones de desarrollo la comparten.
- **Implementación:** `DataLocations` (marcador `.project-launcher-dev-root`). El portable de distribución y la versión instalada siguen usando `data` junto al ejecutable. Las pruebas automáticas exigen `PROJECT_LAUNCHER_DATA`. Detalle en [R1.md](R1.md), apartado 2.

### D-R1-02 · Atajos universales predeterminados

- **Decisión del usuario:**

  | Acción | Xbox | PlayStation | Teclado |
  | --- | --- | --- | --- |
  | Ejecutar | A | Cruz | Enter |
  | Inspeccionar | X | Cuadrado | I |
  | Opciones del juego | Y | Triángulo | O |
  | Buscador | View | Share / Create | F3 |
  | Menú universal | Menu | Options | F6 |
  | Regresar o cancelar | B | Círculo | Esc |

- **Consecuencias técnicas:**
  - Sustituye la asignación de la fase 12: menú del launcher en Start/F1, selector en Select/F2, barra y opciones en Y/F3 e inspección en X/F4.
  - El menú del launcher y el selector conservan F1 y F2 y pasan a las paletas 1 y 2, que antes no se usaban.
  - El botón guía sigue abriendo el menú universal como alternativa si ningún atajo lo usa.
  - Las asignaciones personalizadas guardadas se respetan.

### D-R1-03 · Sin barra superior compartida

- **Decisión del usuario:** se elimina la barra superior de las interfaces principales y no se sustituye por otra barra permanente.
- **Dónde quedan sus funciones:** en el menú universal y en los atajos (R1.md, apartado 3).
- **Indicaciones de controles:** son discretas y propias de cada interfaz.

### D-R2-01 · Identidad visual universal inspirada en PlayStation 5

- **Decisión del usuario:** los menús y ventanas universales tienen una identidad propia, oscura, con transparencias moderadas, fondo desenfocado, iconos con texto y selección clara, idéntica sobre las tres interfaces.
- **Implementación:** `LauncherStyles.UniversalTheme`, `UniversalIcons` (SVG propios, sin emojis), `UniversalRow`, `SelectionIndicator` y `UniversalBackdrop` (R2.md, apartado 2).

### D-R2-02 · Menú universal como panel lateral derecho con 11 secciones

- **Decisión del usuario:** panel del 35 % del ancho a toda la altura, con este orden: Cambiar de interfaz, Biblioteca de juegos, Música, Buscar, Opciones de interfaz, Usuario y configuración, Aplicaciones, Ajustes rápidos (Audio, Monitor, Ajustes de Windows), Descargas, Ir al escritorio, Salir y energía.
- **Submenús:** en el mismo panel, con una pila y la selección restaurada al regresar.
- **Animaciones:** 250 / 200 / 150 / 180 / 150 / 100 ms.

### D-R2-03 · Eliminación de «Perfiles locales»

- **Decisión del usuario:** la pantalla deja de existir como menú de navegación; sus funciones se reubican según la tabla de R2.md, apartado 4.
- **Decisiones propias documentadas:**
  - «Activar o desactivar interfaces» va a Usuario y configuración → Interfaces;
  - «Recursos por interfaz» va a Recursos gráficos;
  - «Pantalla y accesibilidad» es una entrada propia de Usuario y configuración;
  - las colecciones y carpetas se organizan desde «Organización y colecciones» de la Biblioteca, que lleva a las opciones de interfaz, porque no existe un administrador de colecciones independiente.

### D-R2-04 · Regresar en el nivel principal no hace nada

- **Decisión del usuario:** B, Círculo y Esc no abren ningún menú ni abandonan la interfaz en el nivel principal de Cuadrícula, Librero y XMB.

### D-R2-05 · Asistente, selector de perfiles y ajustes separados

- **Decisión del usuario:**
  - el asistente aparece solo en la primera configuración o al repetirlo desde Ajustes → Sistema;
  - en los demás inicios se muestra siempre un selector de perfiles sencillo;
  - un perfil nuevo no repite la configuración global.
- **Implementación:** la configuración se considera completada si existe algún perfil; no hace falta cambiar el esquema.

### D-R2-06 · Opciones del videojuego con solo acciones del juego

- **Decisión del usuario:** 10 acciones en orden (Jugar … Eliminar de la biblioteca), sin opciones generales.
- **Eliminar de la biblioteca:** pide confirmación con Cancelar por defecto y explica que no desinstala.

### D-R2-07 · F1 y F2 como atajos alternativos del menú

- **Decisión del usuario:** F1 no debe llevar a la pantalla antigua, y F2 puede conservarse si cambia de interfaz.
- **Implementación:**
  - F1 / paleta 1 abren el menú en Usuario y configuración;
  - F2 / paleta 2 lo abren en Cambiar de interfaz;
  - ninguna función depende de las paletas.

### D-R2-08 · Datos de la versión instalada en LocalAppData

- **Decisión del usuario:** la versión instalada guarda sus datos en una ubicación persistente de Windows, preferiblemente LocalAppData.
- **Implementación:**
  - el marcador `project-launcher-install.ini` identifica la instalación;
  - los datos van a `%LOCALAPPDATA%\Project Launcher\data`;
  - una instalación anterior se traslada una sola vez, sin sobrescribir ni borrar nada.
- **Sin cambios:** el portable de distribución y las compilaciones de desarrollo.

### D-R2-09 · Conservar las copias antiguas

- **Decisión del usuario:** se conservan por ahora `build/portable-90c015fc/data`, `build/portable-d036bd01/data` y los respaldos de R0 y R1. No se limpia `build/` en general.

### D-R2-10 · Ajustes tras la revisión de R2

- **Decisión del usuario** (revisión de las capturas de R2): se aprueban la estructura, la identidad y la organización del menú, con estos ajustes:
  - fondo menos desenfocado y oscurecido, para que la interfaz siga siendo reconocible;
  - textos e iconos del menú algo mayores, pensando en un televisor, sin cambiar el 35 %;
  - icono de engranaje para la configuración;
  - solo la ventana activa se ve activa: las de debajo se atenúan, sin resaltado de selección, y conservan su estado;
  - las indicaciones de controles corresponden solo al contexto activo;
  - «Organizar videojuego» disponible para todos los juegos compatibles.
- Se mantienen provisionales el asistente y el selector, y no se tocan Cuadrícula, Librero ni XMB.

### D-R2-11 · Aprobación de R2

- **Decisión del usuario** (2026-12-08): «Doy por aprobada R2». Autoriza R3 con sus especificaciones.

### D-R3-01 · Referencias de la Cuadrícula

- **Decisión del usuario:** iiSU es la referencia visual principal y Cocoon Frontend la complementaria. Se investigan capturas reales (ver R3.md, apartado 3).

### D-R3-02 · Apariencia predeterminada clara (técnica, dentro de la especificación)

- **Decisión técnica:** la Cuadrícula arranca con fondo claro en degradado («Nube») y trama de puntos, como iiSU. El usuario puede elegir cualquier otro color, degradado, imagen o el fondo del juego (§8 de la especificación). Las indicaciones de controles se oscurecen sobre fondos claros y llevan sombra sobre imágenes.

### D-R3-03 · Icono automático (técnica)

- **Decisión técnica:** el formato «Automático» usa el icono cuadrado del juego si existe; si no, el logotipo sobre el propio arte panorámico del juego con un velo suave (como Cocoon); si tampoco hay logotipo, la carátula o cualquier imagen ancha; y, sin imágenes, un marcador con el nombre y colores derivados del título. No se descarga nada nuevo para esto.

### D-R3-04 · Superficie dibujada y virtualizada (técnica)

- **Decisión técnica:** la Cuadrícula es un único control que dibuja sus iconos y reutiliza los nodos visibles, en lugar de un botón de Godot por juego. Motivos: rendimiento con bibliotecas grandes, apariencia sin controles predeterminados, y celdas de varios tamaños con huecos.

### D-R3-05 · Ordenación en el desplazamiento horizontal (técnica)

- **Decisión técnica:** en desplazamiento horizontal los elementos se colocan por columnas (de arriba abajo y luego a la derecha), como en las consolas portátiles; en vertical y por páginas, por filas. Con pocas filas y una biblioteca pequeña la cuadrícula completa no llena el ancho; en ese caso conviene el desplazamiento vertical o por páginas.

### Nota sobre D-R0-01 y D-R0-02

Desde R2, las entradas suspendidas solo aparecen en el menú si se activa su interruptor:
- «Contenido comunitario» va antes de Descargas, con `LauncherFeatures.CommunityContent`;
- «Rendimiento» va al final de Ajustes rápidos, con `LauncherFeatures.PerformanceMonitor`.

La regresión comprueba las 11 secciones sin ellas.

### D-R3-06 · Aprobación de R3 y paso a R4 (usuario, 2026-12-08)

El usuario aprobó la dirección visual de la nueva Cuadrícula y autorizó R4 (objetos físicos e inspección 3D). Pidió cerrar antes las pruebas pendientes de R3 y anotar los detalles menores para el pulido final (P-R3-07, R18).

### D-R4-01 · Lista de capturas de R4 reconstruida (Claude Code, 2026-12-08)

La especificación de R4 pedía 20 capturas obligatorias, pero su lista solo estaba en la conversación, que se interrumpió. Se reconstruyó cubriendo todas las consolas con aspecto propio y todos los estados de la inspección (R4.md, apartado 7). El usuario puede pedir capturas distintas en su revisión.

### D-R4-02 · Reflejo del suelo limitado al suelo (Claude Code, 2026-12-08)

La `ReflectionProbe` de la inspección captura solo el objeto (capa 1) y solo la recibe el suelo (capa 2). Con el valor por defecto, la sonda quedaba dentro de la caja y teñía la portada con el color de la carcasa.

### D-R4-03 · Orden de extracción (Claude Code, 2026-12-08)

Confirmar y «Sacar…» recorren cada disco, después el manual y después guardan. Atrás guarda lo que esté fuera, después cierra la caja y por último sale. Cerrar la caja con algo fuera lo guarda primero. Con un objeto fuera, los controles de giro lo giran a él.

### D-R4.1-01 · Hoja abatible para todos los multidisco (Claude Code, 2026-12-08)

Los formatos con más de un disco (jewel, keep case, GameCube) usan una hoja abatible sobre el lomo, como la caja multidisco real: disco 1 en la base, 2 bajo la hoja, 3 sobre ella y 4 en la tapa. La hoja se abre a −140° y la tapa a −165° con la misma curva, de modo que nunca se cruzan. El segundo disco va bajo la hoja porque es la cara que mira a la cámara al abrir.

### D-R4.1-02 · Referencias solo de fotografías reales de Wikimedia Commons (Claude Code, 2026-12-08)

Se examinaron fotografías reales de Commons (licencias libres) y se citan en R4.1.md; lo que no se pudo ver en una foto se marca como aproximado. Los logotipos moldeados de las cajas no se reproducen.

### D-R4.2-01 · Un solo jewel de PlayStation para todas las regiones (usuario, 2026-12-09)

Se elimina el modelo PAL (`ps1-pal`). El jewel NTSC sirve a Europa y Japón y el multidisco a todo juego con más de un disco. La región sigue en los metadatos. Las elecciones guardadas migran (esquema 36) y las de copias antiguas se traducen al leerlas (`PhysicalFormats.Current`).

### D-R4.2-02 · Extracción universal con la caja fuera de la vista (usuario, 2026-12-09)

Al sacar un disco, cartucho o manual, el objeto sale de su sitio, la caja se desliza a la izquierda hasta salir de la vista y se oculta, y el objeto queda en el centro; al guardar, la caja vuelve y el objeto entra por el mismo camino. Vale para todas las plataformas y para los modelos GLB.

### D-R4.2-03 · Long box como caja de cartón con la jewel dentro (Claude Code, 2026-12-09)

Las fuentes describen la long box norteamericana como caja de cartón alta con la jewel y el manual dentro. Se modela así, con solapa superior (aproximado: la forma de apertura no está documentada). Abrirla saca la jewel, aparta la caja y abre la jewel.

### D-R4.2-04 · En la jewel, el folleto es el manual (Claude Code, 2026-12-09) · sustituida por D-R4.2-06

Cuando el juego tiene manual, el folleto bajo la tapa es ese manual (portada del juego o primera página delante, última página detrás) y sale lateralmente de las lengüetas. Sin manual solo hay hoja de portada: no se inventan manuales.

### D-R4.2-05 · Arte recortado, nunca estirado (Claude Code, 2026-12-09)

Las caras impresas recortan el arte al centro con la proporción de la superficie. Las diferencias menores del 2 % se ignoran.

### D-R4.2-06 · Portada de la caja y manual independientes (usuario, 2026-12-09)

La caja tiene su propia portada, que no cambia con o sin manual y se queda en su sitio al extraerlo. El manual es otro objeto, con portada y contraportada sacadas de su propio recurso (primera y última página). En la jewel va detrás de la hoja de portada, bajo las lengüetas.

### D-R4.2-07 · Se retira la caja europea de DS (Claude Code, 2026-12-09)

Solo era 5 mm más gruesa y transparente: diferencia física pequeña, así que se prioriza NTSC (`ds-case`). Migración 37 y `PhysicalFormats.Current` trasladan las asignaciones y elecciones de modelo, como con el jewel PAL.

### D-R4.2-08 · Se conserva la caja japonesa de GameCube (Claude Code, 2026-12-09)

Mide 107 × 149 × 17 mm frente a 135 × 190 × 14 de la NTSC: otra caja, no una variante de material. Sigue siendo la propuesta para juegos japoneses de GameCube.

### D-R4-CIERRE · Aprobación de R4.2 y cierre de R4 (usuario, 2026-12-09)

El usuario aprobó los resultados de R4.2 (PlayStation 1 y el resto de consolas) y dio por concluida la fase R4.

### D-PLAN-01 · Planificación completa de R5 a R18 y protocolo de avance (usuario, 2026-12-09)

- El usuario entregó las especificaciones de R5 a R18. Se documentan en un `R<n>.md` por fase con tareas `R<n>-NN`, dependencias, criterios de aceptación, pruebas, estado y pendientes.
- «Continúa con la siguiente fase» basta para empezar la primera fase pendiente, implementarla, probarla y detenerse (protocolo en REDESIGN_MASTER, sección 2 ter).
- Desde R5, como máximo cinco capturas por fase, incluidas las de depuración.
- Se mantienen los requisitos generales de la sección 2 bis de REDESIGN_MASTER, entre ellos la suspensión del contenido comunitario sin afectar a la importación manual de recursos personalizados.

### D-R5-01 · Luz natural sin ciclo automático (Claude Code, 2026-12-09)

- Se retira el modo «según la hora del equipo» (P-PLAN-01). Un `Clock` guardado se lee como `Off`, que ahora es una tarde cálida; las otras opciones son día luminoso y noche con lámparas.
- La luz natural entra por una ventana fuera de cuadro: un foco proyecta el dibujo de sus cristales. No se ve ninguna ventana.

### D-R5-02 · Cámara en perspectiva, siempre de frente (Claude Code, 2026-12-09)

- Sustituye la cámara ortográfica ligeramente girada. Es perpendicular al librero, con un campo de visión estrecho (26°) para que apenas se vean los cantos de las cajas.
- Los tres zooms son la altura encuadrada en el frente del librero: 5,5, 9 y 15 unidades.
- La habitación es una caja cerrada (60 de fondo), así que ningún encuadre muestra el exterior.

### D-R5-03 · Caja flotante con el modelo R4 (Claude Code, 2026-12-09; revisable)

- El lomo sale entero del estante.
- Tras 0,14 s sin cambiar de selección se construye el modelo físico R4, que sale de lomo y gira −16° para mostrar la portada. Después se balancea suavemente; el lomo del estante se oculta.
- Navegar deprisa solo desplaza lomos.

### D-R5-04 · Habitaciones prediseñadas y madera oscura por defecto (Claude Code, 2026-12-09)

- Cuatro presets:
  - estudio del coleccionista (predeterminado, nogal oscuro y pared verde botella);
  - salón de los noventa;
  - ático de ladrillo;
  - sala nocturna.
- Las superficies de un perfil que seguían en los valores por defecto anteriores pasan al estudio; las elegidas por el usuario se conservan.
- Superficies nuevas: alfombra y zócalo/friso/moldura.

### D-R5-05 · Pósteres en la pared y logotipos de estante (Claude Code, 2026-12-09)

- `shelf_decorations.place` indica si la decoración va en la base o en la pared. Un póster puede colgar a la izquierda del librero, hasta −2 m.
- SQLite no permite cambiar un CHECK, así que la migración 38 reconstruye la tabla conservando sus filas.
- `shelf_logos` guarda un logotipo por clave de estante, compartido por todos los perfiles, con respaldo y restablecimiento. R6 lo llenará con los logotipos de plataforma.

### D-R5-06 · Atenuación y fundido de ejecución (Claude Code, 2026-12-09)

- Se atenúan los juegos de tienda no instalados y los juegos cuyo archivo falta.
- El fundido a negro empieza a la vez que el lanzamiento y no lo retrasa (igual que la cortina de la Cuadrícula). Con movimiento reducido no hay fundido.

### D-PLAN-02 · Sonidos originales de PS3 en la XMB (usuario, 2026-12-09)

- El usuario quiere usar los sonidos originales de PlayStation 3 en su instalación personal, con la misma autorización que los logotipos de las plataformas (resuelve P-PLAN-04).
- No se versionan en Git ni se distribuyen. Su origen y las consideraciones de licencia se documentan en `LICENSING.md` (R6), para revisarlas antes de cualquier publicación.
- El paquete de sonidos del usuario y la reasignación de sonidos se conservan.

### D-R6-01 · Color del mes como tema predeterminado de la XMB (Claude Code, 2026-12-09)

- La XMB cambia de color según el mes, como PS3, y oscurece el fondo de noche. Los doce colores son aproximados.
- Hay otros tres temas: «Clásico azul», «Oscuro» y «Personalizado». Si un perfil ya tenía colores propios, pasa a «Personalizado» y no los pierde.
- El brillo de las ondas va de 50 a 150 %.

### D-R6-02 · Logotipos originales en blanco, descargados de Commons a petición (Claude Code, 2026-12-09)

- La barra muestra los logotipos originales en blanco, como los iconos de PS3, sin cambiar su forma:
  - en un emblema oscuro (Steam) solo se conserva la marca clara;
  - en un logotipo sobre papel, solo la parte oscura;
  - un logotipo relleno (Windows) se muestra entero.
- El programa no incluye ningún logotipo. Se descargan de Wikimedia Commons cuando el usuario lo pide, con su licencia registrada en `PlatformLogos.cs` y `LICENSING.md`.
- Se guardan en el almacén de logotipos de R5 (`shelf_logos`), así que el Librero también los muestra en sus placas.
- Commons sirve ahora las miniaturas desde `thumb.wikimedia.org`, que se acepta junto a `upload.wikimedia.org`.

### D-R6-03 · Sonidos originales importados por el usuario (Claude Code, 2026-12-09)

- D-PLAN-02 autoriza los sonidos originales, pero no hay una fuente legítima de la que descargarlos.
- El usuario los importa desde una carpeta y se reconocen por el nombre que tienen en el firmware (`snd_cursor`, `snd_decide`, etc.).
- Si falta algún sonido, se usa uno parecido de los importados. Si no hay ninguno, suenan tonos propios sintetizados.
- Los sonidos de la XMB sustituyen al clic general de la interfaz mientras la XMB está abierta.

### D-R6-04 · Tipografía M PLUS 1p (Claude Code, 2026-12-09)

- Es la fuente libre (OFL 1.1) más parecida a la Rodin de PS3. Se usa en todos los textos de la XMB.
- Va incrustada en el ensamblado, así que no depende del importador de Godot.

### D-R6-05 · Triángulo abre el menú lateral de PS3 (Claude Code, 2026-12-09)

- En la XMB, Triángulo (y Opciones de la vista) abre una banda a la derecha en lugar de un diálogo.
- La primera entrada es «Opciones del juego…», que abre la ventana universal de R2. Después vienen tema, sonidos, presentación, logotipos y colecciones.
- Atrás cierra primero el menú lateral. La regresión recorre este camino.

### D-R6-06 · Lanzamiento inmediato con animación (Claude Code, 2026-12-09)

- El icono crece y la pantalla se oscurece mientras el juego ya se está lanzando; la animación no lo retrasa (como en D-R5-06).
- Al volver, se conserva la misma selección. Con movimiento reducido no hay animación.

### D-PLAN-03 · Solo las pruebas relacionadas con la fase (usuario, 2026-12-09)

- El usuario pide que no se ejecuten todas las pruebas en cada fase, sino solo las relacionadas con lo que se desarrolla.
- `Test.ps1` acepta `-Filter` (filtro de `dotnet test`) y `-NoController`. La regresión con mando sin ventana se mantiene cuando la fase toca la interfaz (CLAUDE.md).
- `-Desktop` y la batería completa quedan para las fases que toquen esas áreas o infraestructura compartida, o cuando el usuario lo pida. Regla en AGENTS.md, CLAUDE.md y REDESIGN_MASTER (2 ter, punto 7).

### D-R7-01 · Sin tipos de recurso nuevos (Claude Code, 2026-12-10)

- La etiqueta de cartucho es el tipo `Disc`, con el nombre que corresponde al formato («Etiqueta del cartucho», «Cartucho n», «UMD»).
- El modelo 3D es el GLB propio por formato (`data/models/<formato>.glb`), que comparten todos los juegos con ese formato.
- Los recursos musicales son el audio `Music` del juego y las portadas de sus bandas sonoras (`MusicStore`).
- Así no cambian la restricción de tipos 1..14 de `game_media` ni la máscara de recursos.

### D-R7-02 · Una ranura por disco, con el disco 1 como respaldo (Claude Code, 2026-12-10)

- El disco N usa la ranura N-1 del tipo `Disc` (hasta 9). Un disco sin etiqueta propia muestra la del disco 1.
- La etiqueta única anterior ya ocupaba la ranura 0, así que pasa a ser la del disco 1 sin migrar datos.

### D-R7-03 · El administrador descarga al momento (Claude Code, 2026-12-10)

- Elegir un resultado y pulsar «Usar» lo descarga y lo aplica al instante, para que el cambio se vea de inmediato.
- La cola `ResourceDownloads` sigue usándose para los enlaces HTTPS manuales de las herramientas anteriores.
- Solo se aceptan imágenes reales, por HTTPS y de los servidores del propio proveedor, de 16 MB como máximo.

### D-R7-04 · Claves de proveedores cifradas y fuera de las copias (Claude Code, 2026-12-10)

- Las claves son opcionales y las introduce el usuario si quiere; el programa no las pide (P-PLAN-05).
- Se cifran con DPAPI para el usuario de Windows en `credentials/providers.dat`, fuera de la base de datos, por lo que no entran en las copias de seguridad.
- Un proveedor que necesita clave y no la tiene no se consulta.

### D-R7-05 · Estante de presentación independiente de la plataforma (Claude Code, 2026-12-10)

- Cada juego puede tener un estante de presentación (`game_display_platforms`).
- Decide el estante del Librero, la categoría de la XMB, la propuesta de formato y el aspecto de la caja.
- Nunca cambia la plataforma real ni cómo se lanza el juego.
- «Variante regional» es la región del arte y los metadatos sobre el mismo modelo (aclaración 1 de R7).

### D-R7-06 · LaunchBox se consulta desde su base descargada (Claude Code, 2026-12-10)

- LaunchBox Games Database no tiene API de búsqueda. Publica su base completa (`https://gamesdb.launchbox-app.com/Metadata.zip`), que otros programas descargan para cargar sus imágenes.
- El usuario la descarga desde Ajustes › Recursos gráficos › Proveedores de imágenes; se indexa en `cache/launchbox/launchbox.db` (juegos, nombres alternativos e imágenes de los tipos útiles) y se reemplaza entera al actualizar. No entra en las copias.
- Las imágenes se descargan de `images.launchbox-app.com` solo cuando el usuario elige una versión o un conjunto.
- El XML se lee sin DTD; solo se guardan nombres de archivo seguros.

### D-R7-07 · Búsqueda web en Bing por excepción personal del usuario (Claude Code, 2026-12-10)

- El usuario pidió búsqueda web automática en Google. Google cerró su API a clientes nuevos y su web solo responde a navegadores con JavaScript: leerla exigiría disfrazar un navegador, y eso no se hace.
- El usuario eligió Bing Imágenes con resultados en la cuadrícula, sabiendo que leer Bing va contra sus condiciones. Es una excepción personal, como la de YouTube en AGENTS.md.
- Límites: agente de usuario genérico y honesto, sin cookies ni credenciales, sin disfrazarse ni reintentar; si Bing bloquea o pide verificación, el proveedor lo dice y se detiene 30 minutos. Solo imágenes HTTPS de servidores públicos.
- Debe reevaluarse antes de cualquier distribución.

### D-R12-01 · Ajustes es una pantalla completa (Claude Code, 2026-12-10)

- «Usuario y configuración» y F1 abren la pantalla de Ajustes (categorías a la izquierda, opciones con valor y descripción a la derecha). Las páginas del menú que contenían los ajustes (Usuarios, Interfaces, Recursos gráficos, Sistema) se retiran del menú. Las pantallas y ventanas que se abren desde Ajustes vuelven a su opción; Atrás sale al menú donde estaba o, desde F1, a la interfaz.

### D-R12-02 · Valores simples en el sitio (Claude Code, 2026-12-10)

- Tamaño del texto, alto contraste, reducir movimiento, límite de fotogramas, preajuste, idioma e interfaz de inicio cambian con Confirmar al siguiente valor y se guardan al momento, sin ventana; los ajustes compuestos conservan su ventana o pantalla.

### D-R12-03 · Opciones de interfaz en el menú (Claude Code, 2026-12-10)

- Las opciones de la Cuadrícula, el Librero y la XMB siguen en el menú universal, sobre la interfaz a la que afectan; Ajustes › Interfaces las abre allí.

### D-R12-04 · Ajustes rápidos ampliados (Claude Code, 2026-12-10)

- Se añaden Rendimiento gráfico (fotogramas, movimiento, bajo consumo; los perfiles gráficos llegarán en R17) y Energía. La monitorización de rendimiento sigue suspendida (D-R0-02).

### D-R11-01 · El CRT panorámico es el televisor predeterminado (Claude Code, 2026-12-10)

- Cinco modelos (`TelevisionStyles.Ordered`): CRT panorámico 16:9, CRT 4:3, CRT con mueble de madera, LCD y OLED. Los números guardados no cambian; el nuevo modelo es el 4. Los de tubo se encienden desde una línea y se apagan en un punto; los modernos funden. Los efectos se aplican solo al tipo que les corresponde.

### D-R11-02 · Al terminar, el reproductor se queda (Claude Code, 2026-12-10)

- Siguiendo el punto 14 de la especificación, el vídeo terminado deja el reproductor abierto en su último fotograma y la música se reanuda; Confirmar lo vuelve a ver y Atrás lo cierra. Afecta a las tres interfaces.

### D-R11-03 · En la XMB el tráiler es el fondo (Claude Code, 2026-12-10)

- El modo encajado en la zona de presentación de la XMB se sustituye por el vídeo como fondo detrás del menú (`VideoSurface.Background`), con los controles sin panel; la pantalla completa sigue disponible y recordada.

### D-R11-04 · Controles que se ocultan (Claude Code, 2026-12-10)

- Sobre el televisor, el fondo de la XMB y la pantalla completa, los controles desaparecen tras 3 s sin ninguna pulsación ni movimiento (`_lastInputMs`) y vuelven con cualquier entrada. En la ventana flotante se quedan siempre.

### D-R10-01 · Una categoría «Música» con carpetas (Claude Code, 2026-12-10)

- Como en PS3, la XMB tiene una sola categoría «Música» cuyos elementos son las carpetas Bandas sonoras, Álbumes y Playlists. Playlists pone primero las automáticas («Canciones favoritas», «Descargadas»). Atrás sube un nivel: canciones → álbumes o playlists → carpetas.

### D-R10-02 · Dos visualizadores nuevos inspirados en los 2000, sin copiar ninguno (Claude Code, 2026-12-10)

- Remolino (un plasma que se deforma con los graves, a la manera de MilkDrop) y Magnetosfera (órbitas de chispas de luz por banda, a la manera de iTunes) se suman a los seis existentes. Son shaders propios: no reproducen ningún preajuste, nombre ni imagen de esos programas.

### D-R10-03 · El reproductor de PS3 sustituye al «visualizador a pantalla completa» (Claude Code, 2026-12-10)

- Al elegir una canción, a petición o tras inactividad, el menú se aparta y el reproductor (texto e iconos de la XMB, sin paneles) queda sobre el visualizador. La opción «Visualizador a pantalla completa» pasa a ser «Reproductor de música». Con el reproductor abierto, Confirmar pausa en vez de abrir, e izquierda y derecha cambian de canción.

### D-R9-01 · Tres tornamesas integradas, elegidas en el mueble (Claude Code, 2026-12-10)

- `TurntableStyle { Classic, Dj, Retro }` en `MusicPreferences.Turntable` (ajustes JSON de música, sin migración; valor por defecto, clásica). Los tres comparten la disposición del plato y del brazo, así que el disco, la cámara y la animación son iguales en todos. Un paquete con tornamesa propia sigue teniendo prioridad.

### D-R9-02 · La música no espera a la animación (Claude Code, 2026-12-10)

- `ShelfRecords.Play` llama a `LauncherMusic.Play` antes de animar. El disco y el brazo siguen al reproductor (`Follow`): solo un cambio de álbum anima; un cambio de canción no. La aguja baja al asentarse el disco, nunca antes.

### D-R9-03 · Vinilo generado con la paleta de la portada (Claude Code, 2026-12-10)

- Con imagen del disco (`MusicArt.Vinyl`), esta cubre toda la cara del disco. Sin ella, el disco toma un tono oscuro de la paleta de la portada (`CoverPalette`, la misma del reproductor de R8), con surcos generados y una etiqueta con sus colores. Alto contraste: negro y blanco.

### D-R9-04 · Límite de iteraciones de la prueba con mando (Claude Code, 2026-12-10)

- Las esperas de las animaciones de R9 hicieron que la prueba con mando superara las 6000 iteraciones de `--quit-after`: Godot cerraba antes del final con 0xC0000409. El límite pasa a 12000 en `Test.ps1` y `Package.ps1`; el tiempo máximo en minutos no cambia.

### D-R8-01 · La música tiene su propio estilo (Claude Code, 2026-12-10)

- `StyleScope.Music`: fondo `#121214`, texto `#f5f5f7`, acento `#ff5a6e`, paneles `#1d1d20`. `BeginInterface` acepta un estilo opcional; la biblioteca musical lo usa y deja de heredar el de la Cuadrícula (pendiente de R1).

### D-R8-02 · Migración 41: imagen de playlist y origen de cada canción (Claude Code, 2026-12-10)

- `music_playlists.image` guarda la imagen propia (en el almacén de medios; la limpieza la respeta).
- `music_tracks.source` guarda el identificador del vídeo de YouTube; se rellena para las canciones en streaming ya importadas.
- «Descargada» = archivo local con origen conocido (de la canción o del álbum). Las canciones de carpetas locales no cuentan.

### D-R8-03 · Quitar una descarga solo borra archivos propios (Claude Code, 2026-12-10)

- Solo se borra un archivo que esté dentro de la carpeta de descargas del programa y cuyo origen se conozca; la canción vuelve a `youtube:<id>`. Nunca se borra un archivo del usuario fuera de esa carpeta.

### D-R8-04 · Aviso mínimo de cambio de canción (Claude Code, 2026-12-10)

- `ProfilesScreen.Toasts.cs`: tarjeta arriba a la derecha, 5 s, sin foco ni ratón, con fundido (sin él si se reduce el movimiento). No aparece si el reproductor completo está abierto. R16 completará el sistema común de avisos.

### D-R8-05 · Colores del reproductor desde la portada (Claude Code, 2026-12-10)

- `CoverPalette.From`: el fondo sale del color dominante oscurecido; el acento, del color vivo más distinto del dominante, aclarado para leerse. Una portada vacía o transparente da la paleta neutra.

### D-R7-08 · Bloqueo por juego y procedencia de cada imagen (Claude Code, 2026-12-10)

- Migración 40: `game_artwork_locks` y columnas `source_provider`, `source_image`, `source_label` en `game_media`.
- Un juego bloqueado no cambia por la cola de descargas ni por la importación de Steam; las elecciones del usuario en el administrador sí lo cambian.
- La procedencia permite marcar la versión «En uso · tu elección» y explicar de dónde viene la imagen actual.

### D-R13-01 · Buscador global en ventana sobre la interfaz (Claude Code, 2026-12-10)

- El atajo de búsqueda y «Buscar» del menú abren una ventana universal sobre la interfaz, ya no la biblioteca. Busca juegos, álbumes, canciones y aplicaciones sin mayúsculas ni acentos. Elegir un juego reconstruye la interfaz con ese juego seleccionado: la XMB y el Librero buscan la categoría o el estante que lo contiene.

### D-R13-02 · Un solo teclado universal (Claude Code, 2026-12-10)

- `TextEntry` delega en la ventana del teclado de la pantalla (`TextEntry.Host`), así todos los campos usan el mismo teclado PS5. Confirmar copia el texto y emite `TextChanged`; cancelar no toca el campo. Las sugerencias son los títulos, plataformas, álbumes y artistas, salvo que el campo dé las suyas.

### D-R13-03 · Biblioteca y ficha a pantalla completa (Claude Code, 2026-12-10)

- La biblioteca y la ficha del juego pasan a pantallas completas (`BeginInterface`) con el estilo universal. Las acciones de cada juego (recursos, título, metadatos) se mueven de la biblioteca a la ficha. Los nombres de los controles de la ficha se conservan para la regresión.

### D-R13-04 · Iconos del shell de Windows (Claude Code, 2026-12-10)

- El icono de una aplicación externa es el que muestra el Explorador (`SHGetFileInfo` + lista de imágenes del shell), válido para .exe, .lnk, .bat y .url, en un hilo STA propio; se guarda como PNG en la caché con la ruta y la fecha del programa como clave.

### D-R14-01 · Velocidad y tiempo restante medidos, nunca estimados sin datos (Claude Code, 2026-12-10)

- `TransferMeter` mide sobre una ventana de 8 s y no responde hasta medio segundo de muestras; sin tamaño total o con la transferencia parada no hay tiempo restante. La cola lo actualiza mientras escribe y cuenta como recibidos los bytes aún en el búfer del archivo.

### D-R14-02 · Un solo administrador para todas las descargas (Claude Code, 2026-12-10)

- La cola de recursos sigue persistente en la base; las descargas de música y vídeo de YouTube se registran en memoria (`DownloadActivity`) con su token de cancelación, así Descargas las lista y las cancela. Las completadas se muestran durante la sesión (hasta 40 recursos y 30 de YouTube).

### D-R14-03 · Gráficas propias con la paleta validada (Claude Code, 2026-12-10)

- `UniversalChart` dibuja barras, columnas y barra apilada con Godot. Colores categóricos en orden fijo (el color sigue al tipo, nunca a su tamaño), validados sobre el fondo universal; toda cifra también está en texto (leyenda, etiquetas directas, lista «Detalle»).

### D-R14-04 · Estadísticas solo con lo registrado (Claude Code, 2026-12-10)

- Juegos: sesiones con fecha (por plataforma, por mes, más jugados). Música: totales por canción, por eso sin línea temporal. Los meses sin partidas valen cero; las partidas sin duración se cuentan aparte.

### D-R15-01 · Avatares propios y locales, guardados en la base (Claude Code, 2026-12-10)

- Doce avatares dibujados por el programa con sus propios iconos (sin arte de terceros, licencia del proyecto) y la imagen del usuario recortada al centro a 256 px. La imagen se guarda como PNG (máx. 512 KB) en `profiles.avatar_image` para que viaje con los respaldos; la clave del predeterminado en `avatar_preset`. Nunca ambos.

### D-R15-02 · Asistente por pasos que conserva el formulario (Claude Code, 2026-12-10)

- Cuatro pasos fijos con las mismas opciones y textos que el formulario anterior, en una pantalla universal; Atrás retrocede un paso y solo sale en el primero. El perfil nuevo solo pide sus datos (sin Metadatos ni Restaurar), como en R2.

### D-R15-03 · Tutoriales que esperan la acción real y nunca inician un juego (Claude Code, 2026-12-10)

- El tutorial deja pasar movimientos y atajos a la interfaz (sus ventanas se abren de verdad) y se oculta mientras hay una ventana, el menú o la inspección; Confirmar lo consume siempre, para no iniciar un juego durante el tutorial. Atrás lo omite y lo marca como visto. El ratón, que no tiene esos botones, usa «Siguiente» y «Omitir tutorial» (sin foco de mando).

### D-R17-01 · Ajustes gráficos del equipo, aplicados al vuelo (Claude Code, 2026-12-10)

- Los perfiles y opciones gráficas se guardan una vez por equipo (`graphics_preferences`), no por perfil de usuario. Se aplican al momento a toda vista y escena 3D, también a las que se crean después, recordando lo que cada escena quería (una luz con sombra, el interruptor de sombras del Librero) para que el perfil solo pueda quitar, nunca añadir efectos que la escena no tenía.

### D-R17-02 · Carátulas del Librero en segundo plano, sin sustituto transparente (Claude Code, 2026-12-10)

- La caja se dibuja sin cara hasta que llega su carátula y entonces recibe un material opaco normal, sin redibujar la vista. Un sustituto transparente provocó al medir un bloqueo de 1,4 s la primera vez (una variante de shader nueva), y redibujar la vista en cada llegada empeoraba la navegación con 5000 juegos.

### D-R17-03 · No forzar los valores del motor que ya son «alto» (Claude Code, 2026-12-10)

- El atlas de sombras direccionales (4096) y el filtro suave bajo son los valores de Godot y se usan para «alto»; solo se cambian para otro perfil, porque fijarlos reserva memoria de vídeo incluso donde nada proyecta sombra (medido: 40–70 MB en la Cuadrícula y la XMB). El atlas de sombras de posición conserva el valor de cada vista: ninguna escena tiene luces de posición con sombra.

### D-R16-01 · Una fuente de audio a la vez (Claude Code, 2026-12-10)

- `AudioPriority`: juego en curso > tráiler > música (álbumes y bandas sonoras) > música ambiental. La ambiental solo suena sobre una interfaz en primer plano y con nada más sonando; los sonidos de la interfaz son cortos y nunca esperan. Las notificaciones nunca suenan.

### D-R16-02 · Volumen por categoría con buses propios (Claude Code, 2026-12-10)

- Buses `Interface` y `Ambient` (además de `Music` y `Video`). Los volúmenes nuevos viven en `sound_preferences` por perfil; los de música y tráilers siguen en sus preferencias de siempre. La música de los juegos se aplica como ganancia extra sobre el volumen de la música cuando suena una banda sonora.

### D-R16-03 · Sonidos de la interfaz activa en el menú y las ventanas (Claude Code, 2026-12-10)

- Sobre la Cuadrícula y la XMB suena su propio código (sin cambios); sobre el Librero, su juego discreto; con el menú o una ventana abiertos, el juego de la interfaz activa; sin interfaz, uno neutro. Los juegos «Suave» y «Personalizado» se aplican a todos; los originales de PS3 importados mandan en la XMB.

### D-R16-04 · Arranque sin esperas y notificaciones sin historial (Claude Code, 2026-12-10)

- El logotipo es una animación de ≈1,5 s encima de la primera pantalla, que se construye a la vez; nunca se espera a la carga. Las notificaciones son de la sesión: hasta tres, 5 s, y las que llegan durante un juego se descartan.

### D-R18-01 · Explorador de archivos propio, no emergente (Claude Code, 2026-12-10)

- Sustituye a todos los `FileDialog` de Godot. Es una ventana universal, pero no emergente (`PopupWindow = false`, como las ventanas a pantalla completa), porque una ventana emergente de Godot se cierra sola con Atrás antes de que la ventana reciba la pulsación, y Atrás debe subir un nivel. Guardar sobre un archivo existente pide una segunda pulsación; la ruta se acorta por el principio para que se lea la carpeta actual.

### D-R18-02 · Pruebas de R18 según D-PLAN-03 (Claude Code, 2026-12-10)

- R18 §11 lista `-Desktop`, la batería completa y los scripts reales, pero AGENTS.md (recordatorio del usuario del 2026-12-10) manda que en las fases R solo se ejecuten si el usuario lo pide. Se ejecutaron las pruebas de lo tocado y las comprobaciones del portable; las demás quedan como P-R18-02, a la espera de su indicación.

### D-R18-03 · Los cambios de diseño no especificados se dejan al usuario (Claude Code, 2026-12-10)

- Las correcciones de R18 se limitan a fallos claros (explorador, Librero vacío, avisos). Los pendientes que cambian un comportamiento acordado o necesitan datos nuevos (P-R3-03, P-R3-04, P-R3-05, P-R13-04, P-R14-01, P-R14-02) se presentan al usuario en P-R18-03, sin cambiarlos.
