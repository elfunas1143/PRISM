# Project Launcher

Launcher de videojuegos y multimedia para Windows 10 (1809 o posterior) y Windows 11. Se maneja con mando, teclado y ratón, y ofrece tres interfaces sobre una biblioteca compartida (**Cuadrícula**, **Librero 3D** y **XMB**), con música, vídeos, inspección 3D de cajas, integración con Windows (modo consola, menú universal). El contenido comunitario está suspendido desde el rediseño (ver [docs/redesign/](docs/redesign/)). Está en español e inglés.

*A game and media launcher for Windows 10/11 with three interfaces over one library. User guide in English: [docs/USER_GUIDE.en.md](docs/USER_GUIDE.en.md).*

## Usarlo

- **Instalador:** `ProjectLauncher-Setup-<versión>.exe` instala para tu usuario, sin administrador. Actualizar conserva tus datos y desinstalar pregunta si quieres borrarlos.
- **Portable:** descomprime la carpeta y abre `ProjectLauncher.exe`.
- **Datos:** la versión portable guarda sus datos en `data`, junto al ejecutable; la instalada, en `%LOCALAPPDATA%\Project Launcher` (desde R2, ver [docs/redesign/R2.md](docs/redesign/R2.md)). Las compilaciones de desarrollo (`build/`) usan la carpeta persistente `user-data/` de la raíz del repositorio, fuera de Git (ver [docs/redesign/R1.md](docs/redesign/R1.md)).
- **Guía de usuario:** [docs/USER_GUIDE.md](docs/USER_GUIDE.md). Se incluye también junto al ejecutable como `GUIA_DE_USUARIO.md`.
- **Licencias:** los avisos de terceros están en [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) y en `licenses/`. También se ven en *Menú universal › Usuario y configuración › Sistema › Acerca de*.
- **Licencia propia:** la licencia del código de Project Launcher y su publicación están pendientes de decisión (ver [TECHNICAL_PENDING](docs/TECHNICAL_PENDING.md)).

## Desarrollo en Windows x64

Los scripts usan PowerShell y guardan herramientas y dependencias en `.tools/`; no usan un `dotnet` ni un Godot del sistema.

| Script | Función |
| --- | --- |
| `scripts/Setup.ps1` | Descarga y verifica el SDK de .NET y Godot .NET (`-ExportTemplates`: plantillas; `-Installer`: Inno Setup) |
| `scripts/Build.ps1 -Restore` | Restaura las dependencias fijadas y compila |
| `scripts/Test.ps1 -Desktop` | Pruebas .NET y regresión con mando sin ventana y con ventana, y comprobación de Windows |
| `scripts/Package.ps1` | Exporta y prueba la versión portable en `build/portable-*` (con avisos, licencias, guías y paquete oficial) |
| `scripts/Installer.ps1` | Compila el instalador por usuario a partir del portable más reciente |
| `scripts/InstallerTest.ps1` | Prueba real del instalador: instalar, arrancar, actualizar y desinstalar |
| `scripts/Benchmark.ps1` | Mide el rendimiento con bibliotecas sintéticas (por defecto, 500 y 5000 juegos) |
| `scripts/GridGallery.ps1` | Genera las capturas de la Cuadrícula en `docs/redesign/screenshots/R3` con una biblioteca de prueba aislada |
| `scripts/ConsoleLive.ps1 -Portable <exe>` | Prueba real del modo consola con la barra de tareas |
| `scripts/YouTubeLive.ps1` | Prueba real de YouTube (música y vídeo) |
| `scripts/Run.ps1` | Abre el proyecto (`-Compatibility`: OpenGL; `-Diagnostic`: escena 3D de diagnóstico) |
| `scripts/Diagnose.ps1` | Muestra las versiones detectadas y la arquitectura |

## Documentación

- **Alcance y reglas:** PROJECT, REQUIREMENTS y DECISIONS.
- **Interfaces:** INTERFACE_GRID, INTERFACE_SHELF e INTERFACE_XMB.
- **Contenido:** LIBRARY, MODELS_3D, MULTIMEDIA, MUSIC_LIBRARY y VIDEO_PLAYER.
- **Integración y diseño técnico:** WINDOWS, ARCHITECTURE, COMMUNITY_CONTENT y DEPENDENCIES.
- **Ejecución y seguimiento:** ROADMAP, PHASE_0 a PHASE_12, TESTING, PROGRESS y TECHNICAL_PENDING.

Todos están en `docs/`. [AGENTS.md](AGENTS.md) rige el trabajo de los agentes (Codex y Claude Code), y [HANDOFF](docs/HANDOFF.md) indica dónde retomarlo.
