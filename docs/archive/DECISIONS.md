# Registro inicial de decisiones

> **Etapa de rediseño (desde el 2026-12-08):** las decisiones nuevas se registran en [redesign/REDESIGN_DECISIONS.md](redesign/REDESIGN_DECISIONS.md). Allí constan la suspensión del contenido comunitario (D-R0-01), que deja en pausa las decisiones de la fase 11 de este archivo, y la de la monitorización de rendimiento para el usuario (D-R0-02). En R1 se añadieron la carpeta persistente `user-data` (D-R1-01), los nuevos atajos universales, que sustituyen la asignación de la fase 12 (D-R1-02), y la eliminación de la barra superior (D-R1-03). En R2 se aprobaron la identidad universal inspirada en PS5, el menú lateral de 11 secciones, la eliminación de «Perfiles locales», el regreso sin acción en el nivel principal, la separación del asistente y el selector de perfiles, las nuevas opciones del videojuego, F1 y F2 como atajos alternativos del menú y los datos de la versión instalada en LocalAppData (D-R2-01 a D-R2-09). En R3, la Cuadrícula sigue a iiSU y Cocoon (D-R3-01) con decisiones técnicas sobre su apariencia predeterminada, el icono automático, la superficie dibujada y el orden por columnas en horizontal (D-R3-02 a D-R3-05). Sustituye la cuadrícula de la fase 4 descrita en INTERFACE_GRID.md.

Las especificaciones funcionales de los documentos son la línea base acordada; las opciones señaladas como propuestas o pendientes no son aprobaciones definitivas. Últimas decisiones: nombre provisional (Project Launcher elegido por planificación), uso personal y posible publicación, código abierto, autonomía de Codex salvo necesidad, funcionalidad antes de pulido, ES/EN. Tres interfaces iniciales, biblioteca compartida, varios perfiles locales, modo consola reversible. Modelos por formato físico equivalente, no por consola; distintos formatos propios y ediciones especiales específicas. Soundtracks y álbumes separados incluso en estadísticas, playlists mixtas permitidas. Excluir gameplays. YouTube oculto para música y offline solicitados pero no resueltos; video respeta reproductor oficial. Tecnologías propuestas delegadas a Codex para validación. Licencia de código y distribución exacta pendientes. Registrar nuevas decisiones con fecha, motivo, alcance y archivos afectados; no borrar historial.

## 2026-12-07 · Pulido, accesibilidad, instalador y licencias (fase 12)

- **Atajos (F12-01):**
  - Los seis atajos globales (menú, interfaces, barra y opciones, inspeccionar, música y menú universal) tienen cada uno un botón y una tecla.
  - Lo no personalizado sigue la asignación automática, que esquiva confirmar y volver.
  - Se guardan en `control_shortcuts` (esquema 34) junto a los controles, en una sola operación.
  - Una asignación con conflictos no se guarda: mismo botón o tecla, botón de confirmar o volver, cruceta, hombros y gatillos (los usan las interfaces), o teclas reservadas (flechas, Enter, Esc, Tab, espacio, Retroceso, + y -, Mayús, Ctrl, Alt).
  - Confirmar, volver y la navegación siguen configurándose con la convención y el modo de navegación.
- **Accesibilidad (F12-05):**
  - Todo control interactivo sin nombre accesible toma su tooltip o, si no tiene, la etiqueta que lo precede (en su fila o justo antes).
  - El Librero y la XMB se describen con la selección actual (`AccessibilityDescribedByNodes`).
  - La regresión falla si algún control enfocable visible de una interfaz o de un diálogo abierto queda sin nombre.
