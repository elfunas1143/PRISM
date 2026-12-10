# Especificación maestra del rediseño visual

Documento maestro de la etapa de rediseño (R0–R18), iniciada el 2026-12-08. Reúne los requisitos generales aprobados por el usuario, la planificación completa de R5 a R18 (entregada el 2026-12-09) y el protocolo para avanzar fase a fase. Cada fase restante tiene su documento `R<n>.md` con objetivo, requisitos, comportamiento, referencias, tareas numeradas (`R<n>-NN`), dependencias, criterios de aceptación, pruebas, estado y pendientes.

**No contiene decisiones de diseño inventadas.** Lo que no figura aquí no está decidido. Si un agente necesita una decisión que falta, la registra en [REDESIGN_PENDING.md](REDESIGN_PENDING.md) y consulta al usuario.

Documentos relacionados: [hoja de ruta](REDESIGN_ROADMAP.md) · [progreso](REDESIGN_PROGRESS.md) · [decisiones](REDESIGN_DECISIONS.md) · [pendientes](REDESIGN_PENDING.md) · [auditoría e inventario de pantallas](REDESIGN_AUDIT.md) · [fase R0](R0.md) · [fase R1](R1.md).

## 1. Objetivo de la etapa

Rediseño visual completo, mejora de la experiencia de usuario y optimización de Project Launcher, conservando las funcionalidades existentes salvo las que el usuario autorice suspender o modificar.

## 2. Requisitos generales aprobados (2026-12-08)

Se documentan en R0 para preparar las fases siguientes. **No se implementan visualmente todavía**, salvo las dos suspensiones autorizadas en R0.

### Estructura y navegación

1. Las tres interfaces principales (Cuadrícula, Librero 3D y XMB) ocupan toda la ventana.
2. No deben parecer aplicaciones insertadas dentro de un recuadro gris.
3. Se elimina la barra superior de navegación de las interfaces principales.
4. Existe un menú universal accesible mediante mando y teclado.
5. Existen accesos directos para ejecutar, inspeccionar, buscar y abrir las opciones del videojuego seleccionado.
6. Se conserva la navegación mediante mando, teclado y ratón.

### Identidad visual

7. Cada interfaz tiene su propia identidad visual, distribución, navegación, animaciones y efectos sonoros.
8. Los menús universales tienen una identidad visual propia inspirada en PlayStation 5.
9. La Cuadrícula se inspira visualmente en iiSU y Cocoon Frontend.
10. El Librero 3D tiene un estilo realista estilizado.
11. La XMB busca una elevada fidelidad visual y funcional respecto a PlayStation 3.

### Funcionamiento compartido

12. Las tres interfaces comparten los mismos sistemas funcionales y datos (biblioteca, base de datos, metadatos, proveedores, ejecución, emuladores, música, tráilers, descargas, almacenamiento, estadísticas, configuraciones y administración de recursos).
13. Son componentes universales, comunes a las tres: menú universal, configuración general, opciones de videojuegos, buscador, teclado virtual, administrador de recursos gráficos, administrador de descargas, ventanas de confirmación, estadísticas y perfiles de usuario.
14. Las modificaciones visuales de una interfaz no alteran innecesariamente el funcionamiento de las demás.

### Conservación

15. Se conservan los idiomas español e inglés.
16. Se conservan las funcionalidades existentes.
17. El usuario no debe reconstruir su biblioteca ni volver a configurar el programa por causa del rediseño.

### Suspensiones

18. El contenido comunitario permanece suspendido (ver REDESIGN_DECISIONS, D-R0-01).
19. La monitorización de rendimiento para el usuario permanece suspendida (D-R0-02).

### Forma de trabajo

20. ~~Las especificaciones detalladas de cada fase las proporcionará el usuario más adelante.~~ Desde el 2026-12-09 están todas en los documentos `R5.md` a `R18.md` (sección 4).

## 2 bis. Requisitos generales vigentes para R5–R18 (2026-12-09)

