# Fase 10

Integración con Windows. Requisitos de origen: [WINDOWS.md](WINDOWS.md), la línea de Windows de [TESTING.md](TESTING.md) y el punto 10 de [ROADMAP.md](ROADMAP.md).

| ID | Criterio | Evidencia |
| --- | --- | --- |
| F10-01 | Modo escritorio y modo consola. La consola oculta temporalmente la barra de tareas y no sustituye a Explorer. Restaura al cerrar o fallar | `WindowsIntegrationTests`; regresión con mando; `scripts/ConsoleLive.ps1` con el portable |
| F10-02 | Acceso rápido al escritorio y vuelta al launcher | Regresión (ventana minimizada, barra visible y oculta al volver) |
| F10-03 | Inicio automático opcional | Prueba real en una clave de registro de prueba; regresión |
| F10-04 | Menú de salida con las opciones de energía disponibles (suspender, hibernar, reiniciar, apagar y cerrar el launcher), todas confirmadas | Prueba real de capacidades; regresión con acciones registradas, nunca ejecutadas |
| F10-05 | Aplicaciones externas añadidas a mano en una sección independiente | Pruebas del núcleo; regresión |
| F10-06 | Ajustes rápidos: volumen general y por aplicación, y elección del dispositivo de salida | Prueba real de lectura del mezclador; regresión |
| F10-07 | Monitorización básica | Prueba real (procesador, memoria, batería); regresión |
| F10-08 | Pantalla, conectividad y planes de energía desde Windows | Prueba real de `powercfg /list`; regresión |
| F10-09 | Notificaciones de Windows (validar el alcance) | Alcance validado: se abre su página de ajustes. Ver «Decisiones» |
| F10-10 | Cambiar de monitor durante el uso | Regresión (elección recordada) |
| F10-11 | Actualizaciones notificadas y aplicables desde el programa, con autenticidad e integridad verificadas | `WindowsIntegrationTests` (firma, manipulación, SHA-256, aplicación y reversión reales); regresión |
| F10-12 | Menú universal (propuesta): interfaz, usuario, apps, audio, rendimiento, monitor, ajustes, escritorio y salida | Regresión desde las tres interfaces, con el botón ☰, F6 y el botón guía |
| F10-13 | Sin privilegios administrativos habituales; sin overlay, menú de procesos ni capturas | El ejecutable no pide elevación; ninguna función los añade |

## Estado

Fase cerrada el 2026-12-07 (Claude Code), verificada en Windows 11 (compilación 26300, Insider). Queda la verificación en Windows 10 y del volumen por aplicación (ver abajo).

## Diseño

- **Núcleo (`ProjectLauncher.Core`):**
  - `WindowsIntegration.cs`: preferencias de Windows compartidas por los perfiles (modo, inicio automático, monitor, salida de audio, canal de actualizaciones), aplicaciones externas, lector de `powercfg /list` en cualquier idioma, instantánea del sistema y versión del launcher (0.10.0).
  - `SafeArchive.cs`: extracción ZIP sin confianza. La fase 11 la reutiliza.
  - `LauncherUpdates.cs`: actualizaciones firmadas.
  - Esquema 32 (`windows_preferences`, `external_apps`).
- **Windows (`ProjectLauncher.Windows`, nuevo):**
  - `ConsoleShell` y `WindowsTaskbar`: el modo consola.
  - `WindowsSystem`: energía, planes, monitorización, inicio con Windows y páginas `ms-settings:`.
  - `SystemAudio`: Core Audio por COM.
- **Interfaz (`ProfilesScreen.Windows.cs`):**
  - El menú universal, con el botón `InterfaceUniversal` (☰) de la barra de las tres interfaces, F6 o el botón guía del mando.
  - Sus apartados: aplicaciones, audio, rendimiento, monitor, ajustes de Windows, escritorio, y salida y energía.
  - `--console` inicia en modo consola solo para esa sesión, por ejemplo desde un acceso directo.

### Modo consola

- Oculta todas las barras de tareas (`Shell_TrayWnd` y `Shell_SecondaryTrayWnd`) con `ShowWindow`. Explorer sigue en marcha y no se escribe nada en el registro.
- Restauración en tres capas:
  1. Al cerrar, `_ExitTree` la restaura.
  2. Si el launcher muere, lo hace un vigilante: PowerShell oculto que espera al proceso y restaura la barra si queda el marcador `<datos>/console/taskbar-hidden`.
  3. Si tampoco el vigilante pudo hacerlo, el siguiente inicio ve el marcador y la restaura.
- «Ir al escritorio» muestra la barra y minimiza el launcher. Al recuperar el foco, la barra se oculta de nuevo. Se ignora el foco que Windows devuelve mientras la ventana se está minimizando.

