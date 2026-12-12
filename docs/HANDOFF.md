# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea:** (2026-12-12) motor actualizado de Godot 4.6.3 a 4.8 estable (`Common.ps1`, `Setup.ps1` con su SHA-256, `Godot.NET.Sdk/4.8.0`, `project.godot`). Motivo: con 4.6.3 la ventana se congelaba («no responde») al desconectar un mando XInput, un fallo de la biblioteca SDL del motor (godotengine/godot#121539) corregido en 4.8 con SDL 3.4.16. La 4.6.3 sigue en `.tools/godot`. Antes: el lomo de las cajas de plástico se pliega al abrirlas.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno.
- **Bloqueos inmediatos:** ninguno.
- **Últimas pruebas:** con Godot 4.8: `Build.ps1` correcto (dos avisos CS0618 por `SpinBox.Prefix`, obsoleto en 4.8); `PhysicalFormatTests` 7/7, `PROJECT_LAUNCHER_CONTROLLER_OK` y `PROJECT_LAUNCHER_ENGINE_OK`; el usuario desconectó su mando con el launcher abierto y ya no se congela (registro: tres desconexiones atendidas). Plantillas de exportación 4.8 instaladas con su SHA-256 fijado en `Setup.ps1`; las de 4.6.3 quedan en `.tools/templates-4.6.3-stable`. Último portable: `build/portable-05cd3f05` (Godot 4.8; arranque y regresión con mando superados, aviso conocido 0xC0000409 al salir).
- **Siguiente tarea:** esperar los errores o cambios que el usuario comunique.
