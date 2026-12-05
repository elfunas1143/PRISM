# Estado inicial
Planificación inicial disponible. Fase 0 verificada. Fase 1 en curso con el primer incremento de perfiles y persistencia verificado. Fases 2–12 pendientes. Ver [validaciones pendientes](TECHNICAL_PENDING.md).
## Registro de incrementos
Añadir fecha, fase, tareas/requisitos, archivos, pruebas reales, resultado, commit, bloqueos, decisiones y siguiente paso. Distinguir pendiente, en curso, implementado sin verificar, verificado y bloqueado. Mantener lista de pruebas manuales para usuario sin exigir edición de código.

### 2026-12-05 · Fase 0 verificada

- Git local inicializado en `main`. Especificaciones originales en `1364219`. Este incremento incorpora los scripts, la escena 3D y los proyectos de pruebas.
- En Windows x64, el SDK 10.0.404, Godot 4.6.3 .NET y las plantillas se descargaron y verificaron mediante las sumas oficiales. Compilación de los tres proyectos sin errores ni advertencias.
- `Test.ps1 -Desktop` pasó 3 pruebas automatizadas: commit y rollback SQLite, muestras de audio WAV y fotogramas AVI sintéticos decodificados con LibVLC. Godot ejecutó C# en headless y con Forward+ en AMD Radeon RX 6600. La ventana auxiliar comprobó ocultar y restaurar su propio HWND y leer el DOM con WebView2 158.0.4370.61.
- `Run.ps1 -Compatibility -Smoke` pasó con OpenGL 3.3. `Package.ps1` exportó y arrancó la comprobación de `build/portable-8a8eb6a3/ProjectLauncher.exe`.
- La comprobación de escritorio verifica arranque y ejecución por código. Quedan por probar inspección visual, mandos físicos, Windows 10 y otras GPU. El modo consola y la restauración del escritorio completo corresponden a la fase 10.
- [Matriz de fase 0](PHASE_0.md), [dependencias](DEPENDENCIES.md) y [validaciones pendientes](TECHNICAL_PENDING.md).
- Fase siguiente, núcleo persistente, perfiles y asistente.

### 2026-12-05 · Fase 1, primer incremento verificado

- Núcleo C# con migración inicial SQLite. Alta, cambio y ajustes por perfil, idioma español/inglés, conjunto de interfaces e interfaz de inicio guardados en transacciones.
- El ejecutable abre el primer formulario a pantalla completa. Crea o cambia entre perfiles desde la pantalla de perfiles. El asistente se inicia de nuevo si se cierra antes de guardar el primer perfil.
- `Build.ps1` y `Test.ps1 -Desktop` terminaron sin advertencias de compilación, con diez pruebas superadas y comprobaciones de escritorio correctas. Se verificaron reapertura, ajustes aislados, migración fallida con rollback, esquema más reciente y detección de idioma. La restauración inicial en el entorno restringido no pudo consultar la auditoría de NuGet. La restauración fijada con red autorizada y reevaluación de caché funcionó.
- `Package.ps1` produjo `build/portable-cbde82b0/ProjectLauncher.exe`. Pasó la comprobación exportada del arranque con SQLite. En la prueba visual se creó un perfil ficticio con teclado y ratón, se cerró y reabrió en la misma carpeta de prueba, y se observó el perfil activo. Tab movió el foco al botón Nuevo perfil. El perfil de prueba se guardó en `build/`, separado de los datos que creará el ejecutable al abrirlo normalmente.
- Pendientes de este frente: navegación con mando físico, teclado virtual, accesibilidad completa y las etapas del asistente que dependen de biblioteca, respaldo, recursos e interfaces. [Matriz de fase 1](PHASE_1.md)
- YouTube con embed oculto y descargas registrado en el alcance de las fases 8 y 9, con Bookshelf como referencia. [Decisión de producto](DECISIONS.md)
