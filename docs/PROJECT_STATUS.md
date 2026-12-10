# Estado del proyecto

*Actualizado: 2026-12-10.*

## Etapa actual

**Revisión personal, corrección de errores y pulido.** La implementación está cerrada: fases originales 0–12 y rediseño R0–R18. Ya no hay planificación por fases: el usuario usa el programa y comunica errores o cambios, que se tratan como tareas independientes (método en [AGENTS.md](../AGENTS.md)). El aspecto de R5 a R18 todavía no tiene la aprobación visual del usuario.

## Funcionalidades implementadas

- **Tres interfaces** a pantalla completa sobre una biblioteca compartida: Cuadrícula (iiSU/Cocoon), Librero 3D en una habitación (vinilos, tornamesas, televisor) y XMB (ondas, logotipos de consolas, música y visualizadores).
- **Componentes universales:** menú lateral, ajustes a pantalla completa, opciones del juego, buscador, teclado virtual, explorador de archivos con mando, notificaciones y confirmaciones.
- **Biblioteca:** importación de Steam y Epic, juegos y aplicaciones personales, emuladores, colecciones, carpetas, favoritos, estados, metadatos (Wikidata, LaunchBox), edición en lote, sesiones y tiempo de juego.
- **Modelos físicos:** cajas, discos, cartuchos y manuales por consola, inspección 3D con extracción universal, lector de manuales PDF y modelos GLB propios.
- **Recursos gráficos:** administrador con proveedores (Steam, Commons, LaunchBox, MusicBrainz/CAA, Bing; SteamGridDB, Discogs y ScreenScraper con clave), comparación, recorte, edición y almacenamiento deduplicado y comprimido.
- **Música:** biblioteca local y de YouTube (streaming y descargas para uso personal), álbumes, bandas sonoras por juego, playlists automáticas, reproductor a pantalla completa, vinilos y visualizadores.
- **Vídeo:** tráilers locales y de YouTube, televisores con efectos CRT y modernos.
- **Sistema:** descargas, almacenamiento, estadísticas, perfiles con avatares, asistente inicial, tutoriales, sonidos por interfaz, perfiles gráficos, integración con Windows (modo consola, audio, monitores, energía, inicio con Windows), respaldos, portable e instalador.
- **Suspendidos** por decisión del usuario, con el código conservado: contenido comunitario y monitor de rendimiento para el usuario.

## Pendiente de revisión personal

Todas las interfaces de R5 a R18 (P-REV-01) y las decisiones abiertas de diseño (P-R3-03, P-R3-04, P-R13-04, P-R14-01, entre otras). Detalle en [PENDING.md](PENDING.md).

## Última compilación conocida

- **Portable:** `build/portable-21a11a3c/ProjectLauncher.exe` (tras la limpieza del 2026-12-10; mismo comportamiento que R18). Exportado por `Package.ps1`; el arranque pasó y la regresión con mando sobre el portable escribió `PROJECT_LAUNCHER_CONTROLLER_OK` (cierre con 0xC0000409), pero tarda ~115 s y `Package.ps1` la cortó a los 120 s (P-CLN-01); se repitió a mano hasta el final. Se conserva también `build/portable-391b7270` (R18), que tarda lo mismo.
- Las carpetas `data` de los portables anteriores se conservan en `build/portable-*/data` (copias de datos del usuario; D-R2-09).
- Para reproducirla: `Setup.ps1 -ExportTemplates` y `Package.ps1` (SDK y Godot fijados en `.tools/`).

## Estado de las pruebas

- **R18, ejecutadas:** compilación sin errores; pruebas .NET de la fase (33/33); regresión con mando sin ventana completa; Vídeo 36/36, Recursos 13/13, Música 47/47; comprobaciones del portable.
- **No ejecutadas recientemente:** `Test.ps1 -Desktop`, la batería .NET completa, `InstallerTest.ps1`, `YouTubeLive.ps1`, `Benchmark.ps1` (última medición: R17).
- **Nunca probado con hardware real:** mando físico, monitores mayores que 1080p, Windows 10, otras GPU, lector de pantalla. Ver [TESTING.md](TESTING.md).

## Limitaciones relevantes

- Cierre ocasional con 0xC0000409 en el controlador AMD (causa sin confirmar; no afecta a los datos).
- Modelos 3D procedurales (sin modelos artísticos con licencia); medidas físicas en parte aproximadas.
- Proveedores con clave (SteamGridDB, Discogs, ScreenScraper) sin probar con clave real; catálogos completos de tiendas bloqueados.
- YouTube, Bing, logotipos y sonidos originales autorizados solo para uso personal: no publicar sin revisión ([LICENSING.md](LICENSING.md)).
- Sin licencia propia, firma ni canal de actualizaciones decididos.
