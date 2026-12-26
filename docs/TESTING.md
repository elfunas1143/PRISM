# Pruebas

Todas las órdenes se ejecutan desde la raíz con `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/<Script>.ps1` (la política del sistema bloquea los scripts). Redirige la salida desde fuera de PowerShell (`> log 2>&1` en bash), no dentro: una redirección interna convierte los avisos de Godot en errores.

## Reglas

- **Corrección pequeña:** `Build.ps1` + `Test.ps1 -Filter "FullyQualifiedName~<Clase>|…"` (incluye la regresión con mando sin ventana; añade `-NoController` si el cambio no toca la interfaz). Añade una prueba de regresión cuando sea razonable.
- **Cambio en sistemas compartidos** (`ProfilesScreen.cs`, `WindowLayer`, estilos, `LauncherDatabase`, migraciones, entrada): amplía a las clases relacionadas y, si hay riesgo real, a la batería .NET completa (`Test.ps1` sin filtro).
- `Test.ps1 -Desktop` (ventana real, Windows y WebView2), la batería completa, `InstallerTest.ps1`, `YouTubeLive.ps1`, `ProvidersLive.ps1` y `Benchmark.ps1` **solo si el usuario lo pide** o si la corrección afecta directamente a lo que comprueban (D-PLAN-03).
- Portable (`Package.ps1`) una vez al final de un conjunto de correcciones, no por cada cambio.
- Capturas solo para cambios visuales: 1–2 normalmente, máximo 5 por conjunto.
- **Nunca** presentes una prueba simulada (sin ventana, proveedor falso, mando simulado) como prueba real. El informe dice qué se ejecutó y qué no.
- Las pruebas exigen `PROJECT_LAUNCHER_DATA` apuntando a una carpeta temporal (los scripts la crean en `build/`); se niegan a abrir `user-data`. No ejecutes dos instancias sobre `user-data`.

## Órdenes

