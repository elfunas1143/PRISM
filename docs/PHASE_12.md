# Fase 12

Requisitos pendientes viables, pulido visual, accesibilidad, rendimiento, instalador, documentación y pruebas finales. Requisitos de origen: el punto 12 de [ROADMAP.md](ROADMAP.md), [REQUIREMENTS.md](REQUIREMENTS.md), [TESTING.md](TESTING.md) y los pendientes de [TECHNICAL_PENDING.md](TECHNICAL_PENDING.md).

| ID | Criterio | Evidencia prevista |
| --- | --- | --- |
| F12-01 | Asignación global personalizable de los atajos, por mando y teclado, con detección de conflictos y restablecimiento (REQUIREMENTS › Controles) | Pruebas del núcleo; regresión capturando un botón y una tecla |
| F12-02 | Librero: transiciones animadas de la cámara, que respetan Reducir movimiento (propuesta de la fase 6) | Regresión: la cámara sigue en camino tras moverse y llega a su encuadre |
| F12-03 | Modo consola: volver a ocultar la barra si Explorer se reinicia (límite de la fase 10) | Prueba con una barra simulada; `ConsoleLive.ps1` |
| F12-04 | Motivos de rechazo de paquetes en español e inglés (pendiente de la fase 11) | Pruebas del núcleo con código de motivo; regresión en español |
| F12-05 | Accesibilidad: nombre accesible en todos los controles sin texto; las tres interfaces usables con texto al 145 %, alto contraste y movimiento reducido | Auditoría automática en la regresión |
| F12-06 | Rendimiento: biblioteca sintética grande; medición de carga, FPS, memoria y CPU por interfaz; optimizar los cuellos de botella | `scripts/Benchmark.ps1` con un informe; resultados registrados sin afirmar objetivos no medidos |
| F12-07 | Modelos oficiales con mejor calidad: biseles, materiales PBR y detalles; evaluación de la vía con Blender | Paquete oficial 1.1 validado; regresión |
| F12-08 | Instalador de Windows por usuario, sin administrador: accesos directos, actualización que conserva los datos y desinstalación que pregunta por ellos | Prueba automática de instalar, arrancar, actualizar y desinstalar en silencio |
| F12-09 | Avisos de licencias de terceros y pantalla «Acerca de» con versión y créditos | Archivo incluido en el portable y en el instalador; regresión |
| F12-10 | Documentación de usuario en español e inglés y README actualizado | Revisión de los documentos |
| F12-11 | Pruebas finales: matriz completa, versión portable e instalador | `Test.ps1 -Desktop`, `Package.ps1`, prueba del instalador y medición de rendimiento |

## Fuera del alcance viable (se documentan, no se implementan)

- **F3-10, RetroAchievements:** requiere credenciales del usuario.
- **Catálogos poseídos de Steam y Epic, y otras tiendas:** requieren claves de API o instalaciones representativas (fase 2).
- **Pruebas en hardware que no existe en este equipo:** Windows 10, Windows 10 1809 para PDF, unidad exFAT y otras GPU.
- **Publicación:** la clave de actualizaciones, la firma de versiones y la licencia del proyecto dependen de la decisión de publicar.

## Avance

- **F12-04 (hecho):** `PackageRejectedException` y `ArchiveRejectedException` llevan el motivo en inglés (`Message`) y en español (`Spanish`). El diálogo muestra el del idioma de la interfaz. Se comprobó con pruebas del núcleo.
- **F12-03 (hecho):** `ConsoleShell.KeepHidden()` vuelve a ocultar una barra que reaparece mientras la consola está activa, salvo mientras se muestra el escritorio. Un temporizador de escena (no un nodo) lo comprueba cada 2 s solo durante el modo consola. Se verificó con pruebas unitarias y en real con `ConsoleLive.ps1`, mostrando la barra con `ShowWindow` como lo haría Explorer al reiniciar.
- **F12-02 (hecho):** la cámara del Librero se desliza 0,25 s (transformación y zoom) hacia el nuevo encuadre. Con Reducir movimiento salta, como antes. Durante el desplazamiento se construyen las cajas del recorrido. Los paneles flotantes se colocan sobre el encuadre de destino, que se guarda en los metadatos `goal` y `goal_size` de la cámara. La regresión comprueba que la cámara sigue en camino tras moverse y que llega.
- **Hallazgo:** un temporizador hijo (`Godot.Timer`) añadido a la pantalla rompía la comprobación del cursor en la regresión de escritorio. Se sustituyó por un temporizador de escena.
- **Hallazgo:** el cierre con 0xC0000409 de `amdxx64.dll` (TECHNICAL_PENDING) pasó a ocurrir siempre en el portable. `Package.ps1` lo trata ahora igual que `Test.ps1`: advierte si la prueba ya había terminado bien.

## Estado

En desarrollo (2026-12-07, Claude Code).