Se aplican a todas las fases restantes. Completan, sin anular, los de la sección 2.

1. Las interfaces usan todo el espacio de la ventana, sin recuadros grises que las hagan parecer insertadas en otra aplicación y sin barras superiores genéricas de navegación.
2. Cada interfaz tiene su propia identidad visual:
   - la Cuadrícula se inspira en iiSU y Cocoon Frontend;
   - el Librero representa una colección física dentro de una habitación tridimensional;
   - la XMB es lo más fiel posible a la de PlayStation 3;
   - el menú universal tiene el mismo diseño en las tres interfaces.
3. Toda función se puede usar con mando, teclado y ratón cuando corresponda.
4. Se mantienen los botones dedicados para ejecutar, inspeccionar, abrir las opciones del juego, abrir el buscador y abrir el menú universal (atajos de R1), la reasignación de controles y las indicaciones de controles visibles e integradas en cada interfaz.
5. No se eliminan funcionalidades existentes para simplificar el rediseño. Se reutilizan componentes y sistemas existentes cuando convenga.
6. Compatibilidad con Windows 10 y 11; español e inglés; se preservan datos, bibliotecas, configuraciones y recursos.
7. Se prioriza la calidad visual sin comprometer innecesariamente el rendimiento (referencia: Ryzen 7 5700X, RX 6600 8 GB, 16 GB, 1080p a 60 Hz; sin depender solo de ese equipo).
8. **Contenido comunitario suspendido** (D-R0-01, ratificado el 2026-12-09): sus accesos, configuraciones y opciones están ocultos y sus procesos automáticos desactivados. El código se conserva para una posible reactivación. La importación manual de recursos personalizados **no** forma parte de la suspensión y se mantiene.

## 2 ter. Forma de trabajo desde R5 (2026-12-09)

1. **Protocolo «Continúa con la siguiente fase».** Cuando el usuario lo escriba, el agente:
   1. identifica la primera fase de [REDESIGN_ROADMAP.md](REDESIGN_ROADMAP.md) que no esté cerrada ni aprobada (y comprueba en HANDOFF que la anterior fue aprobada);
   2. lee su `R<n>.md` y solo los documentos y el código que sus tareas citan;
   3. revisa el estado real del repositorio (`git status`, `git log`);
   4. implementa sus tareas `R<n>-NN`, compila, ejecuta **las pruebas relacionadas con la fase** (punto 7), corrige regresiones y hace las comprobaciones visuales;
   5. genera como máximo cinco capturas y un portable funcional;
   6. actualiza la documentación (fase, progreso, decisiones, pendientes, HANDOFF) y hace los commits locales, sin push;
   7. entrega un informe y **se detiene** hasta la autorización del usuario.
2. **Sin adelantar fases.** No se implementan fases posteriores, salvo cambios de infraestructura estrictamente necesarios, documentados en la fase que los hace y en la que los aprovechará.
3. **Capturas.** Desde R5, como máximo **cinco capturas por fase**, incluidas las de depuración. Se eligen las más representativas, sin galerías extensas, sin capturar cada estado o variante y sin repetir capturas de fases anteriores salvo necesidad técnica. Se guardan en `docs/redesign/screenshots/R<n>/`. Las capturas no sustituyen a las pruebas funcionales.
4. **Estados honestos.** Una tarea no se marca como hecha con una implementación parcial, una simulación o una prueba insuficiente. Lo que requiera credenciales, permisos, hardware o intervención del usuario se documenta como bloqueado y se sigue con lo independiente.
5. **Documentos al día:** AGENTS.md, CLAUDE.md, HANDOFF.md, PROGRESS.md, DECISIONS.md, TECHNICAL_PENDING.md (con referencias, según la regla de la etapa) y los de `docs/redesign/`.
6. **Economía de tokens sin pérdida de calidad:** documentación del repositorio como memoria, lecturas y búsquedas específicas, salidas de compilación resumidas, reutilización de scripts y componentes. Nunca se omiten requisitos ni las pruebas de lo que se desarrolla.
7. **Pruebas por fase (D-PLAN-03, usuario, 2026-12-09).** No se ejecuta la batería completa en cada fase, solo lo relacionado: build, `Test.ps1 -Filter "<clases de la fase>"` (incluye la regresión con mando sin ventana; `-NoController` si la fase no toca la interfaz), las pruebas reales que pida la fase y el portable con su comprobación al cerrar. `Test.ps1 -Desktop` y la batería .NET completa no se ejecutan durante las fases, aunque la ficha `R<n>.md` las mencione o haya una migración: una migración se cubre con las clases .NET que la tocan (por ejemplo, las de metadatos y copias de seguridad). Solo se ejecutan si el usuario lo pide (recordatorio del usuario, 2026-12-10, en R8). El informe y PROGRESS indican qué se ejecutó.

