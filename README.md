# Project Launcher (nombre provisional)
Frontend independiente de videojuegos y multimedia para Windows 10/11, con modo escritorio y consola opcional, inspirado en iiSU, Cocoon, XOrA y XMB. No depende de Playnite ni sustituye permanentemente Windows. Tres interfaces iniciales con biblioteca compartida. Español e inglés. Código abierto previsto; licencia definitiva y publicación pendientes de aprobación. Uso personal inicial compatible con futura distribución.
## Inicio
La compilación local abre el asistente inicial para crear un perfil. Puedes elegir Cuadrícula o XMB como interfaz de inicio. Desde cualquiera de ellas o desde Perfiles locales, abre Biblioteca de juegos para importar archivos o enlaces. Los perfiles y la biblioteca se guardan en la carpeta `data` junto al ejecutable portátil. El estado de implementación y los resultados están en [el registro de progreso](docs/PROGRESS.md).

El asistente incluye vistas previas de **Cuadrícula** y **XMB**. En Cuadrícula, pulsa abajo desde la última fila para llegar a **Ocultar presentación** y usa izquierda o derecha para los botones de página. **F3** o el botón superior del mando abre Opciones. En XMB, izquierda y derecha cambian de plataforma, y arriba y abajo recorren los juegos. En ambas vistas, confirma un juego para abrir su ficha. **F2** o View / Select abre el selector. Librero aparece como pendiente.

En **Perfiles locales** puedes repetir el asistente, cambiar los controles, gestionar respaldos y consultar almacenamiento. En **Biblioteca de juegos**, selecciona un registro y abre **Recursos del juego** para asociar archivos locales. Los respaldos guardan las asociaciones a recursos sin copiar sus archivos.

En **Recursos y descargas** del asistente puedes elegir qué tipos necesita el perfil, cuándo descargar y cuánto queda por descargar de los enlaces en cola que ya informaron su tamaño. Para guardar un recurso desde un enlace directo, entra en **Recursos del juego → Añadir enlace HTTPS**. La cola se consulta en **Perfiles locales → Descargas de recursos**.

En **Fuentes de metadatos** puedes activar Biblioteca local o Wikidata, ordenar las sugerencias y decidir cuándo buscar. Biblioteca local aprovecha fichas de otras ediciones guardadas y funciona sin conexión. Abre **Ficha y metadatos** de un juego para revisar y confirmar sugerencias o editar los campos manualmente.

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
Todos están en docs/. AGENTS.md rige el trabajo de Codex.
