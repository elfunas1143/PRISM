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

- **Portable:** `build/portable-05cd3f05/ProjectLauncher.exe` (2026-12-12, sobre Godot 4.8, que ya no se congela al desconectar el mando, con el lomo de las cajas de plástico plegado al abrirlas y con la ventana de recursos sin carátula completa, interior ni folleto y con la vista previa siempre visible, la caja o folleto de los juegos de PC, sin bloqueo ni GLB visible, PS1 sin long box con la portada de la jewel sobre toda la tapa y las cajas de plástico con esquinas rectas). `Package.ps1` lo exportó y comprobó entero: arranque y regresión con mando superados, con el aviso conocido de 0xC0000409 al salir. El límite de la regresión del portable en el script es de 10 min. Se conservan también `build/portable-287fb5ab` (Godot 4.6.3), `build/portable-65469404` (ventana de recursos y caja o folleto de PC), `build/portable-faf53ba9` (navegación lógica y nuevo asistente), `build/portable-2d68c459` (Ctrl+F y Tab), `build/portable-43647688` (importación de YouTube), `build/portable-f48aa345` (limpieza) y `build/portable-391b7270` (R18).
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