| Orden | Qué hace |
| --- | --- |
| `Build.ps1 [-Restore]` | Compila la solución (con `-Restore`, restaura los paquetes fijados). |
| `Test.ps1 -Filter "FullyQualifiedName~ShelfTests\|FullyQualifiedName~XmbTests"` | Pruebas .NET que cumplen la expresión de filtro de `dotnet test` (se le añade `Category!=Live`) y la regresión con mando sin ventana. |
| `Test.ps1 -NoController` | Solo las pruebas .NET. |
| `Test.ps1` | Batería .NET completa (excepto `Category=Live`) y regresión sin ventana. |
| `Test.ps1 -Desktop` | Además, regresión en ventana real y comprobación de Windows y WebView2 (`tools/WindowsProbe`). `-ControllerTimeoutMinutes` (30 por defecto) corta un bloqueo. |
| `Package.ps1 [-Public]` | Exporta el portable a `build/portable-<hash>` y comprueba el arranque, el motor, las ilustraciones de los relojes y la regresión con mando. Para GitHub usa `-Public`, que excluye las grabaciones personales y conserva los efectos propios de PRISM. |
| `Installer.ps1` / `InstallerTest.ps1` | Compila el instalador y lo instala, actualiza y desinstala **de verdad** para el usuario. |
| `YouTubeLive.ps1` | Música y vídeo contra YouTube real (contenido CC BY). |
| `ProvidersLive.ps1 [-Filter X]` | Pruebas `Category=Live` contra Commons, MusicBrainz/CAA, LaunchBox (descarga ~110 MB), Bing y respuestas sin clave de SteamGridDB y Discogs. `-Filter MusicArtworkLiveTests`: arte musical real (MusicBrainz/CAA, iTunes, Deezer, TheAudioDB, álbum inexistente y claves incorrectas de Discogs y Fanart.tv); tarda varios minutos si MusicBrainz está saturado. |
| `ConsoleLive.ps1 -Portable <exe>` | Modo consola real (oculta la barra de tareas). |
| `Benchmark.ps1` | Rendimiento con bibliotecas sintéticas de 500 y 5000 juegos; informe en `build/benchmark-*.json` (referencia en `build/r17-baseline`). |
| `GridGallery.ps1` / `PhysicalGallery.ps1 -Set <conjunto>` | Capturas con biblioteca aislada en `build/screenshots/<conjunto>`. Requieren el arte de `build/grid-gallery-art` (lo descarga `GridGallery.ps1`). Conjuntos: `ps1`, `formats`, `shelf`, `xmb`, `xmbredesign` (21 capturas del rediseño de la XMB: juegos, opciones, música, reproductor y tráileres), `resources`, `music`, `records`, `xmbmusic`, `tv`, `settings`, `library`, `downloads`, `profiles`, `sounds`, `graphics`, `final`, `pages`, `editpanels`, `menus`. `PlatformLogoAssets.ps1` vuelve a descargar de Wikimedia Commons los logotipos incluidos de las placas (omite los existentes). |
| `Trailer.ps1 [-Language en] [-Parts grid,shelf,xmb,library,music\|none] [-Voice <audio> -VoiceCut 12.4,13.8]` | Tráiler de lanzamiento (`build/trailer/PRISM-trailer-<idioma>.mp4`, 89 s): graba el programa con el grabador de Godot (`ProfilesScreen.TrailerGallery.cs`, perfil inventado con juegos y álbumes reales) y lo monta al ritmo (`tools/trailer/`). El arte de los juegos de PlayStation 2 se copia de `user-data`, que solo se lee. `-Voice` pone una voz lejana que se desvanece en el logo final; con `-SoundOnly` cambia solo el sonido del vídeo ya montado. Revisa siempre la escena del televisor: el momento (`-Tv`) cambia con cada grabación. |
| `PhysicalGallery.ps1 -Set prisma-readme -Width 1680 -Height 1050` | Capturas del README con perfiles y música inventados (`ReadmeGallery.cs`); con `PRISM_GALLERY_LANGUAGE=en`, las del inglés. Se reducen a 1400 × 875 en JPG en `docs/screenshots` y `docs/screenshots/en`. |
| `PhysicalGallery.ps1 -Set prisma-<grupo>` | Capturas de las pantallas con el aspecto Prisma. Grupos: los `case` de `ProfilesScreen.PrismGallery.cs` (`videos`, `bandas`, `manual`, `asistente`, `ajustes`…). `PRISM_GALLERY_SIZE` (1680x1050), `PRISM_GALLERY_TEXT` (145) y `PRISM_GALLERY_CONTRAST` (1) cambian la ventana, el texto y el contraste. |
| `GridGallery.ps1 -BackgroundBlendOnly` | Dos capturas del degradado en la Cuadrícula con presentación, una con imagen personalizada y otra con el fondo del juego. |
| `GridGallery.ps1 -EditingChangesOnly` | Dos capturas en ventana real, de la vista previa de un widget de imagen y del modo para sacar juegos de una carpeta. |
| `GridGallery.ps1 -WidgetImagesOnly` | Dos capturas en ventana real, de la vista previa de un JPEG de 1920 píxeles y de un SVG transparente. Genera ambos archivos localmente. |
| `GridGallery.ps1 -WidgetClocksOnly` | Dos capturas en ventana real, de los seis relojes digitales y el analógico, y del editor circular. Incluye ejemplos del digital predeterminado en 2 × 1 con y sin fecha y del tipográfico vertical en 12 horas. |
| `GridGallery.ps1 -WidgetScrollOnly` | Dos capturas en ventana real, antes y después de elegir Reloj analógico con el panel desplazado. Comprueba la posición y el foco al cambiar de tarjeta, estilo, variante y alcance del tiempo jugado. |
| `GridGallery.ps1 -AnalogClocksOnly` | Dos capturas en ventana real, de los 16 diseños analógicos y del editor Glassmorphism. Permite revisar los marcos de Glassmorphism y Holográfico y comprueba que se retiró el tic-tac. |
| `GridGallery.ps1 -ClockThemesOnly` | Tres capturas en ventana real de Hora oscura, Niebla y Joya preciosa en ambos tipos de reloj y del editor Linterna. Los digitales usan 12 horas y Calendario SEES ocupa 2 × 1. Comprueba que se retiró la estática de radio. |
| `GridGallery.ps1 -ClockCharactersOnly` | Dos capturas en ventana real y comprobación de las cinco texturas transparentes de `build/personal-clock-art`, los controles de Biboo y el ajuste de la vista previa en cada tamaño del widget. |
| `GridGallery.ps1 -PlayTimeOnly` | Cinco capturas en ventana real con el arte local de la galería. Comprueba los 13 estilos y 18 variantes en tres tamaños, con contadores de más de 9999 horas. También comprueba las vistas previas, búsqueda por nombre, cancelación y persistencia de la selección. |
| `GridGallery.ps1 -PlayTimeEditorOnly` | Dos capturas en ventana real. Comprueba CRT en 2 × 1 con resplandor y aberración al máximo, el botón de restablecimiento del reloj digital, los 13 estilos de Tiempo jugado y la selección de un juego con búsqueda, cancelación y guardado. |
| `GridGallery.ps1 -TitleAndSelectionOnly` | Dos capturas en ventana real, del logo sin título duplicado y de Ajustes tras recorrer sus categorías. Reutiliza el arte local de la galería. |
| `GridGallery.ps1 -PresentationRowOnly` | Captura en ventana real del logotipo junto a la fila de datos y tráiler, con la caja girando debajo del reloj. |
| `GridGallery.ps1 -CaseOptionOnly` | Captura en ventana real del interruptor «Cajas 3D» desactivado y comprobación del cambio en vivo. |
| `GridGallery.ps1 -WidgetSelectionOnly` | Captura en ventana real de un widget seleccionado sin texto en la presentación. |
| `GridGallery.ps1 -WidgetPlacementOnly` | Dos capturas en ventana real, del indicador de edición con mando y de un widget grande levantado en la página siguiente. |
| `GridGallery.ps1 -PanelAndScrollingOnly` | Dos capturas en ventana real, del panel de edición en la esquina superior derecha y de los iconos completos al desplazar la Cuadrícula. |
| `GridGallery.ps1 -ColoursOnly` | Cinco capturas en ventana real de Personalizar, el editor de widgets y el menú lateral con los colores de Neón, Noche y Papel. |
| `GridGallery.ps1 -MusicOnly` | Cinco capturas en ventana real del panel de música de la Cuadrícula: sus tres pestañas y sin nada sonando, en Nube, Neón, Papel y Noche. |
| `GridGallery.ps1 -BarsOnly` | Cinco capturas en ventana real de los botones de las cuatro distribuciones con música y un botón seleccionado, y de Barra flotante en oscuro. `-LayoutsOnly` las muestra en reposo. |
| `GridGallery.ps1 -MenuOnly` | Tres capturas en ventana real de los ajustes rápidos del menú lateral, con audio simulado: Cuadrícula, silencio y XMB. |
| `GridGallery.ps1 -LibraryVisibilityOnly` | Dos capturas en ventana real, de la confirmación para eliminar o excluir un juego y del interruptor de juegos ocultos. |