- **Cámara del Librero (F12-02):** se desliza 0,25 s con curva sinusoidal hacia el encuadre nuevo. Con Reducir movimiento salta.
- **Modo consola (F12-03):** mientras dura, un temporizador de escena comprueba cada 2 s la barra de tareas y vuelve a ocultarla si Explorer la recupera. Es un temporizador de escena, no un nodo, para no alterar el árbol de la pantalla.
- **Instalador (F12-08):**
  - Inno Setup 6.7.4: versión oficial, con SHA-256 fijado y firma de Pyrsys B.V. Se instala en modo portable en `.tools/innosetup` y solo se usa para compilar.
  - Instalación por usuario y sin administrador en `%LOCALAPPDATA%\Programs\Project Launcher`. Los datos quedan en `data`, junto al ejecutable, igual que en el portable.
  - Actualizar conserva los datos.
  - Desinstalar pregunta (No por defecto) si borrar `data` y `backups`. En modo silencioso se conservan, salvo con `/DELETEDATA`.
  - Mínimo Windows 10 1809, por el lector de PDF.
- **Licencias (F12-09):**
  - `THIRD_PARTY_NOTICES.md` y `licenses/` acompañan al portable y al instalador.
  - Las licencias de Godot y sus componentes las escribe el propio motor (`--write-godot-licenses`), para que coincidan con la versión exportada.
  - yt-dlp y Deno no se incluyen; solo se descargan a petición del usuario.
- **Versión:** 0.12.0 al cerrar la fase 12. La 1.0 queda para cuando se decida publicar.
- **Modelos oficiales (F12-07):**
  - Se generan por código (cajas con biseles reales, materiales PBR, texturas procedurales y detalles) y no con Blender. Así se mantienen reproducibles sin herramientas externas y en dominio público.
  - El paquete oficial pasa a 1.1.0 y se actualiza solo.

## 2026-12-07 · Contenido comunitario (fase 11)

- **Formato:** paquetes locales `.plpack` (ZIP con `manifest.json`), sin tienda ni servidor. La licencia es obligatoria y se muestra con la atribución antes de instalar.
- **Seguridad:**
  - Se valida todo antes de escribir; la extracción es atómica en `<datos>/packages`.
  - Solo se admiten datos: modelos glTF 2.0 sin referencias externas, imágenes reconocidas por su firma y JSON.
  - Nada se ejecuta y el programa no se modifica.
- **Widgets:** solo declarativos, con un fondo y hasta 32 textos, rectángulos o imágenes, y una lista cerrada de valores en vivo. No hay scripts ni expresiones.
  - Se dibujan con controles propios en un `SubViewport` sin entrada.
  - Se guardan como referencia `package:` y siguen al paquete. Las imágenes y decoraciones se copian, así que sobreviven a su desinstalación.
- **Elecciones por ranura:**
  - Modelo por formato, TV, tornamesa, plantilla de caja virtual y plantilla de folleto.
  - Se guardan para todo el equipo, como los paquetes. El restablecimiento olvida las elecciones pero conserva los paquetes.
  - Un modelo fuera de contrato se ignora y se usa el procedural.
- **Contrato de modelos** (PHASE_11):
  - TV: malla `Screen` con UV, escalada al mueble.
  - Tornamesa: `Platter` y `Tonearm`, escalada a 450 mm; el disco cuelga de pivotes sin escala.
  - Cajas: el contrato de la fase 5.
- **Paquete oficial CC0 generado por código:** `--build-official-package` lo crea con el propio ejecutable durante `Package.ps1`, y el launcher lo instala al iniciar si falta o es más nuevo. No incluye recursos de terceros.
- **XMB:** no lleva widgets (decisión de la fase 7). Sí usa los modelos de caja y las plantillas de paquetes en su presentación.
- **Acceso:** «Contenido comunitario» es la décima entrada del menú universal.
- **Versión:** el launcher se identifica como 0.11.0 para la compatibilidad de paquetes y actualizaciones.
Archivos: `CommunityPackages.cs`, `ProfilesScreen.Packages.cs`, `ProfilesScreen.WidgetEditor.cs`, `ProfilesScreen.OfficialPackage.cs` y PHASE_11.

## 2026-12-07 · Integración con Windows (fase 10)

