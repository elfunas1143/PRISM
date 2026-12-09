# Instrucciones permanentes para los agentes (Codex y Claude Code)
El usuario dirige el producto, no programa. Trabaja autónomamente en Windows: prepara dependencias, implementa, ejecuta, compila, prueba, corrige y documenta. No delegues comandos ni edición al usuario si puedes realizarlos. Solicita autorización para permisos, credenciales, acciones destructivas o decisiones que cambien requisitos. No inventes resultados de pruebas ni declares completados placeholders. No elimines ni simplifiques requisitos sin aprobación. Prioriza funciones completas antes del pulido visual, conservando el diseño aprobado.
Al iniciar cada sesión lee primero docs/HANDOFF.md y después README, docs/DECISIONS.md, PROGRESS.md, ROADMAP.md, TECHNICAL_PENDING.md y las especificaciones pertinentes. Inspecciona Git y el estado real. Trabaja en incrementos verificables, conserva cambios ajenos, ejecuta pruebas y compilación, registra resultados y crea commits coherentes cuando esté autorizado. Nunca publiques código, secretos ni recursos sin permiso. No hagas push ni releases automáticamente. Mantén documentación y progreso sincronizados. Si hay conflicto, consulta al usuario; las decisiones explícitas más recientes prevalecen sobre propuestas técnicas. Las propuestas técnicas pueden cambiar con justificación y pruebas, sin alterar la experiencia acordada.
Automatiza setup, build, test, run, packaging y diagnóstico con scripts PowerShell; proporciona ejecutable o ruta clara para pruebas visuales. Registra logs sin secretos. No exijas conocimientos técnicos al usuario. Distingue pruebas automáticas, visuales y pendientes de hardware. No uses datos reales en pruebas destructivas. Respeta licencias y condiciones de proveedores; no eludas restricciones de YouTube. Mantén requisitos bloqueados explícitos y continúa tareas independientes. No inventes credenciales ni uses claves compartidas inseguras.

Scripts de verificación más allá de `Build.ps1`, `Test.ps1` y `Package.ps1`, que no forman parte de `Test.ps1` porque actúan sobre el sistema real:
- `Installer.ps1` e `InstallerTest.ps1`: instalan y desinstalan de verdad para el usuario.
- `ConsoleLive.ps1`: oculta la barra de tareas real.
- `YouTubeLive.ps1`: usa YouTube real.
- `Benchmark.ps1`: mide el rendimiento con bibliotecas sintéticas.
- `GridGallery.ps1`: capturas de la Cuadrícula (R3) con una biblioteca aislada y arte público descargado a `build/`; nunca usa `user-data`.
Al cerrar un incremento que los afecte, ejecútalos y registra el resultado.

## Etapa de rediseño visual (R0–R18), desde el 2026-12-08
Las fases originales 0–12 están cerradas. El trabajo actual es el rediseño visual, de experiencia y de optimización, con fases R0 a R18 documentadas en `docs/redesign/`:
- Lee primero `docs/HANDOFF.md` y después `docs/redesign/REDESIGN_MASTER.md` (requisitos aprobados y especificaciones), `REDESIGN_ROADMAP.md`, `REDESIGN_PROGRESS.md`, `REDESIGN_DECISIONS.md`, `REDESIGN_PENDING.md`, `REDESIGN_AUDIT.md` (auditoría e inventario de pantallas) y el documento de la fase en curso (`R<n>.md`).
- Cada fase empieza solo con la autorización del usuario y el agente se detiene al terminarla. Las especificaciones de R5 a R18 están completas en `docs/redesign/R5.md`–`R18.md` (tareas `R<n>-NN`). Cuando el usuario escriba «Continúa con la siguiente fase», aplica el protocolo de `REDESIGN_MASTER.md` (sección 2 ter): primera fase pendiente, su documento, implementación, pruebas, portable, como máximo cinco capturas, documentación, commits locales e informe, y detente. No adelantes fases ni inventes decisiones de diseño: si falta una, regístrala en `REDESIGN_PENDING.md` y consulta.
- Conserva las funcionalidades existentes salvo autorización. El contenido comunitario y la monitorización de rendimiento para el usuario están **suspendidos** por decisión del usuario mediante `LauncherFeatures` (`src/ProjectLauncher.Core/LauncherFeatures.cs`): no los reactives ni los sigas desarrollando sin su autorización.
- En esta etapa el progreso se registra en `docs/redesign/REDESIGN_PROGRESS.md` y en el `R<n>.md` de la fase; HANDOFF sigue siendo el estado vivo. PROGRESS, DECISIONS y TECHNICAL_PENDING originales se conservan y solo reciben una referencia cuando algo los afecta.
- Punto de restauración previo al rediseño: etiqueta local `pre-redesign-r0` (commit `3818753`).
- Datos reales del usuario (desde R1): las compilaciones de desarrollo usan `user-data/` en la raíz del repositorio, fuera de Git (`DataLocations`). Las pruebas automáticas exigen una carpeta temporal en `PROJECT_LAUNCHER_DATA` y se niegan a abrir `user-data`. Nunca borres, muevas ni sobrescribas `user-data/`, `backups/` ni el marcador `.project-launcher-dev-root`.
- Desde R2, la versión instalada guarda sus datos en `%LOCALAPPDATA%\Project Launcher` (marcador `project-launcher-install.ini` junto al programa) y el portable de distribución, en su `data`. Las copias antiguas de `build/portable-90c015fc/data`, `build/portable-d036bd01/data` y los respaldos de `backups/` se conservan por decisión del usuario: no limpies `build/` en general.
- Interfaz universal (desde R2):
  - menús y ventanas comparten el estilo universal (`LauncherStyles.UniversalTheme`, `UniversalKit.cs`, `UniversalRow.cs`);
  - las funciones generales se alcanzan desde el menú universal lateral (`ProfilesScreen.UniversalMenu.cs`);
  - no existe la antigua pantalla «Perfiles locales», y no debe reintroducirse un menú equivalente;
  - las confirmaciones y avisos nuevos usan `ShowConfirm` y `ShowNotice` (`ProfilesScreen.Notices.cs`).

