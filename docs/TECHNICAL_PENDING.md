# Validaciones y bloqueos
- **Etapa de rediseño (desde el 2026-12-08):** los pendientes del rediseño están en [redesign/REDESIGN_PENDING.md](redesign/REDESIGN_PENDING.md). Los de esta lista siguen vigentes; los del contenido comunitario quedan en pausa mientras esté suspendido. Desde R1 los datos de desarrollo viven en `user-data/` (ver [redesign/R1.md](redesign/R1.md)). Desde R2 la versión instalada guarda sus datos en `%LOCALAPPDATA%\Project Launcher` (ver [redesign/R2.md](redesign/R2.md)); los pendientes nuevos de R2 son P-R2-01 a P-R2-06 y los de R3, P-R3-01 a P-R3-06.
- Revisión del 2026-12-05: el usuario confirmó la solicitud de embed oculto y descargas para el uso personal y señaló Bookshelf como referencia. Las políticas oficiales siguen delimitando lo que ofrece la integración oficial y deben contabilizarse al evaluar una distribución posterior. Validar por separado la reproducción y la persistencia offline de Project Launcher en las fases 8 y 9. [Políticas de servicios de API de YouTube](https://developers.google.com/youtube/terms/developer-policies)
- YouTube música de fondo y biblioteca: usuario desea audio streaming sin embed visible, y biblioteca con descarga offline por pista/álbum. API oficial no ofrece solución general compatible para ocultar reproductor/separar audio o descargar para reproducción externa. Investigar métodos autorizados; no eludir restricciones. Mantener requisito bloqueado si no existe opción, consultar antes de cambiarlo. Visualizadores reactivos a audio YouTube sujetos a permisos y viabilidad. Videos: offline mismo bloqueo; TV 3D con reproductor oficial y efectos requiere prototipo compatible, no cubrir controles ni alterar reproductor indebidamente. Importación playlists/búsqueda sujetas a API, cuotas, credenciales. No presentar integración como disponible hasta validar.
- Validar APIs de tiendas, metadatos y multimedia, autenticación, cuotas, derechos de uso/redistribución, disponibilidad de arte regional y especial. No asumir todas soportadas.
- Epic instalado se verificó con los manifiestos JSON `.item` del equipo. Queda verificar otros formatos del cliente y el catálogo poseído. [Variantes de manifiestos de Epic](https://github.com/PhilipK/BoilR/issues/641)
- El usuario confirmó que solo dispone de juegos instalados de Steam y Epic para pruebas en este equipo. La prueba de otras tiendas requiere una instalación representativa. Para verificar juegos poseídos, Steam documenta `GetOwnedGames` con una clave de API y el SteamID de una cuenta con datos accesibles. Epic documenta comprobación de propiedad por artículo o sandbox del producto. Sigue pendiente una vía autorizada para enumerar la biblioteca completa de una cuenta de Epic. [Steamworks GetOwnedGames](https://partner.steamgames.com/doc/webapi/IPlayerService#GetOwnedGames) · [API de propiedad de Epic](https://dev.epicgames.com/docs/web-api-ref/ecom-web-apis)
- Lanzamiento (fase 3): el usuario confirmó con juegos reales de Steam y Epic el lanzamiento, la suspensión del renderizado y el retorno. Falta probar la instalación de un juego no instalado, sobre todo el URI de instalación de Epic, que no está documentado oficialmente. Un juego que se instala fuera de su carpeta registrada o que delega en procesos de otra carpeta quedará sin duración medida.
- RetroAchievements notificaciones en tiempo real y detección de sesiones de tiendas/cloud/emuladores requieren pruebas.
- Godot/.NET versiones, LibVLC/WebView2/PDFium, render 3D y compatibilidad, licencias y empaquetado; comprobar en Windows 10/11.
- La optimización del archivo fuente debe conservar los elementos que definen su presentación, incluidos perfiles de color y metadatos. Para PNG se identificó la recompresión de los bloques de datos de imagen como vía a evaluar con archivos de prueba con ICC, transparencia y animación. La caché de vistas reducidas es independiente. [Especificación PNG del W3C](https://www.w3.org/TR/png-3/#11iCCP)
- La compresión interna Brotli funciona sin depender del atributo de compresión de Windows. Se verificó usando el modo portátil en NTFS. Las unidades disponibles en el equipo son NTFS y la prueba con una unidad exFAT real sigue pendiente. [Compresión por archivo en Windows](https://learn.microsoft.com/en-us/windows/win32/fileio/compression-attribute)
- La primera prueba OpenGL de Librero, ejecutada a la vez que la exportación, quedó detenida. La repetición aislada completó toda la regresión en la RX 6600. Queda medir el primer render en caché fría y en otras GPU. [Compilación de shaders en Godot 4.6](https://docs.godotengine.org/en/4.6/tutorials/performance/pipeline_compilations.html)
- Contenido comunitario (fase 11), resuelto el 2026-12-07; detalle en PHASE_11. Queda:
  - Calidad artística de los modelos oficiales: mejorada en la fase 12 (biseles, PBR y detalles, paquete 1.1.0), pero siguen generados por código. Si se quieren modelos esculpidos, habrá que hacerlos a mano con una herramienta externa y licencia compatible.
- GPU AMD: una ejecución en escritorio de la regresión (fase 11) terminó con «Vulkan device was lost» (fallo de lectura de la GPU, `VK_EXT_device_fault`) durante la comprobación de Windows, sin relación con el código de esa parte. La repetición pasó completa. Se suma al cierre con 0xC0000409 del mismo controlador.
- ~~Restauración de respaldo intermitente~~: corregida en R2. La causa era «database is locked» cuando otra conexión leía durante la copia. `LauncherBackups.CopyWhenFree` reintenta; ver P-R0-06 en `redesign/REDESIGN_PENDING.md`.
- Windows (fase 10), resuelto el 2026-12-07; detalle en PHASE_10. Queda:
  - Windows 10.
  - El volumen por aplicación en Windows estable (en Insider 26300 Windows no lo ofrece).
  - La clave y el canal de publicación de actualizaciones, que dependen de la decisión de publicar.
- Calidad de modelos automatizados, medidas físicas verificadas, formatos especiales y licencias. La geometría del Librero con cajas altas está resuelta (altura común según la caja más alta, probada con la Big Box). El usuario validó el Librero en pantalla completa el 2026-12-07.
- Licencia de código abierto y dependencias, nombre final, canal de distribución y firma de releases pendientes; no publicar sin autorización.
- Propuestas no confirmadas: detalles de filtros, mapeo exacto, visuales/animaciones, alcance de controles por perfil, pausa musical al lanzar juego, detalles de iluminación, campos opcionales y métricas de rendimiento. Resolver técnicamente si no altera experiencia; consultar cuando corresponda.
- F5-07 pasó compilación, regresión de escritorio y portable con Windows.Data.Pdf. Queda la prueba de hardware en una instalación separada de Windows 10 1809.
- Medidas físicas (F5-09): ya no bloquean y están clasificadas con fuente. Siguen aproximadas la jewel multidisco, la GameCube de América y Europa, el Blu-ray de PS4, PS5 y Xbox (Wikipedia no da medida propia), la PS3 (caja de repuesto), las SteelBook (steelbook.com no publica medidas), la caja de N64, la long box de PS1 (deducida de una vitrina), la jewel PAL de PS1 (psxpaldb se contradice: 142 × 129 × 17 frente a 142 × 125 × 10; Wikipedia da 18 mm de grosor) y la Big Box de PC (generalstaff.org devolvió 403; el tamaño varía por editor). Pasarán a verificadas con mediciones reales del usuario o fuentes concluyentes. Variantes no modeladas por falta de evidencia: caja negra de juegos exclusivos de New 3DS en Europa (14 mm) y cajas multidisco PAL de PS1 de más de dos discos.
- Modelos GLB artísticos (F5-08): el cargador, el PBR y las animaciones están verificados con un modelo propio. Faltan modelos de calidad artística con licencia compatible y evaluar su calidad, junto con los paquetes comunitarios seguros (fases 11 y 12).

- XMB (fase 7):
  - La categoría de vídeo quedó resuelta en la fase 9. La música quedó resuelta en la fase 8, incluidos FLAC, M4A y AAC.
  - Falta la validación visual del usuario de la presentación 3D y de las ondas en pantalla completa: las capturas automáticas son de 640 × 360.
- Biblioteca musical (fase 8):
  - **F8-13 y F8-14, YouTube y bandas sonoras: verificados contra YouTube real el 2026-12-07** (`scripts/YouTubeLive.ps1`, sin ventana, en escritorio y en el portable; detalle en PHASE_8). Queda:
    - **Interfaz de búsqueda frente a YouTube real:** la pantalla de bandas sonoras (escribir, elegir, vista previa, confirmar, cancelar) se probó con mando, teclado y ratón contra un proveedor simulado en la regresión. Contra YouTube real se probaron con el código del launcher la búsqueda, la vista previa, la importación y la asociación, pero no pulsando esa pantalla. Prueba manual sugerida: ficha de un juego › Bandas sonoras… › Buscar.
    - **Windows 10:** todo se verificó en Windows 11. yt-dlp, Deno y LibVLC declaran compatibilidad con Windows 10 x64; falta probarlo en un equipo real.
    - **Riesgos que persisten:** YouTube cambia con frecuencia, y yt-dlp y Deno se actualizan con sus botones. Los enlaces de audio caducan (se resuelven de nuevo) y rechazan peticiones durante ~1 s tras resolverse (se reintenta). La búsqueda de álbumes de YouTube Music lee cada álbum (unos 3 s cada uno, de tres en tres), así que una búsqueda tarda entre 10 y 20 s.
    - **La marca «oficial»** es una heurística con evidencia (álbum `OLAK5uy_` con canales «- Topic» o del artista). Un lanzamiento oficial puede ser un arreglo de otro artista; se señala como versión alternativa, pero puede haber falsos negativos.
  - **Antes de una distribución pública (legal y licencias):**
    - El streaming sin reproductor visible y las descargas contradicen los Términos de Servicio de YouTube y las políticas de su API. El usuario los autorizó para uso personal; para publicar hay que reevaluarlos o desactivarlos.
    - Los derechos del contenido son del titular. El launcher no debe animar a descargar música protegida. Las bandas sonoras comerciales solo se usaron como búsqueda en las pruebas.
    - yt-dlp (Unlicense) y Deno (MIT) no se incluyen en el paquete: se descargan bajo petición de sus repositorios oficiales y se verifican con SHA-256. Si algún día se incluyeran, habría que añadir sus avisos de licencia. LibVLC (LGPL 2.1+) ya se distribuye en el portable y su cumplimiento debe revisarse junto con la licencia del proyecto.
    - Los avisos de licencia de terceros deberán reunirse en un archivo de créditos antes de publicar.
  - **Fallo del controlador AMD al salir (desde el 2026-12-07):** Godot termina a veces con 0xC0000409 en `amdxx64.dll` (RX 6600, controlador 32.0.21045.29003) después de completar la regresión de mando. Se reprodujo en el commit 9fa358a sin cambios, así que no es una regresión del código. Probablemente lo provoca la renderización de PDF de Windows, que usa Direct3D incluso sin ventana. `Test.ps1` y, desde la fase 12, `Package.ps1` lo muestran como advertencia solo si la prueba ya escribió `PROJECT_LAUNCHER_CONTROLLER_OK`. El 2026-12-07 pasó a ocurrir en todas las ejecuciones del portable, también con el portable anterior `dfb71b9c`, que antes salía limpio. Liberar las instancias de LibVLC antes de salir no lo evitó, así que el cambio se retiró. Hay que investigarlo si aparece al cerrar el launcher en uso normal. **R18 (2026-12-10):** el mismo desplazamiento falla también en `testhost.exe` (pruebas .NET, sin Godot); los arranques y cierres reales con ventana salen limpios con Vulkan y D3D12; desactivar la decodificación por hardware de LibVLC no lo evita. Detalle en `docs/redesign/R18.md` («0xC0000409») y P-R18-01.
  - **Modelos de la tornamesa:** los oficiales o comunitarios llegarán con los paquetes de la fase 11.
  - **Descarga automática de arte y metadatos musicales:** pendiente de un proveedor con licencia o credenciales (por ejemplo, MusicBrainz y Cover Art Archive), que habrá que evaluar.
  - **Validación visual del usuario:** el mueble de vinilos, la tornamesa animada y los visualizadores en pantalla completa.

- Vídeos (fase 9), verificados el 2026-12-07 con pruebas automáticas, la regresión de mando y YouTube real (detalle en PHASE_9). Queda:
  - **Validación visual del usuario en pantalla completa:** los cuatro estilos del TV y sus efectos (curvatura, líneas de barrido, fósforo, aspecto y encendido), el reproductor en ventana y el vídeo integrado en la XMB. Las capturas automáticas son pequeñas.
  - **Modelos GLB del TV**, oficiales o de la comunidad: con los recursos de la fase 11.
  - **Windows 10:** todo se verificó en Windows 11.
  - **Calidad:** el streaming pide H.264. Si un vídeo no lo ofrece en la altura pedida, se usa otro códec que LibVLC también decodifica (VP9 o AV1), con más carga de CPU. La reproducción de AV1 a 1080p no se probó en equipos lentos.
  - **Los archivos locales se refieren sin copiarse:** si se mueven, el vídeo avisa de que falta y se puede quitar.
  - **Antes de una distribución pública:** el reproductor propio sustituye al oficial de YouTube, y la descarga de vídeos para uso personal van contra los términos del servicio. Hay que reevaluarlas, junto con los derechos del contenido.

- Fase 12 (pulido, accesibilidad, rendimiento e instalador), cerrada el 2026-12-07; detalle en PHASE_12. Queda:
  - **Desinstalación interactiva:** la pregunta de si borrar los datos no se probó automáticamente; solo los modos silenciosos (conservar y `/DELETEDATA`).
  - **Lectores de pantalla:** los nombres accesibles se auditan en la regresión, pero no se probó Narrador ni NVDA con una persona.
  - **Rendimiento en otros equipos:** solo se midió en esta máquina (Ryzen 7 5700X y RX 6600). No hay medidas en GPU integradas ni en equipos lentos.
  - **Antes de publicar:**
    - la licencia propia del proyecto;
    - la firma del ejecutable y del instalador;
    - el canal y la clave de actualizaciones;
    - el inventario de los plugins de LibVLC incluidos (algunos módulos de VLC son GPL);
    - la revisión legal de YouTube.

## Rediseño: aclaraciones de la planificación R5–R18 (2026-12-09)

Las aclaraciones y contradicciones detectadas al planificar R5–R18 (P-PLAN-01 a 07) están en [redesign/REDESIGN_PENDING.md](redesign/REDESIGN_PENDING.md). P-PLAN-04 (sonidos originales de PS3) quedó resuelta por el usuario (D-PLAN-02); ninguna otra lo necesita.

## Rediseño: R5 (2026-12-09)

Los pendientes P-R5-01 a P-R5-04 están en [redesign/REDESIGN_PENDING.md](redesign/REDESIGN_PENDING.md). Ninguno bloquea ni necesita al usuario.