## 3. Especificaciones por fase

Se añadirán aquí, una sección por fase, cuando el usuario las proporcione.

| Fase | Especificación |
| --- | --- |
| R0 | Auditoría, respaldo y preparación. Detalle en [R0.md](R0.md). |
| R1 | Estructura visual general y navegación (especificación del usuario del 2026-12-08). Resumen abajo; detalle en [R1.md](R1.md). |
| R2 | Menú universal y ventanas flotantes (especificación del usuario del 2026-12-08). Resumen abajo; detalle en [R2.md](R2.md). |
| R3 | Rediseño de la Cuadrícula (especificación del usuario del 2026-12-08). Resumen abajo; detalle en [R3.md](R3.md). |
| R4 | Cajas, discos, cartuchos y manuales. Cerrada y aprobada por el usuario el 2026-12-09 ([R4.md](R4.md), [R4.1.md](R4.1.md), [R4.2-PS1.md](R4.2-PS1.md), [R4.2-formats.md](R4.2-formats.md)). |
| R5 | Librero 3D y habitación: [R5.md](R5.md) |
| R6 | Interfaz XMB de PlayStation 3: [R6.md](R6.md) |
| R7 | Administrador de recursos gráficos y variantes físicas: [R7.md](R7.md) |
| R8 | Biblioteca musical de la Cuadrícula: [R8.md](R8.md) |
| R9 | Vinilos, mobiliario musical y tornamesa: [R9.md](R9.md) |
| R10 | Música y visualizadores de la XMB: [R10.md](R10.md) |
| R11 | Televisor y tráilers: [R11.md](R11.md) |
| R12 | Configuración y opciones: [R12.md](R12.md) |
| R13 | Buscador, teclado virtual y gestión de biblioteca: [R13.md](R13.md) |
| R14 | Descargas, almacenamiento y estadísticas: [R14.md](R14.md) |
| R15 | Perfiles, asistente y tutoriales: [R15.md](R15.md) |
| R16 | Animaciones, sonidos y notificaciones: [R16.md](R16.md) |
| R17 | Calidad gráfica y optimización: [R17.md](R17.md) |
| R18 | Pruebas finales y correcciones visuales: [R18.md](R18.md) |

Las especificaciones de R5 a R18 se recibieron completas el 2026-12-09. Cada `R<n>.md` las recoge íntegramente (sección 2 de cada documento) y las desglosa en tareas. Las contradicciones con requisitos o funciones anteriores y los puntos que necesitan aclaración están en la sección «Aclaraciones» de cada fase y en [REDESIGN_PENDING.md](REDESIGN_PENDING.md) (P-PLAN-*).

### R1 · Estructura visual general y navegación (aprobada el 2026-12-08)