### Actualizaciones

- **Canal:** un JSON con el manifiesto (producto, versión, paquete, SHA-256 y tamaño) en base64 y su firma ECDSA P-256.
- **Clave de confianza:** solo se acepta la clave de publicación, `LauncherUpdates.EmbeddedPublicKey` o `update-public-key.pem` junto al ejecutable. Hoy no hay ninguna, así que el launcher explica que no instala actualizaciones.
- **Origen:** HTTPS o un archivo local; HTTP se rechaza.
- **Paquete:** se comprueba su tamaño y su SHA-256 antes de extraerlo con `SafeArchive` en `updates/<versión>`.
- **Aplicación:** `apply.ps1` espera a que el launcher se cierre. Mueve lo reemplazado a `updates/previous-<fecha>`, copia lo nuevo sin tocar `data`, `backups` ni `updates`, revierte si algo falla y vuelve a abrir el launcher.

## Evidencia (2026-12-07, Windows 11)

- **`WindowsIntegrationTests`, 21 pruebas de las 208 .NET:**
  - Preferencias y aplicaciones externas, y `powercfg` en español e inglés.
  - Contra el sistema real: planes, acciones de energía disponibles y monitorización.
  - Inicio con Windows en una clave de prueba del usuario, que se borra al terminar.
  - Mezclador: se lee y se reescribe el mismo volumen.
  - Modo consola con una barra simulada.
  - Vigilante real: restaura tras matar el proceso vigilado.
  - `SafeArchive`: 8 rutas peligrosas, bomba de compresión, tipos prohibidos, demasiados archivos y duplicados.
  - Actualizaciones: firma válida, otra clave, manifiesto manipulado, producto ajeno, HTTP, tamaño y SHA-256.
  - `apply.ps1` ejecutado de verdad: reemplaza el programa conservando los datos, y revierte con un archivo bloqueado.
- **Barra real (`PROJECT_LAUNCHER_TASKBAR_TEST=1`):** se ocultó, se mató el proceso y el vigilante la restauró.
- **Regresión con mando (`CheckWindowsIntegration`), sin ventana y en escritorio:**
  - Menú universal desde la Cuadrícula, el Librero y la XMB con el botón ☰, más F6 y el botón guía.
  - Aplicaciones: ruta relativa rechazada, alta, apertura y baja.
  - Audio: volumen general con el mando, volumen de una aplicación, aplicación enviada al mezclador y salida del launcher.
  - Rendimiento y monitor.
  - Ajustes: modo consola, inicio, plan, página de notificaciones; actualización falsificada rechazada y firmada aceptada.
  - Escritorio y vuelta.
  - Salida: solo las acciones disponibles, Cancelar enfocado, apagar restaura antes el escritorio, suspender.
- **`scripts/ConsoleLive.ps1` con el portable `build/portable-45e04943`**, contra la barra real del equipo:
  - El modo consola la oculta y vuelve al cerrar.
  - Tras `Stop-Process -Force`, el vigilante la restaura.
  - Una barra que quedó oculta con el marcador la restaura el siguiente inicio.
- **Elevación:** el ejecutable exportado no declara `requestedExecutionLevel`, así que se ejecuta sin pedir permisos.

## Límites y pendientes

- **Volumen por aplicación:**
  - Se pide `ISimpleAudioVolume` a cada sesión del mezclador, el método que usan las herramientas habituales.
  - En este equipo (Windows 11 Insider 26300) Windows responde `E_NOINTERFACE`. Esas aplicaciones aparecen con «(en el mezclador de Windows)» y un botón al mezclador.
  - Falta comprobarlo en Windows 10 y en Windows 11 estable.
- **«No molestar»:** Windows no ofrece una API pública para activarlo desde otro programa, así que se abre la página de notificaciones. El launcher no muestra notificaciones propias.
- **Suspender:** con la hibernación activa, `SetSuspendState(false)` puede hibernar según la configuración de Windows; es un comportamiento documentado de la API.
- **Dispositivo de salida:** el launcher elige el suyo (Godot `AudioServer.OutputDevice`). El dispositivo predeterminado de Windows se cambia en sus ajustes de sonido, porque no hay API pública para ello.
- **Actualizaciones:** falta la clave de publicación y el canal, que dependen de la decisión de publicar (no autorizada todavía).
- **Windows 10:** sin probar en un equipo real.
- **Explorer:** si Explorer se reinicia mientras la consola está activa, la nueva barra se vuelve a ocultar en menos de 2 s (F12-03, fase 12), salvo mientras se muestra el escritorio.