## Continuidad entre agentes
El desarrollo alterna entre Codex y Claude Code, y una sesión puede interrumpirse sin aviso por límites de uso. Ningún contexto debe quedar solo en la conversación.
- docs/HANDOFF.md es el estado vivo para retomar el trabajo: fase, tarea en curso, siguiente paso, bloqueos, últimos resultados y cambios sin confirmar. Actualízalo tras cada bloque significativo de trabajo, antes de cada commit de incremento y antes de una tarea larga.
- PROGRESS.md es el registro histórico de incrementos verificados; DECISIONS.md, las decisiones; TECHNICAL_PENDING.md, los bloqueos y validaciones. HANDOFF remite a ellos en lugar de duplicarlos.
- Si encuentras cambios sin confirmar de otra sesión, compruébalos con build y pruebas y confírmalos en un commit propio, separado del trabajo nuevo. Si no superan las pruebas, documenta el estado en HANDOFF antes de tocarlos.
- Los commits usan la identidad local `Project Launcher <project-launcher@local.invalid>` mediante `git -c user.name=... -c user.email=...`, sin cambiar la configuración global.
- Las instrucciones propias de cada agente (CLAUDE.md para Claude Code) remiten a este archivo y no lo contradicen.

## Decisiones vigentes del usuario que afectan a todo agente
Detalle en docs/DECISIONS.md. Resumen:
- Confirmar lanza el juego directamente en Cuadrícula, Librero y XMB; la ficha se abre con su propio botón.
- Medidas físicas: no bloquear el desarrollo por falta de mediciones. Clasifica cada medida como verificada, aproximada o personalizada, con su fuente, y nunca marques como verificada una aproximada. El mismo formato físico comparte modelo base; las diferencias físicas relevantes llevan modelo propio. Las medidas personalizadas del usuario están permitidas.
- Manuales PDF: primero `Windows.Data.Pdf`, en un motor sustituible por PDFium, sin conexión, integrado y compatible con Windows 10 y 11, Godot, las pruebas y el portable. Si no es viable, usa PDFium y documenta el motivo y la licencia.
- No pedir credenciales de servicios externos (Steam, Epic, Twitch, etc.) hasta que el usuario lo indique.
- YouTube (2026-12-07): el usuario autorizó, para uso personal, el streaming sin reproductor visible y las descargas con yt-dlp, aunque contradigan las políticas de YouTube. No se usan credenciales, cookies del navegador ni vías para eludir restricciones de acceso sin su autorización. Las pruebas reales usan contenido autorizado (`scripts/YouTubeLive.ps1`, música CC BY). Esta excepción prevalece sobre la regla general de no eludir restricciones de YouTube, solo en lo autorizado, y debe reevaluarse antes de cualquier distribución.