- **Modo consola reversible sin sustituir Explorer:** se ocultan las barras de tareas con `ShowWindow` y nada se escribe en el registro.
  - La restauración tiene tres capas: el cierre, un vigilante en PowerShell (incluido en Windows 10 y 11, sin dependencias nuevas) y el siguiente inicio.
  - `--console` lo activa solo para una sesión.
- **Menú universal (propuesta aceptada para implementar):** se abre con el botón ☰ de la barra, con F6 o con el botón guía.
  - El botón guía puede quedar reservado por la Game Bar de Windows; por eso hay dos accesos más.
  - El botón Inicio sigue abriendo los ajustes del perfil.
- **Energía:** solo se muestran las acciones que Windows declara (`GetPwrCapabilities`). Reiniciar y apagar usan `shutdown.exe`, sin elevación.
  - Siempre se pide confirmación, con Cancelar enfocado, y antes se devuelve el escritorio.
- **Audio:** se cambia el volumen general y el de cada aplicación; el launcher elige su propia salida.
  - El dispositivo predeterminado de Windows no se cambia, porque solo hay una interfaz no documentada (`IPolicyConfig`); se abren los ajustes de sonido.
  - Si Windows no da el volumen de una aplicación, se ofrece su mezclador.
- **Notificaciones (alcance validado):** no hay API pública para activar «No molestar» desde otro programa. El launcher abre la página de notificaciones y no muestra notificaciones propias.
- **Actualizaciones:**
  - Canal firmado con ECDSA P-256, el SHA-256 del paquete y extracción segura.
  - Se aplican al cerrar con un script que conserva `data`, `backups` y `updates` y revierte si falla.
  - Sin clave de publicación ni canal hasta que el usuario decida publicar; mientras tanto, el launcher lo explica y no instala nada.
- **Versión:** el launcher se identifica como 0.10.0 para comparar actualizaciones.
Archivos: `WindowsIntegration.cs`, `SafeArchive.cs`, `LauncherUpdates.cs`, `ProjectLauncher.Windows/*`, `ProfilesScreen.Windows.cs`, `LauncherInput.cs`, `scripts/ConsoleLive.ps1` y PHASE_10.

## 2026-12-07 · Vídeos de la fase 9

El usuario pidió continuar hasta terminar la fase 9. Su autorización de YouTube para uso personal («no me importa si va en contra de las políticas») y la confirmación de las descargas offline del 2026-12-05 se extienden a los vídeos:
- **Reproductor propio, no el oficial:** los vídeos se reproducen con LibVLC a partir de los enlaces que resuelve yt-dlp. La especificación pedía «respetar el reproductor oficial», pero el reproductor incrustado de YouTube no puede dibujarse en el TV 3D con efectos ni integrarse en la XMB. Esto sustituye la nota «video respeta reproductor oficial» del registro inicial, solo para uso personal. Hay que reevaluarlo antes de una distribución pública.
- **Sin FFmpeg:** se pide H.264 con AAC hasta la altura elegida. Si YouTube sirve la imagen y el sonido por separado, se reproducen juntos (`:input-slave`) y se guardan como dos archivos, sin unirlos ni recodificarlos.
- **Calidad automática:** el servidor local mide la velocidad real de cada vídeo por streaming y el siguiente elige 360p, 480p, 720p o 1080p (720p antes de la primera medida). En las preferencias de vídeo se puede fijar una calidad.
- **Gameplays:** se excluyen de toda búsqueda. Un enlace manual que lo parece se añade solo tras una segunda confirmación, porque añadirlo es una elección explícita del usuario.
- **Dónde se reproduce:**
  - Desde la gestión de la ficha: ventana o pantalla completa, según la preferencia de la Cuadrícula.
  - En la XMB, desde su categoría Vídeos u Opciones: integrado.
  - En el Librero, desde el botón Vídeos del panel u Opciones: en el TV.
