# Project Launcher

Launcher de videojuegos y multimedia para Windows 10 (1809 o posterior) y Windows 11, pensado para usarse con mando desde el sofá y también con teclado y ratón. Reúne los juegos de tus tiendas, emuladores y aplicaciones en una biblioteca compartida por tres interfaces. Está en español e inglés.

*A controller-first game and media launcher for Windows 10/11 with three interfaces over one library. User guide in English: [docs/USER_GUIDE.en.md](docs/USER_GUIDE.en.md).*

## Funcionalidades

- **Tres interfaces a pantalla completa:**
  - **Cuadrícula**, inspirada en iiSU y Cocoon;
  - **Librero 3D**, una colección física en una habitación con vinilos, tornamesa y televisor;
  - **XMB**, fiel a la de PlayStation 3.
- **Biblioteca:**
  - importa juegos de Steam y Epic, juegos y aplicaciones propios y emuladores;
  - colecciones, carpetas, favoritos y metadatos;
  - estadísticas de juego.
- **Cajas, discos, cartuchos y manuales en 3D:** inspección y lectura de manuales PDF.
- **Administrador de recursos gráficos:** portadas, logotipos, fondos y etiquetas obtenidos de varios proveedores.
- **Música:**
  - biblioteca local y de YouTube;
  - bandas sonoras por juego, playlists;
  - reproductor y visualizadores.
- **Vídeo:** tráilers en el televisor del Librero, en la Cuadrícula y en la XMB.
- **Menú universal:**
  - incluye buscador, teclado virtual, descargas, almacenamiento, perfiles con avatar, asistente inicial y tutoriales;
  - integración con Windows: modo consola, audio, monitores y energía;
  - respaldos.

## Requisitos

- Windows 10 1809 o posterior, o Windows 11, de 64 bits.
- GPU compatible con Vulkan o Direct3D 12. Si no la tiene, se puede usar OpenGL.

## Instalación y ejecución

- **Portable:** abre `ProjectLauncher.exe`. Los datos se guardan en la carpeta `data`, junto al ejecutable.
- **Instalador:** `ProjectLauncher-Setup-<versión>.exe` instala el programa para tu usuario, sin permisos de administrador. Los datos van a `%LOCALAPPDATA%\Project Launcher`. Al actualizar se conservan, y al desinstalar se pregunta si se borran.
- **Guía de usuario:** [docs/USER_GUIDE.md](docs/USER_GUIDE.md). También se incluye junto al ejecutable.

## Compilación (Windows x64)

Los scripts descargan y fijan sus herramientas en `.tools/`, así que no necesitan un `dotnet` ni un Godot instalados en el sistema. Ejecútalos con `powershell -NoProfile -ExecutionPolicy Bypass -File …`:

| Script | Función |
| --- | --- |
| `scripts/Setup.ps1` | Descarga y verifica el SDK de .NET y Godot .NET. Con `-ExportTemplates`, las plantillas de exportación; con `-Installer`, Inno Setup. |
| `scripts/Build.ps1 -Restore` | Restaura las dependencias y compila. |
| `scripts/Run.ps1` | Abre el proyecto. Con `-Compatibility` usa OpenGL. |
| `scripts/Test.ps1` | Pruebas automáticas (ver [docs/TESTING.md](docs/TESTING.md)). |
| `scripts/Package.ps1` | Crea y comprueba el portable en `build/portable-*`. |
| `scripts/Installer.ps1` | Compila el instalador a partir del último portable. |

Las compilaciones de desarrollo guardan los datos en `user-data/`, en la raíz del repositorio y fuera de Git.

## Tecnologías

Godot 4.6.3 .NET (C# sobre .NET 10), SQLite, LibVLC, Windows.Data.Pdf, xUnit, PowerShell e Inno Setup. yt-dlp y Deno se descargan cuando hacen falta.

## Licencias y documentación

- **Licencias de terceros:** [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) y la carpeta `licenses/`. En el programa, en *Ajustes › Sistema › Acerca de*.
- **Licencia propia y publicación:** todavía sin decidir ([docs/LICENSING.md](docs/LICENSING.md)).
- **Documentación técnica:** [AGENTS.md](AGENTS.md) explica cómo se trabaja en el proyecto y enlaza el resto de documentos de `docs/`.
