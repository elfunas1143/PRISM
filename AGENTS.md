# Instrucciones para agentes (Codex, Claude Code y otros)

Punto de entrada único. Léelo al empezar; el resto de documentos, **solo cuando la tarea lo necesite**.

## Proyecto y tecnología

PRISM (antes Project Launcher; eslogan «One collection. Many worlds.»): launcher de juegos y multimedia para Windows 10/11 con tres interfaces (Cuadrícula, Librero 3D, XMB) sobre una biblioteca compartida. Godot 4.8 .NET (C#, .NET 10), SQLite, LibVLC, Windows.Data.Pdf, xUnit, PowerShell e Inno Setup. Textos visibles en español e inglés.

## Etapa actual

Revisión y corrección. La implementación (fases 0–12 y rediseño R0–R18) está cerrada; no hay plan por fases. El usuario comunica errores y cambios y cada uno es una tarea independiente. No empieces a corregir pendientes ni a cambiar el diseño por iniciativa propia.

## Reglas generales

- El usuario dirige el producto y no programa. Trabaja de forma autónoma: compila, prueba, corrige y documenta tú mismo. Consulta solo ante permisos, credenciales, acciones destructivas o decisiones que cambien requisitos.
- Comunícate en español. Informes breves: qué cambió, qué pruebas se ejecutaron y su resultado real, qué no se ejecutó y qué decide el usuario.
- No inventes resultados ni declares terminado algo sin probarlo. Una prueba simulada no es una prueba real.
- Conserva las funcionalidades existentes. Una instrucción nueva del usuario prevalece sobre una decisión anterior: aplícala y actualiza [DESIGN_SPEC.md](docs/DESIGN_SPEC.md).
- **Datos del usuario:** nunca borres, muevas ni sobrescribas `user-data/`, `backups/`, `.project-launcher-dev-root`, las carpetas `build/portable-*/data` ni las copias con datos reales de `build/` (`migration-*`, `r3-isolated-*`, `qa-profiles-*`, `epic-real-test-*`, `steam-artwork-real-*`). Las pruebas exigen `PROJECT_LAUNCHER_DATA` en una carpeta temporal.
- **Suspendidos:** el contenido comunitario y el monitor de rendimiento para el usuario (`LauncherFeatures.cs`). Su código se conserva; no lo reactives.
- **Credenciales:** no pidas credenciales de servicios externos hasta que el usuario lo indique. Las claves de proveedores están cifradas en `credentials/providers.dat`.
- **Excepciones de uso personal** (YouTube con yt-dlp, Bing Imágenes, logotipos y sonidos originales): sin cookies, credenciales ni vías para eludir restricciones. Reevalúalas antes de distribuir (ver DESIGN_SPEC y [LICENSING.md](docs/LICENSING.md)).
- Usa siempre los scripts de `scripts/`: el SDK, Godot y los paquetes están en `.tools/`; nunca uses un `dotnet` o un Godot del sistema.
- No hagas push, releases ni publicaciones salvo que el usuario lo pida. Las versiones se publican con `Release.ps1 -Publish` (repositorio público en GitHub, ver más abajo).

## Comandos habituales

Ejecuta con `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/<X>.ps1` y redirige la salida desde fuera de PowerShell.

- `Build.ps1 [-Restore]`: compila.
- `Test.ps1 -Filter "FullyQualifiedName~<Clase>"`: pruebas .NET filtradas y regresión con mando sin ventana (`-NoController` para omitirla).
- `Package.ps1`: crea el portable en `build/portable-<hash>` y lo comprueba. Entrega el enlace a esa carpeta, con `ProjectLauncher.exe` listo para abrir. No generes un ZIP.
- `Installer.ps1`: instalador `build/PRISM-Setup-<versión>.exe` a partir del último portable.
- `Release.ps1 [-Notes "…"] [-Publish]` (antes, sigue «Registro de cambios»): ZIP del portable, instalador y `update-feed.json` firmado en `build/release-<versión>`; con `-Publish`, la versión `v<versión>` en GitHub. Antes, sube `LauncherVersion.Current` (`WindowsIntegration.cs`). La clave privada de firma está en `Documentos\PRISM-release\update-signing-key.pem`, fuera del repositorio; sin ella las copias publicadas no aceptan actualizaciones.
- Resto de scripts y qué prueba corresponde a cada sistema: [TESTING.md](docs/TESTING.md).

## Método de corrección

1. Identifica el sistema afectado.
2. Lee solo la documentación pertinente (ver la tabla siguiente).
3. Localiza el código con búsquedas concretas; [ARCHITECTURE.md](docs/ARCHITECTURE.md) indica los archivos de cada sistema.
4. Determina la causa. No presentes una hipótesis como causa confirmada.
5. Aplica una solución localizada. No rediseñes un sistema para corregir un detalle ni cambies otros aspectos sin justificación técnica.
6. Conserva el comportamiento existente. Cada cambio de interfaz debe funcionar desde Cuadrícula, Librero y XMB, y mantener verde la regresión con mando (`ProfilesScreen.Smoke.cs`).
7. Ejecuta las pruebas específicas y comprueba las regresiones relacionadas (reglas en TESTING.md).
8. Actualiza la documentación solo si cambia algo que describe: DESIGN_SPEC, PENDING o ARCHITECTURE.
9. Anota el cambio en CHANGELOG.md si el usuario lo notará (ver «Registro de cambios») y haz un commit local por corrección o grupo de correcciones relacionadas.
10. Informa brevemente.

Agrupa las correcciones que comparten componentes. Genera el portable una vez al final de cada conjunto. Haz capturas solo de cambios visuales: una o dos, cinco como máximo por conjunto, en `build/screenshots/`.

## Qué leer según la tarea

| Tarea | Documento |
| --- | --- |
| Localizar código, datos y contratos de modelos GLB | [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) |
| Cambio visual o de comportamiento | [docs/DESIGN_SPEC.md](docs/DESIGN_SPEC.md), solo la sección del sistema afectado |
| Elegir pruebas | [docs/TESTING.md](docs/TESTING.md) |
| Pendientes y problemas conocidos | [docs/PENDING.md](docs/PENDING.md) |
| Estado general y última compilación | [docs/PROJECT_STATUS.md](docs/PROJECT_STATUS.md) |
| Retomar una sesión interrumpida | [docs/HANDOFF.md](docs/HANDOFF.md) |
| Licencias y distribución | [docs/LICENSING.md](docs/LICENSING.md), [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) |
| Textos de ayuda para el usuario | `docs/USER_GUIDE.md` y `USER_GUIDE.en.md`, que se incluyen en el portable |
| Detalle histórico, solo si la tarea lo justifica | [docs/archive/INDEX.md](docs/archive/INDEX.md) |

## Optimización del contexto

- No leas toda la documentación al empezar ni explores todo el repositorio para un problema localizado.
- Usa búsquedas concretas (`grep` o búsqueda de símbolos). Lee solo las funciones o secciones necesarias y no vuelvas a leer archivos que no han cambiado.
- Evita investigar dos veces lo mismo: reutiliza los componentes existentes y no reescribas sistemas.
- No uses subagentes para tareas sencillas.
- Resume las salidas largas y no muestres registros completos de compilación o pruebas salvo que haga falta.
- No repitas las especificaciones del usuario en las respuestas.
- Actualiza los documentos existentes en lugar de crear uno nuevo por cada corrección. HANDOFF se reescribe, no se acumula.
- El historial está en Git: consúltalo con `git log` o `git show` en vez de guardar copias. No consultes el archivo histórico sin motivo.
- Antes de que se compacte el contexto, deja en HANDOFF solo lo necesario para continuar.
- El ahorro debe salir de evitar redundancias, nunca de omitir comprobaciones necesarias.

## Registro de cambios

- Todo cambio que el usuario note (corrección, función nueva, cambio de comportamiento o de controles) se anota en [CHANGELOG.md](CHANGELOG.md), sección «Sin publicar», en el mismo commit que lo introduce. Los cambios internos sin efecto visible (pruebas, refactorizaciones, documentación para agentes) no se anotan.
- Redacción: en español, para el usuario y no para programadores; una línea por cambio que diga qué cambió y cómo se usa, agrupada por sistema (Inspección 3D, Librero, Música…). Sin nombres de archivos, clases ni identificadores internos.
- **Al publicar una versión:** cuando el usuario pida subir una versión nueva a GitHub, antes de ejecutar `Release.ps1` muéstrale el texto completo de «Sin publicar» con el número de versión propuesto y espera a que apruebe la redacción o pida cambios. Solo con su aprobación: renombra la sección a `## <versión> — <fecha>`, deja una «Sin publicar» vacía, haz el commit y usa ese texto como `-Notes`. Publica también su traducción al inglés: en [CHANGELOG.en.md](CHANGELOG.en.md) y debajo del texto en español en la versión de GitHub (`gh release edit --notes-file`).

## Continuidad y commits

- El trabajo puede alternar entre agentes. Ningún contexto debe quedar solo en la conversación: al terminar un bloque de trabajo, o antes de una tarea larga, actualiza HANDOFF.
- Al empezar, revisa `git status` y `git log -5`. Si hay cambios sin confirmar de otra sesión, compruébalos con build y pruebas y confírmalos en un commit propio, separado del trabajo nuevo.
- Commits locales y coherentes, con la identidad `git -c user.name="Project Launcher" -c user.email="project-launcher@local.invalid" commit …`, sin cambiar la configuración global. No reescribas el historial.
- Punto de restauración anterior al rediseño: etiqueta `pre-redesign-r0`.
- Las instrucciones propias de cada agente (CLAUDE.md) remiten a este archivo y no lo contradicen.