## Pruebas por sistema

| Sistema | Clases .NET (`-Filter`) | Comprobación en la regresión con mando (`ProfilesScreen.Smoke.cs`) |
| --- | --- | --- |
| Datos, perfiles, respaldos | `DataLocationTests`, `ProfileStoreTests`, `SettingsAndBackupTests` | selector de perfiles, asistente, respaldos |
| Avatares de personajes | `CharacterAvatarTests` (catálogo real: cantidad, categorías, archivos únicos, peso, cobertura de Hololive, persistencia por perfil, catálogo dañado) | asistente: abrir, recorrer las 18 filas, cargar la última al llegar, Atrás sin cambios, elegir y guardar; galería `PhysicalGallery.ps1 -Set avatars` |
| Biblioteca y metadatos | `LibraryStoreTests`, `LibraryBrowsingTests`, `MetadataTests`, `CollectionTests` | biblioteca, ficha, edición |
| Tiendas y ejecución | `SteamTests`, `EpicTests`, `LaunchTests`, `EmulatorTests` | lanzamiento y regreso |
| Cuadrícula | `GridRedesignTests` | Cuadrícula, carpetas, widgets |
| Librero | `ShelfTests` | Librero, caja flotante, habitación |
| XMB | `XmbTests` | XMB, menú lateral, música de la XMB |
| Formatos físicos e inspección | `PhysicalFormatTests` | inspección y lector de manuales |
| Recursos gráficos | `ResourceStoreTests`, `ResourceManagerTests`, `ResourceDownloadTests`, `CommonsArtworkTests`, `GifDecoderTests` | administrador de recursos |
| Música | `MusicTests`, `YouTubeMusicTests`, `MusicArtworkTests` (proveedores de arte musical con respuestas controladas) | biblioteca musical, vinilos, tornamesa |
| Vídeo | `VideoTests`, `RangedHttpStreamTests` | televisor y tráilers |
| Descargas, almacenamiento, estadísticas | `DownloadsStorageStatisticsTests` | descargas y estadísticas |
| Sonido y notificaciones | `AudioAndNotificationTests` | sonidos y avisos |
| Gráficos | `GraphicsSettingsTests` | perfiles gráficos |
| Controles | `ControlShortcutTests` | atajos y reasignación; repetición al mantener pulsado; auditoría de navegación de todo lo que recorre la regresión (falla si una dirección no sigue la disposición) |
| Windows | `WindowsIntegrationTests` | integración con Windows (y `-Desktop`) |
| Explorador de archivos | `FileBrowsingTests` | explorador propio |
| Dependencias y paquetes | `DependencyTests`, `CommunityPackageTests` (suspendido, se conserva) | — |