- **TV del Librero (propuesta por validar):** cuatro estilos dibujados con primitivas y efectos activables. Los modelos GLB oficiales o de la comunidad llegarán con los recursos de la fase 11.
- **Contenido de prueba real:** el tráiler de «Sintel», de Blender Foundation. La película es CC BY 3.0 según su publicación en durian.blender.org; el campo de licencia de YouTube está vacío para ese vídeo.
Archivos: `GameVideos.cs`, `SyntheticVideo.cs`, `YouTubeMusic.cs`, `LauncherDatabase.cs` (esquema 31), `LauncherBackups.cs`, `VlcVideoDecoder.cs`, `LocalStreamProxy.cs`, `RangedHttpStream.cs`, `LauncherVideo.cs`, `LauncherMusic.cs`, `ProfilesScreen.Videos.cs`, `ProfilesScreen.ShelfTelevision.cs`, `ProfilesScreen.Shelf.cs`, `ProfilesScreen.Xmb.cs`, `ProfilesScreen.Grid.cs`, `ProfilesScreen.Metadata.cs` y `ProfilesScreen.YouTubeLive.cs`.

## 2026-12-07 · YouTube con yt-dlp (F8-13)

El usuario indicó: «no me importa si va en contra de las políticas, realízalo». Se implementa F8-13 para uso personal:
- **Importación:** listas, álbumes y vídeos se leen con yt-dlp, sin la YouTube Data API ni credenciales.
- **Reproducción:** streaming de audio por LibVLC, sin reproductor visible.
- **Descargas:** por canción o por álbum, con el mejor audio disponible y sin recodificar.
- **Herramienta:** yt-dlp no se incluye en el paquete. Se descarga cuando el usuario lo pide y se verifica con su suma SHA-256 publicada, como hace Bookshelf con sus binarios.
- **Distribución:** antes de una publicación hay que reevaluar esta función, por las políticas de YouTube y por los derechos del contenido.
Archivos: `YouTubeMusic.cs`, `ProfilesScreen.YouTube.cs`, `LauncherMusic.cs`, `VlcAudioDecoder.cs`, `MusicStore.cs`, PHASE_8, TECHNICAL_PENDING y MUSIC_LIBRARY. La entrada del 2026-12-05 y la nota de la fase 8 quedan como historial.

## 2026-12-07 · Verificación real de YouTube, Deno, FFmpeg y búsqueda de bandas sonoras

El usuario autorizó descargar y ejecutar yt-dlp desde su repositorio oficial para pruebas reales. También autorizó Deno y FFmpeg si hacen falta, siempre que vengan de fuentes oficiales, con integridad comprobada, licencia documentada, compatibles con Windows 10 y 11, sin comprometer el portable e instalables y actualizables desde el programa. Sin credenciales, cookies ni vías para eludir restricciones; con contenido autorizado. Pidió además buscar bandas sonoras por juego sin salir del launcher.
- **Deno:** opcional. Se descarga bajo petición desde la última versión en GitHub (`deno-x86_64-pc-windows-msvc.zip`), se verifica con su `.sha256sum` y se guarda en `<datos>/tools/deno/deno.exe`. yt-dlp lo usa con `--js-runtimes deno:<ruta>`. Sin Deno, yt-dlp avisa pero los formatos de audio siguen disponibles. Licencia MIT.
- **FFmpeg:** no se incorpora. El audio se guarda tal como lo sirve YouTube (`bestaudio`), sin recodificar ni remultiplexar, y LibVLC reproduce Opus/WebM y AAC/M4A.
- **Búsqueda de bandas sonoras:** con yt-dlp, sin clave de API. Se comprobaron sus capacidades reales: la búsqueda de álbumes de YouTube Music devuelve enlaces `MPREb_…` que hay que leer uno a uno (unos 3 s), y la de listas usa el filtro de listas de YouTube. La arquitectura admite otros proveedores (`ISoundtrackProvider`).
- **Contenido «oficial»:** solo con evidencia, según la regla de PHASE_8 (F8-14). Sin evidencia no se marca.
- **Nada se importa ni se descarga sin confirmación del usuario.**
- **Contenido de prueba:** música de Kevin MacLeod con licencia CC BY. De juegos comerciales solo se busca.
- **Streaming:** LibVLC ya no pide los enlaces de YouTube por sí mismo, sino a través de `RangedHttpStream`. Motivo: en las pruebas reales YouTube rechazaba su rango abierto y los enlaces recién resueltos.
Archivos: `YouTubeMusic.cs`, `SoundtrackSearch.cs`, `MusicStore.cs`, `LauncherDatabase.cs` (esquema 30), `RangedHttpStream.cs`, `VlcAudioDecoder.cs`, `ProfilesScreen.YouTube.cs`, `ProfilesScreen.Soundtracks.cs`, `ProfilesScreen.YouTubeLive.cs` y `scripts/YouTubeLive.ps1`.

