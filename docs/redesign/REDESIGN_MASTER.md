# Especificación maestra del rediseño visual

Documento maestro de la etapa de rediseño (R0–R18), iniciada el 2026-12-08. Reúne los requisitos generales aprobados por el usuario y, cuando cada fase empiece, sus especificaciones detalladas.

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

20. Las especificaciones detalladas de cada fase las proporcionará el usuario más adelante.

## 3. Especificaciones por fase

Se añadirán aquí, una sección por fase, cuando el usuario las proporcione.

| Fase | Especificación |
| --- | --- |
| R0 | Auditoría, respaldo y preparación. Detalle en [R0.md](R0.md). |
| R1 | Estructura visual general y navegación (especificación del usuario del 2026-12-08). Resumen abajo; detalle en [R1.md](R1.md). |
| R2–R18 | Pendientes de recibir. |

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