1. **Datos:** carpeta persistente `user-data` en la raíz del proyecto, común a las compilaciones de desarrollo. Migración segura sin borrar los originales. El portable de distribución guarda junto al ejecutable y el instalado en una ubicación de Windows. Las pruebas nunca tocan la biblioteca real (D-R1-01).
2. **Pantalla completa:** las tres interfaces ocupan toda la ventana, sin recuadro gris, márgenes ni fondos genéricos. Cada interfaz controla su fondo y su distribución.
3. **Barra superior:** eliminada sin sustituto permanente. Sus funciones pasan al menú universal y a los atajos (D-R1-03). Se permiten elementos propios de cada interfaz, como el reloj de la futura XMB.
4. **Identidades visuales:** independientes para Cuadrícula (iiSU y Cocoon, R3), Librero (realista estilizado, habitación retro y acogedora, R5), XMB (fiel a PS3, ondas a pantalla completa, R6) y componentes universales (inspirados en PS5, R2).
5. **Temas:** base extensible que separa los cuatro estilos y prepara la personalización avanzada futura.
6. **Atajos universales** (D-R1-02):
   - funcionan en las tres interfaces, con símbolos por dispositivo y asignaciones personalizables;
   - no actúan mientras se escribe ni provocan una doble acción bajo una ventana;
   - las acciones no aplicables se desactivan;
   - un juego no instalado conserva su comportamiento actual.
7. **Buscador:** accesible desde las tres interfaces mediante el atajo, con regreso a la interfaz y la selección. El diseño definitivo corresponde a R13.
8. **Indicaciones de controles:** permanentes y discretas, contextuales y con el estilo de cada interfaz. No forman parte de una barra gris.
9. **Cambio de interfaz:** desde el menú universal, sin reiniciar, conservando música, descargas y configuraciones. El regreso de un juego conserva la interfaz y la selección.
10. **Resoluciones:** de 720p a 4K, ultrapanorámicas, ventana redimensionable, pantalla completa y sin bordes, con escalado automático y sin limitarse a 16:9.
11. **Ventanas universales:** capa común con orden, foco, bloqueo de la interfaz inferior, ventanas secundarias y recuperación del foco.
12. **Refactorización:** incremental de `ProfilesScreen`, sin reescribir sistemas que funcionan.
13. **Fuera de R1:** cualquier diseño definitivo (sección 16 de la especificación).

### R2 · Menú universal y ventanas flotantes (aprobada el 2026-12-08)

1. **Identidad universal** inspirada en PS5, idéntica sobre las tres interfaces:
   - oscura, con transparencias moderadas y fondo oscurecido y desenfocado;
   - bordes redondeados, iconos con texto y selección clara;
   - sin aspecto de Godot predeterminado y sin emojis como iconos (D-R2-01).
2. **Menú universal:**
   - panel lateral derecho del 35 % del ancho (adaptado en ventanas muy pequeñas), a toda la altura;
   - encabezado, desplazamiento e indicaciones propias;
   - la música y las animaciones siguen; la entrada va solo al menú.
3. **11 secciones en orden** (D-R2-02): Cambiar de interfaz, Biblioteca de juegos, Música, Buscar, Opciones de interfaz, Usuario y configuración, Aplicaciones, Ajustes rápidos (Audio, Monitor, Ajustes de Windows), Descargas, Ir al escritorio, Salir y energía.
4. **Submenús:**
   - en el mismo panel, con una pila y la selección restaurada;
   - el regreso desde pantallas completas devuelve al contexto;
   - se recuerda la última opción válida.
5. **«Perfiles locales»:** eliminada como destino de navegación, con sus funciones reubicadas (D-R2-03).
6. **Regresar:** B, Círculo y Esc no hacen nada en el nivel principal; en los demás contextos, regreso contextual (D-R2-04).
7. **Inicio:**
   - asistente solo la primera vez o al repetirlo desde Sistema;
   - en los demás inicios, selector de perfiles sencillo y sin funciones administrativas;
   - un perfil nuevo no repite la configuración global (D-R2-05).
