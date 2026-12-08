# Decisiones del rediseño

Decisiones aprobadas por el usuario durante la etapa de rediseño (R0–R18). Las decisiones de las fases originales siguen en [DECISIONS.md](../DECISIONS.md) y siguen vigentes salvo que una de aquí las sustituya expresamente. Las más recientes prevalecen.

## 2026-12-08 · Fase R0

### D-R0-01 · Suspensión del contenido comunitario

- **Decisión del usuario:** no implementar por ahora el sistema de contenido comunitario. No se continúa desarrollando durante el rediseño.
- **Qué se suspende:**
  - la entrada «Contenido comunitario» del menú universal;
  - las pantallas del administrador de paquetes («Packages», «PackageInstall», «PackageChoices», «PackageMaterials», «PackageRemoveConfirm») y el editor de widgets («WidgetEditor»), que ya no se abren;
  - la opción «Del contenido comunitario» al añadir un widget en la Cuadrícula o una decoración en el Librero;
  - la instalación automática del paquete oficial (`packages/*.plpack` junto al ejecutable) al arrancar;
  - el uso de modelos, plantillas, widgets y decoraciones de paquetes ya elegidos o colocados: se conservan en los datos, pero no se dibujan ni se cargan.
- **Qué se conserva:** todo el código (`CommunityPackages.cs`, `SafeArchive.cs`, `ProfilesScreen.Packages.cs`, `WidgetEditor.cs`, `OfficialPackage.cs`), sus 15 pruebas .NET, su regresión con mando (que activa el sistema temporalmente para comprobar que sigue funcionando), los paquetes instalados en `data/packages`, las tablas `community_packages` y `package_choices`, y el paquete oficial que `Package.ps1` sigue generando junto al ejecutable.
- **Qué no se ve afectado:**
  - la importación manual de modelos 3D desde la carpeta `models` (inspección y XMB);
  - la importación manual de imágenes y GIF, y los widgets básicos (reloj, último juego, tiempo jugado, imagen);
  - los materiales del Librero ya aplicados (se copiaron a las imágenes del launcher);
  - las descargas de metadatos y recursos gráficos, que no dependían del sistema comunitario;
  - los respaldos, que siguen incluyendo los paquetes.
- **No existían** consultas ni descargas automáticas exclusivamente comunitarias, ni notificaciones propias: el sistema era local.
- **Mecanismo:** `LauncherFeatures.CommunityContent` (`src/ProjectLauncher.Core/LauncherFeatures.cs`), con valor por defecto `CommunityContentDefault = false`.
- **Cómo reactivarlo en el futuro:**
  1. Poner `CommunityContentDefault = true` en `LauncherFeatures.cs`.
  2. En `ProfilesScreen.Smoke.cs`, `CheckCommunityPackages` y la comprobación del menú universal esperan hoy el sistema suspendido: volver a contar 9 entradas (10 si también vuelve el rendimiento) y quitar las comprobaciones de «suspendido».
  3. Revisar si el paquete oficial debe volver a instalarse al arrancar (lo hará solo) y si el rediseño cambió los nombres de los diálogos.
  4. Ejecutar `scripts/Test.ps1 -Desktop` y `scripts/Package.ps1`, y registrar la reactivación aquí.

### D-R0-02 · Suspensión de la monitorización de rendimiento para el usuario

- **Decisión del usuario:** Project Launcher no tendrá una función de monitorización de rendimiento destinada al usuario.
- **Qué existía:** una única pantalla, «Rendimiento» del menú universal («PerformancePanel»), con el uso del procesador, la memoria, la batería, la hora y los FPS del launcher, actualizada cada segundo solo mientras estaba abierta. No había indicadores superpuestos, temperaturas, GPU ni VRAM visibles, ni configuraciones propias.
- **Qué se suspende:** la entrada del menú universal y la pantalla. La recogida periódica era exclusiva de esa pantalla (un temporizador dentro del diálogo), así que deja de ejecutarse.
- **Qué se conserva:**
  - el código de la pantalla (`ShowPerformance` en `ProfilesScreen.Windows.cs`) y su comprobación en la regresión, que activa la función temporalmente;
  - `IWindowsSystem.Snapshot()`, que también da la batería a los widgets declarativos y es la base de un posible diagnóstico;
  - el límite de FPS, la configuración gráfica, la detección de hardware, los registros y la medición de desarrollo `scripts/Benchmark.ps1` (`ProfilesScreen.Benchmark.cs`).
- **Mecanismo:** `LauncherFeatures.PerformanceMonitor`, con valor por defecto `PerformanceMonitorDefault = false`.
- **Cómo reactivarlo:** poner `PerformanceMonitorDefault = true`, ajustar en la regresión el número de entradas del menú universal y la comprobación de «suspendido», y ejecutar las pruebas.
- **El rendimiento se sigue comprobando** durante el desarrollo con `scripts/Benchmark.ps1` (R17).

### D-R0-03 · Nueva etapa y nomenclatura

- El rediseño es una etapa independiente con fases R0 a R18 ([REDESIGN_ROADMAP.md](REDESIGN_ROADMAP.md)). Cada fase empieza con la autorización y las especificaciones del usuario, y el agente se detiene al terminarla.
- Los requisitos generales aprobados están en [REDESIGN_MASTER.md](REDESIGN_MASTER.md), sección 2.

### D-R0-04 · Punto de restauración

- Etiqueta local anotada `pre-redesign-r0` sobre el commit `3818753902c85dde4fa29d8537616b73a4610eac` (cierre de la fase 12). Para volver a ese estado sin perder trabajo: `git switch -c restaurar pre-redesign-r0`.
