# Project Launcher (nombre provisional)
Frontend independiente de videojuegos y multimedia para Windows 10/11, con modo escritorio y consola opcional, inspirado en iiSU, Cocoon, XOrA y XMB. No depende de Playnite ni sustituye permanentemente Windows. Tres interfaces iniciales con biblioteca compartida. Español e inglés. Código abierto previsto; licencia definitiva y publicación pendientes de aprobación. Uso personal inicial compatible con futura distribución.
## Inicio
La compilación local abre el asistente inicial para crear un perfil. Puedes elegir Cuadrícula, Librero o XMB como interfaz de inicio. Desde cualquiera de ellas o desde Perfiles locales, abre Biblioteca de juegos para importar archivos o enlaces. Los perfiles y la biblioteca se guardan en la carpeta `data` junto al ejecutable portátil. El estado de implementación y los resultados están en [el registro de progreso](docs/PROGRESS.md).

El asistente incluye vistas previas de las tres interfaces. **F2** o View / Select abre el selector. Confirma para jugar. El botón **Ficha** abre los datos del juego.

Si abres Biblioteca desde una interfaz, Volver recupera el juego seleccionado. En Biblioteca, abrir una ficha o sus recursos conserva la búsqueda y la página al regresar.

Para incorporar juegos instalados de Steam, abre **Biblioteca de juegos → Añadir juego → Steam instalado**. Primero puedes detectar y revisar los títulos. Al importar puedes activar la actualización automática. El filtro **Steam** de Biblioteca muestra los juegos importados de ese origen.

**Añadir juego → Epic Games instalado** permite revisar e importar los juegos detectados en los manifiestos locales de Epic. Puedes activar la actualización automática y usar el filtro **Epic Games** para ver esos juegos.

- **Cuadrícula.** Confirma para jugar. Pulsa abajo desde la última fila para llegar a Ocultar presentación. Izquierda y derecha recorren los botones del pie; en la vista por páginas, desde el borde cambian de página. **Opciones → Vista de cuadrícula** elige páginas, desplazamiento horizontal o vertical continuo y el tamaño (pequeño 8 × 4, mediano 6 × 3, grande 4 × 2). **Opciones → Editar diseño** permite colocar los juegos donde quieras y dejar huecos: Confirmar toma un juego y lo suelta en otra celda (si está ocupada, se intercambian), con el ratón se arrastra, y Opciones inserta o quita huecos. Atrás termina la edición. **Opciones → Nueva carpeta** crea carpetas manuales (metes juegos con **Mover a carpeta** o soltándolos sobre ella en el editor) o automáticas por filtro, y cada una se abre en ventana o a pantalla completa. **Opciones → Añadir widget** coloca un reloj, el último juego, el tiempo jugado o una imagen o GIF local.
- **Inspección 3D.** En cualquier interfaz, X (o F4) inspecciona el juego seleccionado; también está en la ficha y en Opciones de la Cuadrícula. La cruceta y el stick derecho giran el modelo, los gatillos o la rueda acercan, los hombros cambian de vista y Confirmar abre la caja, saca el disco y juega. Cada juego usa la caja de su formato físico (propuesta automática que puedes cambiar en **Formato físico**). Los juegos digitales usan un folleto con sus metadatos y un código decorativo no canjeable. **Leer manual** abre el PDF, CBZ o imagen que añadiste en Recursos y recuerda la página por perfil. Cambia de página con los hombros, Re Pág/Av Pág o los botones. Acerca con los gatillos, +/− o la rueda. Con zoom, usa las flechas, la cruceta o arrastra la página. El botón **Pantalla completa** y F11 amplían el lector.
- **Librero.** Arriba y abajo cambian de estante. Izquierda y derecha recorren la fila. Con el ratón puedes seleccionar directamente o arrastrar para recorrer el mueble.
- **XMB.** Izquierda y derecha cambian de plataforma. Arriba y abajo recorren sus juegos. Pulsa arriba desde el primer juego para llegar a Interfaces, Biblioteca y Menú. Pulsa abajo desde la barra para volver al juego, o arriba para saltar al último. **F3** y el botón superior del mando también llevan a la barra.

Si el botón superior está asignado a Confirmar o Volver, usa **L3** para enfocar la barra superior de XMB o Librero. En Cuadrícula, el mismo atajo abre Opciones.

En **Perfiles locales** puedes repetir el asistente, cambiar los controles, gestionar respaldos y consultar almacenamiento. En **Biblioteca de juegos**, selecciona un registro y abre **Recursos del juego** para asociar archivos locales. Los respaldos guardan las asociaciones a recursos sin copiar sus archivos.

En **Recursos del juego → Editar imagen** puedes recortar, girar, escalar y ajustar el brillo, el contraste y la saturación. Arrastra en la vista previa o ajusta los márgenes por píxel. Con el mando usa arriba y abajo para cambiar de control, e izquierda y derecha para ajustar un deslizador. **Restaurar original** recupera la imagen asociada antes de editarla.

Selecciona una **Carátula completa** y elige **Dividir carátula** para obtener portada, lomo y contraportada. Revisa la propuesta, ajusta ambos cortes si hace falta y guarda las tres piezas. La carátula completa se conserva.

En **Recursos y descargas** del asistente puedes elegir qué tipos necesita el perfil, cuándo descargar y cuánto queda por descargar de los enlaces en cola que ya informaron su tamaño. Para guardar un recurso desde un enlace directo, entra en **Recursos del juego → Añadir enlace HTTPS**. La cola se consulta en **Perfiles locales → Descargas de recursos**.

En **Perfiles locales → Almacenamiento**, la caché de presentación muestra su tamaño por separado. Puedes vaciarla para recuperar espacio. La aplicación vuelve a generar las vistas cuando las necesita.