8. **Opciones del videojuego:** ventana centrada con encabezado (imagen, nombre, plataforma, tienda, estado) y 10 acciones del juego; sin opciones generales (D-R2-06).
9. **Organización y representación:** la plataforma real, la tienda y la ejecución quedan separadas de la ubicación visual y de la representación física. El sistema completo de variantes físicas llega en R4/R7.
10. **Ventanas flotantes, confirmaciones y avisos:**
    - comunes, ajustadas al contenido y anidables, sin desenfoques acumulados;
    - en las acciones destructivas, Cancelar va por defecto y hay protección frente a pulsaciones residuales;
    - los avisos muestran los detalles técnicos solo a petición.
11. **Animaciones:**
    - menú: 250 ms al abrir y 200 al cerrar;
    - cambio de submenú: 150 ms;
    - ventanas: 180 ms al abrir y 150 al cerrar;
    - selección: 100 ms;
    - se pueden interrumpir y respetan el movimiento reducido.
12. **Controles:** las asignaciones de R1. F1 y F2 pasan a ser atajos alternativos del menú; nada depende de las paletas (D-R2-07).
13. **Datos de la versión instalada:** en LocalAppData, con un traslado seguro desde instalaciones anteriores. Las copias antiguas se conservan (D-R2-08, D-R2-09).
14. **Fuera de R2:** los diseños definitivos de las interfaces, los ajustes completos, el buscador, el teclado, las descargas, el asistente, el selector, las notificaciones, los sonidos y la optimización (sección 23 de la especificación).

### R3 · Rediseño de la Cuadrícula (recibida el 2026-12-08)

1. **Referencias:** iiSU (principal) y Cocoon Frontend (complementaria), investigadas con capturas reales. No es un simple cambio de colores: se reconstruyen presentación, distribución y navegación.
2. **Principios:** ventana completa, sin recuadros grises ni barra superior permanente, identidad propia, menú universal de R2, indicaciones discretas, sin controles de Godot visibles en el diseño principal.
3. **Distribuciones:** A, presentación superior de altura ajustable (imagen panorámica, logotipo, nombre, metadatos) y cuadrícula inferior; B, cuadrícula completa con el nombre del seleccionado discreto. Se cambia entre ambas sin perder la organización.
4. **Iconos:** cuadrados redondeados, en imagen completa o logotipo sobre fondo (color, degradado o imagen), configurables por juego, sin deformar y sin nombres permanentes. Marcador cuidado si faltan imágenes.
5. **Tamaños:** cinco preestablecidos. Estructura modular con widgets de varias celdas. Adaptación a resolución, ventana, escalado, texto y altura de la presentación.
6. **Navegación:** horizontal, vertical o por páginas; selección siempre visible; repetición al mantener; animaciones interrumpibles; contorno luminoso animado; movimiento reducido.
7. **Fondo:** color, degradado, imagen personalizada o imagen del juego seleccionado.
8. **Organización:** juegos mezclados; ordenación, organización manual, colecciones, carpetas, favoritos y filtros; huecos deliberados persistentes.
9. **Carpetas:** miniaturas, imagen propia o aspecto de consola; apertura expandida, en ventana o a pantalla completa.
10. **Elementos:** juegos, carpetas, widgets y accesos a aplicaciones y música. El contenido comunitario sigue oculto.
11. **Edición:** modo propio con mando, teclado y ratón, visualmente distinto.
12. **Indicadores:** favorito, instalación y progreso; no instalados atenuados con icono de descarga.
13. **Atajos y opciones:** los de R1 y R2; opciones del juego en la ventana de R2.
14. **Tráilers:** en la presentación, en ventana o a pantalla completa; nunca automáticos.
15. **Animaciones y sonidos:** moderados, inspirados en consolas portátiles, con transición de ejecución con logotipo; sonidos originales con volumen y desactivación.
16. **Rendimiento:** objetivo 1080p a 60 FPS en el equipo del usuario (Ryzen 7 5700X, RX 6600, 16 GB); solo se declaran resultados medidos.
17. **Fuera de R3:** cajas, discos y manuales, Librero, XMB, música, tornamesa, televisor y tráilers completos, asistente, selector, pantallas auxiliares completas y contenido comunitario.