La regresión con mando recorre las tres interfaces y todos los componentes universales en cada ejecución; una corrección de interfaz debe mantenerla verde y funcionar desde Cuadrícula, Librero y XMB.

## Pruebas que necesitan intervención física (pendientes, ver [PENDING.md](PENDING.md))

Mando físico (Xbox, PlayStation, Nintendo): navegación de las tres interfaces, menú universal, inspección, manuales, explorador de archivos y reasignación. Monitores 1440p, 4K, ultrapanorámico y televisor. Escuchar sonidos, música ambiental y fundidos. Windows 10. Otras GPU y equipos lentos. Narrador o NVDA. Emulador real. Instalar un juego de tienda no instalado. Unidad exFAT. Desinstalación interactiva.

## Limitaciones conocidas del entorno

- **0xC0000409 al cerrar** (P-R0-05): Godot y `testhost.exe` terminan a veces con este código en el controlador AMD. `Test.ps1` y `Package.ps1` lo muestran como advertencia si la prueba ya escribió `PROJECT_LAUNCHER_CONTROLLER_OK`; no es un fallo de la prueba. La causa no está confirmada.
- Las capturas automáticas son pequeñas y sin ventana real; no sustituyen la revisión visual del usuario.
- Solo hay juegos instalados de Steam y Epic en el equipo de pruebas.
- `Test.ps1` no tiene `-NoDotnet`: un parámetro desconocido lanza la batería completa.

**Regresión con mando por partes.** `PROJECT_LAUNCHER_SMOKE_PARTS=Videos,Launch` pasa solo esos bloques de `ProfilesScreen.Smoke.cs` (los nombres de `Part("…")`), para corregir uno sin esperar a los demás. Algunos usan datos de los anteriores (empieza por `GridPagination`), así que la pasada válida es la completa, sin la variable.