En unidades compatibles con la compresión de Windows, los recursos administrados nuevos se comprimen automáticamente sin cambiar su contenido. **Almacenamiento** indica el ahorro cuando Windows lo reporta.

**Perfiles locales → Almacenamiento → Optimizar recursos guardados** reduce copias existentes cuando hay ahorro. **Preferir compresión portátil** usa la compresión interna de Project Launcher incluso en NTFS. La aplicación también recurre a ella si Windows rechaza la compresión nativa.

Para un juego importado desde Steam, abre **Recursos del juego → Buscar arte local de Steam**. Puedes revisar imágenes de la caché y elegir cuáles copiar a los tipos habilitados que todavía están vacíos.

**Perfiles locales → Región del arte** establece la preferencia global para el arte de Steam. Desde **Recursos del juego → Región del arte de este juego** puedes elegir una excepción o volver a heredar el ajuste global.

En **Recursos del juego → Buscar imágenes en Commons** puedes buscar por título o escribir `File:` seguido del nombre exacto. Abre la ficha para revisar la imagen y su licencia, elige el tipo de recurso y añádela a la cola. La búsqueda inicial admite PNG, JPEG y WebP con licencia CC0. En modo bajo demanda, inicia la descarga desde **Descargas de recursos**.

En **Fuentes de metadatos** puedes activar Biblioteca local o Wikidata, ordenar las sugerencias y decidir cuándo buscar. Biblioteca local aprovecha fichas de otras ediciones guardadas y funciona sin conexión. Abre **Ficha y metadatos** de un juego para revisar y confirmar sugerencias o editar los campos manualmente.

**Editar campos** abre un formulario desplazable con Guardar y Cancelar en el pie. La ficha admite fecha completa, franquicia, jugadores, modos, idiomas, clasificación de edad, región, formato, discos y datos técnicos, entre otros campos.

En **Ficha y metadatos → Mis datos del juego** puedes marcar un favorito, darle una valoración de 1 a 5 y elegir su estado. La biblioteca permite filtrar por favoritos o por estado del perfil activo.

Las coincidencias de Wikidata pueden incluir **Valoraciones externas** e identificadores de catálogo. Se guardan al confirmar la coincidencia y se pueden corregir en **Editar campos**.

En Biblioteca de juegos, **Revisar metadatos en lote** permite marcar una coincidencia por juego y aplicarlas juntas. **Editar metadatos en lote** permite elegir los juegos y cambiar un campo común. El diálogo muestra el valor y los juegos incluidos antes de guardar.

En Cuadrícula, Librero y XMB, **Confirmar** inicia el juego seleccionado. El botón **Ficha** de la barra superior, y en Cuadrícula también Opciones, abre la ficha del juego, donde **Jugar** es la primera acción. Los EXE y accesos directos se ejecutan directamente, los enlaces cloud se abren en el navegador y los juegos de Steam o Epic se inician con su cliente; si no están instalados, el botón ofrece instalarlos. La ficha muestra el tiempo jugado que el programa pudo observar. Al terminar el juego, el launcher vuelve al frente con el mismo juego seleccionado. Los errores se resumen en pantalla y se detallan en `data/logs/launch.log`.

**Perfiles locales → Estadísticas de juego** muestra el tiempo observado y las partidas del perfil activo por plataforma, los juegos más jugados y las partidas recientes. En la ficha, **Historial de partidas** lista las sesiones de ese juego. Las partidas sin duración medible se cuentan aparte.

Para jugar ROM e imágenes de disco, añade tus emuladores ya instalados en **Perfiles locales → Emuladores**: nombre, ejecutable, argumentos (`{rom}` es la ruta del juego) y plataformas. Cada plataforma puede tener varios emuladores y uno predeterminado. En la ficha de una ROM, **Emulador del juego** permite elegir otro emulador y argumentos propios para ese juego.

Al conectar o desconectar un mando con el programa abierto aparece un aviso breve. **Perfiles locales → Controles** muestra cuántos mandos detecta el programa en ese momento.

## Desarrollo en Windows x64

Los scripts usan PowerShell y guardan herramientas y dependencias en la carpeta del proyecto.

| Script | Función |
| --- | --- |
| `scripts/Setup.ps1` | Descarga y verifica el SDK y Godot .NET |
| `scripts/Build.ps1 -Restore` | Restaura dependencias fijadas y compila |
| `scripts/Test.ps1 -Desktop` | Ejecuta pruebas y valida Godot con ventana y WebView2 |
| `scripts/Run.ps1` | Abre el proyecto con Forward+ |
| `scripts/Run.ps1 -Compatibility` | Abre el proyecto con OpenGL |
| `scripts/Run.ps1 -Diagnostic` | Abre la escena 3D de diagnóstico |
| `scripts/Package.ps1` | Exporta y prueba un ejecutable portátil en `build/` |
| `scripts/Diagnose.ps1` | Muestra las versiones detectadas y la arquitectura |
## Índice
- PROJECT, REQUIREMENTS, DECISIONS: alcance y reglas generales.
- INTERFACE_GRID, INTERFACE_SHELF, INTERFACE_XMB: experiencia visual.
- LIBRARY, MODELS_3D, MULTIMEDIA, MUSIC_LIBRARY, VIDEO_PLAYER: sistemas de contenido.
- WINDOWS, ARCHITECTURE, COMMUNITY_CONTENT: integración y diseño técnico.
- ROADMAP, TESTING, PROGRESS, TECHNICAL_PENDING: ejecución y seguimiento.
Todos están en docs/. AGENTS.md rige el trabajo de los agentes (Codex y Claude Code) y [HANDOFF](docs/HANDOFF.md) indica dónde retomarlo.