## 2026-12-05 · YouTube para uso personal

El usuario pide incorporar reproducción con embed oculto y descargas, tomando Bookshelf como referencia. Se mantiene el alcance previo de música y video y se programa el trabajo en las fases 8 y 9. Se localizó el código de Bookshelf y se identificó su asistente de clips locales, que obtiene sus propios binarios y verifica su suma. La viabilidad de ambas funciones en Godot sigue pendiente de prueba. Documentos afectados: MULTIMEDIA.md, MUSIC_LIBRARY.md, VIDEO_PLAYER.md y TECHNICAL_PENDING.md.

## 2026-12-05 · Ajustes y portabilidad

La apariencia pertenece al perfil activo y los controles son compartidos por los perfiles locales. La convención puede cambiarse globalmente. Los respaldos usan SQLite para capturar una copia consistente de la biblioteca, perfiles y ajustes. Los archivos de juegos y multimedia no forman parte del respaldo. El restablecimiento pide confirmación y conserva los respaldos exportados. [Respaldo en línea de Microsoft.Data.Sqlite](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/backup)

## 2026-12-05 · Descargas por perfil

Los perfiles existentes conservan todos los tipos de recurso y empiezan en modo bajo demanda. La descarga anticipada procesa la cola del perfil activo. Al desactivar un tipo, se puede conservar el contenido o retirar las asociaciones sobrantes, respetando lo que utilizan otros perfiles. Los respaldos incluyen las preferencias y los recursos asociados a la biblioteca y excluyen los enlaces y archivos parciales de la cola.

## 2026-12-05 · Fuente inicial de metadatos

