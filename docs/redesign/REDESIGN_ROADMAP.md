# Hoja de ruta del rediseño visual (R0–R18)

Etapa iniciada el 2026-12-08, independiente de las fases originales 0–12 ([ROADMAP.md](../ROADMAP.md)). Las fases originales no se renumeran ni se reabren: sus pendientes siguen en [TECHNICAL_PENDING.md](../TECHNICAL_PENDING.md) y se atienden aquí cuando una fase R los toque.

## Reglas de la etapa

- Cada fase empieza solo con la autorización del usuario. Desde el 2026-12-09 todas las especificaciones están en `R5.md`–`R18.md`, y «Continúa con la siguiente fase» autoriza la primera fase pendiente (protocolo en REDESIGN_MASTER, sección 2 ter). Al terminarla, el agente se detiene.
- Desde R5, como máximo cinco capturas por fase.
- Cada fase tiene su documento `docs/redesign/R<n>.md` desde que empieza, con objetivos, cambios, pruebas, resultados y criterios de finalización.
- Las especificaciones aprobadas se incorporan a [REDESIGN_MASTER.md](REDESIGN_MASTER.md). Las decisiones, a [REDESIGN_DECISIONS.md](REDESIGN_DECISIONS.md).
- Las funcionalidades existentes se conservan salvo autorización expresa. El contenido comunitario y la monitorización de rendimiento siguen suspendidos.
- Cada cambio de interfaz mantiene la regresión con mando de `ProfilesScreen.Smoke.cs`, funciona desde Cuadrícula, Librero y XMB, y tiene textos en español e inglés.
- Ninguna función se declara verificada sin build y pruebas en Windows.

## Fases

| Fase | Título | Estado | Documento |
| --- | --- | --- | --- |
| R0 | Auditoría, respaldo y preparación del rediseño | Cerrada (2026-12-08) | [R0.md](R0.md) |
| R1 | Estructura visual general y navegación | Cerrada y aprobada por el usuario (2026-12-08) | [R1.md](R1.md) |
| R2 | Menú universal y ventanas flotantes | Cerrada y aprobada por el usuario (2026-12-08) | [R2.md](R2.md) |
| R3 | Cuadrícula iiSU | Cerrada y aprobada por el usuario (2026-12-08) | [R3.md](R3.md) |
| R4 | Cajas, discos, cartuchos y manuales | Cerrada y aprobada por el usuario (2026-12-09), con R4.1 y R4.2 | [R4.md](R4.md), [R4.1.md](R4.1.md), [R4.2-PS1.md](R4.2-PS1.md), [R4.2-formats.md](R4.2-formats.md) |
| R5 | Librero 3D y habitación | Implementada, pendiente de la revisión del usuario | [R5.md](R5.md) |
| R6 | Interfaz XMB de PlayStation 3 | Implementada, pendiente de la revisión del usuario | [R6.md](R6.md) |
| R7 | Administrador de recursos gráficos y variantes físicas | Revisada tras los comentarios del usuario (pantalla completa, LaunchBox, Bing), pendiente de su validación | [R7.md](R7.md) |
| R8 | Biblioteca musical de la Cuadrícula | Implementada, pendiente de la revisión del usuario | [R8.md](R8.md) |
| R9 | Vinilos, mobiliario musical y tornamesa | Implementada, pendiente de la revisión del usuario | [R9.md](R9.md) |
| R10 | Música y visualizadores de la XMB | Implementada, pendiente de la revisión del usuario | [R10.md](R10.md) |
| R11 | Televisor y tráilers | Implementada, pendiente de la revisión del usuario | [R11.md](R11.md) |
| R12 | Configuración y opciones | Implementada, pendiente de la revisión del usuario | [R12.md](R12.md) |
| R13 | Buscador, teclado virtual y gestión de biblioteca | Implementada, pendiente de la revisión del usuario | [R13.md](R13.md) |
| R14 | Descargas, almacenamiento y estadísticas | Implementada, pendiente de la revisión del usuario | [R14.md](R14.md) |
| R15 | Perfiles, asistente y tutoriales | Implementada, pendiente de la revisión del usuario | [R15.md](R15.md) |
| R16 | Animaciones, sonidos y notificaciones | Implementada, pendiente de la revisión del usuario | [R16.md](R16.md) |
| R17 | Calidad gráfica y optimización | Implementada, pendiente de la revisión del usuario | [R17.md](R17.md) |
| R18 | Pruebas finales y correcciones visuales | Implementada, pendiente de la revisión del usuario | [R18.md](R18.md) |

## Preparación técnica asociada a cada fase (propuesta de R0)

Son trabajos técnicos que la auditoría ([REDESIGN_AUDIT.md](REDESIGN_AUDIT.md), «Refactorización necesaria») sitúa en la fase donde se necesitan. No son decisiones de diseño: el aspecto lo fijarán las especificaciones del usuario.

| Fase | Preparación técnica prevista |
| --- | --- |
| R1 | Raíz a pantalla completa en lugar del `CenterContainer`; capa de navegación común que sustituya a la barra superior (ejecutar, inspeccionar, buscar, opciones, menú universal); base del sistema de temas. |
| R2 | Componentes universales con el tema de los menús: ventana flotante, confirmación, lista y teclado. |
| R3, R5, R6 | Extraer cada interfaz a su propio nodo o clase con su estado, sobre los servicios compartidos del núcleo. |
| R4 | Modelos de caja, disco, cartucho y manual; contrato GLB vigente (PHASE_11). |
| R7 | Pendientes de recursos: prioridad regional fuera de Steam; prueba real de SteamGridDB y Discogs cuando el usuario introduzca sus claves (P-R7-01). |
| R13 | Buscador global accesible desde las tres interfaces. |
| R16 | Sistema común de notificaciones y sonidos por interfaz. |
| R17 | Mejoras medidas: carga asíncrona de carátulas del Librero, apertura con 5000 juegos y cambio de página de la Cuadrícula, con `scripts/Benchmark.ps1`. |
