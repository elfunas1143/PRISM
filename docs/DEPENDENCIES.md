# Dependencias de la fase 0

| Componente | Versión | Condiciones y alcance |
| --- | --- | --- |
| .NET SDK Windows x64 | 10.0.404 | El script verifica SHA-512 contra los metadatos de Microsoft. El SDK y sus componentes incluyen avisos propios. [Distribución de .NET](https://learn.microsoft.com/en-us/dotnet/core/install/windows) |
| Godot .NET y plantillas x64 | 4.6.3 | MIT. Distribuir avisos de Godot y terceros cuando se autorice empaquetar para terceros. [Licencia de Godot](https://godotengine.org/license/) |
| Microsoft.Data.Sqlite | 10.0.12 | MIT para el wrapper. El paquete trae dependencias nativas de SQLite y SQLitePCLRaw que requieren revisar sus avisos. [Paquete Microsoft.Data.Sqlite](https://www.nuget.org/packages/Microsoft.Data.Sqlite/10.0.12) |
| LibVLCSharp / VideoLAN.LibVLC.Windows | 3.10.2 / 3.0.24 | LGPL-2.1-or-later indicado por VideoLAN. Inventariar plugins, códecs y avisos antes de distribuirlos. [LibVLCSharp](https://www.nuget.org/packages/LibVLCSharp/3.10.2), [LibVLC para Windows](https://www.nuget.org/packages/VideoLAN.LibVLC.Windows/3.0.24) |
| WebView2 | SDK 1.0.3537.50, runtime Evergreen instalado | SDK de Microsoft con condiciones propias. La prueba utiliza el runtime del sistema. [Distribución de WebView2](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution) |
| xUnit y VSTest | Versiones en el lock de pruebas | Se usan en desarrollo. [xUnit](https://www.nuget.org/packages/xunit/2.9.3), [Test SDK](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk/17.14.1) |

El portátil de fase 0 contiene la escena Godot. SQLite, LibVLC y WebView2 se ejercitan con componentes de prueba separados. La licencia del código propio y el inventario completo de avisos para un lanzamiento público siguen pendientes.

## Dependencia de la fase 2

ValveKeyValue 0.80.0.542 usa licencia MIT y está fijado en los archivos de bloqueo de NuGet. Project Launcher lo utiliza para leer localmente los formatos de Steam en texto y binario. [Paquete ValveKeyValue](https://www.nuget.org/packages/ValveKeyValue/0.80.0.542)

## Manuales PDF

El lector usa Windows.Data.Pdf del sistema a través de Microsoft.Windows.SDK.NET.Ref 10.0.17763.57. El motor se compila por separado para Windows 10 1809 o posterior. El núcleo mantiene net10.0 y la interfaz `IManualRenderer`. La lectura funciona sin conexión.

## Instalador y licencias (fase 12)

- **Inno Setup 6.7.4:** licencia propia de Inno Setup, que permite usarlo y distribuir los instaladores. `scripts/Setup.ps1 -Installer` lo descarga de su versión oficial en GitHub (`jrsoftware/issrc`), comprueba el SHA-256 `a549929319f9120716677c685535ca4671e4b937b5fdc87e2585f32d8eb30e8c` y la firma Authenticode válida (Pyrsys B.V.), y lo instala en modo portable en `.tools/innosetup`. Solo se usa para compilar el instalador. [Inno Setup](https://jrsoftware.org/isinfo.php)
- **Avisos de terceros:** `THIRD_PARTY_NOTICES.md` y `licenses/` resumen los componentes incluidos. Contienen:
  - el MIT con sus titulares;
  - la Apache-2.0 de SQLitePCLRaw;
  - la LGPL-2.1 de LibVLC y LibVLCSharp;
  - la licencia y los avisos del runtime de .NET;
  - las licencias de Godot, escritas por el motor.
  Los textos de LGPL-2.1 y Apache-2.0 proceden de gnu.org y apache.org.
- **Pendiente antes de publicar:** inventariar los plugins de LibVLC incluidos (algunos módulos de VLC son GPL) y decidir la licencia propia del proyecto.

## Tipografía de la XMB (R6)

M PLUS 1p (Regular y Medium), de The M+ Project Authors, con SIL Open Font License 1.1. Es la fuente libre más cercana a la Rodin de PS3, que es propietaria. Se incrusta en el ensamblado (`src/ProjectLauncher/Fonts/`, `EmbeddedResource`, con `.gdignore` para que Godot no la importe) y su licencia está en `licenses/OFL-1.1-MPLUS1p.txt`. Origen: <https://github.com/google/fonts/tree/main/ofl/mplus1p>.

## Logotipos y sonidos de la XMB (R6)

No forman parte del programa. Los logotipos se descargan de Wikimedia Commons a petición del usuario y los sonidos originales de PS3 los importa el propio usuario. Condiciones en [redesign/LICENSING.md](redesign/LICENSING.md).