Wikidata es la primera fuente conectada. Usa datos estructurados CC0 y consultas públicas con identificación del cliente. Se verificó la ruta REST y de datos enlazados tras recibir un aviso de retraso en Action API. El modo del proveedor es compartido y los perfiles existentes mantienen activación bajo demanda. El primer asistente ofrece búsquedas al importar, con confirmación posterior de cada coincidencia. [Política de acceso a las API de Wikimedia](https://www.mediawiki.org/wiki/Wikimedia_APIs/Access_policy)

Biblioteca local ordena primero por defecto y solo propone fichas guardadas de otros registros con el mismo título normalizado. La plataforma y la edición figuran en cada sugerencia. Activar únicamente Biblioteca local evita las consultas a Wikidata. La migración conserva el modo de búsqueda existente.

## 2026-12-06 · Importación local de Steam

El App ID mantiene la identidad de cada ficha al cambiar de unidad o desinstalar. El importador confirma el tipo de producto con datos locales y no consulta el inventario de la cuenta. La actualización automática se activa desde el flujo de importación y puede desactivarse desde la misma pantalla. Una lectura incompleta conserva las ubicaciones registradas.

## 2026-12-06 · Preferencias de juego por perfil

Favoritos, valoración personal y estado se guardan por perfil local y por registro de juego. La valoración es opcional y usa una escala de 1 a 5. Sin datos personales guardados, el estado inicial es Pendiente. El estado manual se conserva independientemente de los metadatos compartidos y de la disponibilidad de la instalación.

## 2026-12-06 · Prioridad regional del arte

El ajuste global se puede anular por juego, incluso para dejarlo explícitamente sin preferencia. Para Steam se aplican las variantes que identifica el nombre del archivo. Las variantes sin etiqueta sirven como alternativa y el usuario puede seleccionar otra región. Cambiar la preferencia afecta a las próximas búsquedas de arte.

## 2026-12-06 · Continuidad entre agentes y paso a la fase 3

El usuario alterna entre Codex y Claude Code. AGENTS.md pasa a ser la referencia común y CLAUDE.md remite a él. Se añade docs/HANDOFF.md como estado vivo del trabajo, que se actualiza tras cada bloque significativo. Los pendientes de fase 2 dependen de credenciales, instalaciones de otras tiendas, una unidad exFAT o proveedores opcionales, de modo que el desarrollo continúa con la fase 3 y la fase 2 queda abierta solo por esos puntos. Documentos afectados: AGENTS.md, CLAUDE.md, README.md, HANDOFF.md y PHASE_3.md.

## 2026-12-06 · Confirmar lanza el juego en las interfaces

El usuario decidió que Confirmar inicie el juego directamente en Cuadrícula, Librero y XMB, como piden los requisitos de XMB y Librero. La ficha se abre con el botón **Ficha** de la barra superior de cada interfaz y, en Cuadrícula, también desde Opciones. Biblioteca conserva el acceso a la ficha, donde Jugar sigue siendo la primera acción. Documentos afectados: README.md, PHASE_3.md, INTERFACE_GRID.md, INTERFACE_SHELF.md e INTERFACE_XMB.md.

## 2026-12-06 · Decodificador GIF propio

Los requisitos piden un decodificador GIF compatible sin fijar biblioteca, y Godot no lee GIF. Se implementa `GifDecoder` en el núcleo: GIF87a/89a, LZW, paletas global y local, transparencia, entrelazado y los tres métodos de eliminación. Tiene límites de tamaño (4096 px por lado, 256 fotogramas y 128 MB decodificados). El formato es público y sus patentes expiraron, así que no añade dependencias ni licencias que validar. Las pruebas generan GIF con un codificador LZW real. La animación cambia el icono de la celda según la duración de cada fotograma, porque `AnimatedTexture` está marcada como obsoleta en Godot 4.6 con el aviso de que no funciona correctamente. Si un recurso animado futuro necesita otro formato, se evaluará entonces.

## 2026-12-06 · Modelos físicos procedurales primero

La fase 5 empieza con modelos procedurales construidos en código a partir de un catálogo de formatos con medidas reales, en lugar de importar recursos externos. El usuario no modela y todavía no hay paquetes con licencia validada. El contrato de nodos, pivotes y superficies ([PHASE_5.md](PHASE_5.md)) es el mismo que deberán cumplir los GLB/glTF oficiales o comunitarios (F5-08), para que el visor no cambie. La equivalencia entre consolas se decide por formato físico y nunca por nombre; las medidas sin comprobar se muestran como aproximadas.

## 2026-12-06 · Medidas físicas: verificadas, aproximadas y personalizadas (decisión del usuario)

El desarrollo no se detiene por falta de mediciones exactas.
- Se usan medidas verificadas cuando hay una fuente concluyente y, si no la hay, medidas aproximadas razonables.
- Cada medida se clasifica como **verificada**, **aproximada** o **personalizada**. Se registra la fuente y se puede corregir después. Una medida aproximada nunca se marca como verificada.
- Se implementan las variantes regionales y de edición cuando hay evidencia suficiente de que el formato físico es distinto, aunque sus medidas sean aproximadas.
- El usuario puede introducir medidas personalizadas para cajas especiales, Big Box, SteelBook y modelos comunitarios.
- Las plataformas con el mismo formato físico reutilizan el mismo modelo base. Las que tienen diferencias físicas relevantes usan modelos independientes.

## 2026-12-06 · Lector de PDF con Windows.Data.Pdf (decisión del usuario)

El usuario autoriza `Windows.Data.Pdf` como primera opción y los cambios de compilación necesarios, siempre que se mantengan Windows 10 y 11, Godot, las pruebas automáticas y la distribución portable.
- El motor de PDF será modular para poder sustituirlo por PDFium.
- Funcionará sin conexión, integrado en el launcher y sin aplicaciones externas.
- Los manuales PDF, CBZ y en imagen ofrecerán navegación con mando, teclado y ratón, zoom, pantalla completa, cambio de página y recuperación de la última página leída.
- Si `Windows.Data.Pdf` causa incompatibilidades importantes con la arquitectura o la distribución, se usará PDFium, documentando los motivos y sus requisitos de licencia.

## 2026-12-07 · Criterio de clasificación de medidas y animaciones de los GLB (F5-09, F5-08)

Aplicación técnica de la decisión del usuario del 2026-12-06:
- **Verificada:** una referencia publicada da la medida exterior de ese formato concreto, con su URL. Hoy la fuente es la tabla de Wikipedia «Keep case» o el artículo «Optical disc packaging». Es el caso de la jewel de CD, el DVD con la medida de Wii y Wii U, la GameCube japonesa, las DS de América/Japón y de Europa, la 3DS y la Switch.
- **Aproximada:** la medida es una estimación, se deduce de otra, la fuente se contradice o procede de una caja de repuesto. Es el caso de la jewel multidisco, la GameCube de América y Europa, el Blu-ray de PS4, PS5 y Xbox, la PS3, las SteelBook, la caja de N64, la long box de PS1, la jewel PAL de PS1 y la Big Box de PC.
- **Personalizada:** la introduce el usuario por juego (`game_physical_dimensions`, esquema 26) y se aplica sobre el formato elegido o propuesto.
- **Plantilla virtual:** el folleto digital y la caja virtual no tienen equivalente físico. Tienen su propia categoría para no presentarlos nunca como «verificados».
- Las notas de fuente son bilingües porque se muestran en la ficha del formato.
- La 3DS se separa de la DS porque es 3 mm más delgada. La caja europea de DS (20 mm) tiene su propio modelo.
- Un GLB/glTF puede incluir las animaciones `Open` y `Medium<N>Extract`. Si existen, sustituyen al giro y al desplazamiento procedurales: se reproducen hacia delante para abrir o extraer y hacia atrás para cerrar o guardar. Con Reducir movimiento saltan a su estado final.

## 2026-12-07 · Lanzamiento e inspección en el Librero (decisión del usuario)

Resuelve la aparente contradicción entre «Confirmar lanza directamente» y «los juegos físicos del Librero se lanzan abriendo la caja»:
- El Librero tiene un botón para iniciar el juego directamente y otro para inspeccionar la caja. En la inspección se abre la caja, se saca el disco o cartucho y desde ahí se inicia el juego.
- En Cuadrícula y XMB el juego se abre directamente. Como también muestran cajas 3D, tienen la misma inspección, donde al sacar el disco o cartucho se puede iniciar el juego.
- Las dos vías conviven: Confirmar lanza y el botón de inspección (X o F4) abre la caja. Ambas acciones están visibles también como botones para el ratón.

## 2026-12-07 · Librero: escala real, folletos de frente y colecciones compartidas

- El Librero usa la misma escala que la inspección (1 unidad = 100 mm). Cada caja toma las medidas efectivas de su formato, incluidas las personalizadas. Todos los estantes comparten el ancho de la fila físicamente más larga y la altura de la caja más alta, más 35 mm de holgura.
- Las cajas se colocan con el lomo hacia fuera. El folleto digital mide 1,2 mm de grosor y de canto sería casi invisible, así que se coloca de frente mostrando su portada, con su tamaño real.
- Las colecciones con nombre (`UserCollections`) pertenecen al perfil y no a una interfaz: el Librero las muestra como estantes y la XMB las usará como categorías en la fase 7. Son independientes de las carpetas de la Cuadrícula, que retiran sus juegos de la cuadrícula principal.
- Los diálogos del Librero devuelven el foco al mueble. El panel flotante solo captura el ratón en sus botones, para no tapar las cajas vecinas.
- Las texturas propias y los stickers se guardan en el mismo almacén gestionado que las imágenes de la Cuadrícula (`grid-media`), que solo borra los archivos que nada usa.

## 2026-12-07 · XMB: representación, iconos, música y ventana compacta

- **Representación.** Tiene tres valores: la caja o el formato físico asignado al juego (incluida la caja virtual de los juegos digitales), el folleto digital, o solo el fondo y la música. Es global por perfil y cada juego puede tener su excepción. El modelo 3D es exactamente el de la inspección (`BuildPhysicalModel`), para que la presentación y la inspección muestren el mismo objeto.
- **Iconos.** No se incluyen logotipos de consolas, que son marcas de terceros. Cada categoría muestra un icono procedural de su familia: disco, cartucho, portátil u ordenador, deducida del nombre de la plataforma o del medio de su formato físico. Las colecciones usan una estrella (manuales) o un embudo (automáticas).
- **Música.** Se reproducen OGG, MP3 y WAV, que Godot decodifica de forma nativa. FLAC, M4A y AAC quedan en silencio hasta que la fase 8 incorpore su reproducción; el juego no da error.
- **Imagen de fondo propia.** Se muestra estática, con el primer fotograma de un GIF, para no competir con las ondas.
- **Ventana compacta.** Se considera compacta si mide menos de 500 px de alto, escalados por el tamaño del texto. Muestra tres juegos y oculta la pista de controles, porque el tutorial de la XMB ya explica los controles.
- **Regresión.** Su límite de seguridad sube de 2400 a 6000 fotogramas, porque la regresión completa ya dura más de 40 s a 60 fps. Solo la primera presentación espera los 3 s reales; las demás disparan el temporizador en marcha.
- **Imágenes escritas a mano.** En los diálogos de apariencia, una ruta escrita siempre se intenta importar. La casilla «sin imagen propia» solo retira la que ya estaba en uso.

## 2026-12-07 · Biblioteca musical (fase 8)

- **Motor de audio: LibVLC 3.0.24 mediante LibVLCSharp 3.10.2.**
  - Decodifica cualquier formato local a PCM de 44,1 kHz en estéreo, que se envía a un `AudioStreamGenerator` de Godot en el bus `Music`.
  - Así el volumen, la mezcla y el analizador de espectro de los visualizadores siguen dentro de Godot.
  - Solo se copian los binarios nativos de win-x64: 108 MB en el portable.
  - Motivo: Godot solo decodifica OGG, MP3 y WAV, y el requisito pide FLAC, M4A, AAC y otros formatos.
  - Archivos: `ProjectLauncher.Media.Windows`, `LauncherMusic.cs` y `VlcStreamPlayer.cs`.
- **Pausa al jugar.** La propuesta se implementa activada por defecto y se puede desactivar por perfil en «Preferencias de música». Solo se reanuda lo que el launcher pausó.
- **Prioridad.** La biblioteca musical tiene prioridad sobre la música propia de los juegos en la XMB, que entonces no suena.
- **Navegación:**
  - **Librero:** el mueble de vinilos es una zona a la derecha del último juego de cada estante, con la tornamesa encima. En la tornamesa, izquierda y derecha cambian de canción.
  - **XMB:** las categorías de música van después de las de juegos; los álbumes se abren en canciones.
  - **Atajo:** el menú rápido usa F5, o R3; si R3 inspecciona, L3; y si L3 abre la barra, el botón extra.
- **Arte.** Si faltan la portada o el reverso de la funda, se usa el arte del CD. La etiqueta del vinilo nunca lo usa: toma su propio arte o una etiqueta generada con dos colores de la portada.
- **Fundas.** Las fundas del mueble tienen su tamaño real (314 mm y unos 5 mm de canto). Para que se lean, la funda elegida sale girada mostrando su portada.
- **Visualizadores.** Se dibujan con un único shader y se cambian por perfil. Reducir movimiento deja una imagen fija sin seguir el audio.
- **YouTube (F8-13).** Sigue bloqueado según la decisión del 2026-12-05 y TECHNICAL_PENDING: no se implementa ninguna elusión. Se consultará al usuario.
