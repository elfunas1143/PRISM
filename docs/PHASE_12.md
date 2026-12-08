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
- **F12-01 (hecho):** atajos reasignables por botón y tecla (`control_shortcuts`, esquema 34) con detección de conflictos y restablecimiento. La regresión captura un botón (Misc1) y una tecla (F9), comprueba que un conflicto impide guardar y que el `InputMap` cambia.
- **F12-05 (hecho):** nombres accesibles automáticos (tooltip o etiqueta precedente) y descripciones de la selección en el Librero y la XMB. La regresión audita las tres interfaces y Música con texto al 145 %, alto contraste y movimiento reducido, y cada diálogo abierto durante toda la prueba (al menos 25). Falla si queda un control enfocable sin nombre.
- **F12-09 (hecho):** `THIRD_PARTY_NOTICES.md`, `licenses/` (con las licencias de Godot escritas por el propio motor) y la pantalla «Acerca de» con versión 0.12.0, créditos y avisos.
- **F12-08 (hecho):** instalador de Inno Setup 6.7.4 por usuario (`scripts/Installer.ps1`). `scripts/InstallerTest.ps1` lo verificó en real en este equipo: instalar con accesos y entrada de Aplicaciones, arrancar, actualizar conservando los datos, desinstalar conservándolos y desinstalar con `/DELETEDATA`. La pregunta interactiva al desinstalar no se automatiza.
- **F12-10 (hecho):** guías de usuario `docs/USER_GUIDE.md` y `docs/USER_GUIDE.en.md` (se copian junto al ejecutable) y README reescrito como presentación.
- **F12-07 (hecho):**
  - Los modelos oficiales tienen cajas con biseles reales (malla propia con bordes redondeados y normales suaves).
  - Los materiales son PBR con texturas procedurales: metal cepillado, polipiel, goma ranurada y rejilla.
  - Los detalles añadidos son:
    - en el televisor portátil, perillas con marca, rejilla del altavoz, piloto y patas;
    - en el monitor, tornillos, piloto de emisión y botones rotulados;
    - en la tornamesa, esquinas metálicas, contrapeso, aguja, soporte del brazo y selector de velocidad.
  - Se mantiene el contrato de nombres (`Screen`, `Platter`, `Tonearm`).
  - El paquete oficial pasa a 1.1.0 y se actualiza solo.
  - Blender se descartó para no depender de herramientas externas y mantener los modelos reproducibles y en dominio público. `--render-official-models <carpeta>` los renderiza para revisarlos.
- **F12-06 (rendimiento):** ver la sección «Medición».
- **Hallazgo:** un temporizador hijo (`Godot.Timer`) añadido a la pantalla rompía la comprobación del cursor en la regresión de escritorio. Se sustituyó por un temporizador de escena.
- **Hallazgo:** el cierre con 0xC0000409 de `amdxx64.dll` (TECHNICAL_PENDING) pasó a ocurrir siempre en el portable. `Package.ps1` lo trata ahora igual que `Test.ps1`: advierte si la prueba ya había terminado bien.

## Medición (F12-06)

`scripts/Benchmark.ps1` mide con ventana a 1680 × 1050 (la resolución pedida, ajustada por Windows al área de trabajo).

**Condiciones**
- **Equipo:** Ryzen 7 5700X, Radeon RX 6600, Windows 11 Insider 26300.
- **Biblioteca sintética:** juegos repartidos en 12 plataformas, con portada y lomo generados.
- **Navegación:** 160 pulsaciones de la cruceta (una cada 3 fotogramas). El tiempo que se tarda en atender la pulsación cuenta en el fotograma siguiente.
- **Sin límite:** los FPS en reposo son sin límite y sin sincronización vertical.

**Resultados finales (2026-12-07)**

| Biblioteca | Interfaz | Abrir | Reposo (FPS, p95) | Navegando (FPS, p95 · peor) | RAM | VRAM | Llamadas de dibujo |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 500 | Cuadrícula | 94 ms | 1228 · 1,07 ms | 294 · 36,6 ms · 44,3 ms | 498 MB | 73 MB | 78 |
| 500 | Librero | 604 ms | 951 · 1,23 ms | 405 · 6,5 ms · 129 ms | 554 MB | 245 MB | 82 |
| 500 | XMB | 113 ms | 1472 · 0,96 ms | 355 · 8,8 ms · 10,5 ms | 559 MB | 210 MB | 46 |
| 5000 | Cuadrícula | 97 ms | 1407 · 1,08 ms | 254 · 44,2 ms · 61,1 ms | 525 MB | 73 MB | 78 |
| 5000 | Librero | 1304 ms | 916 · 1,21 ms | 109 · 23,9 ms · 237 ms | 617 MB | 283 MB | 1000 |
| 5000 | XMB | 123 ms | 1505 · 0,95 ms | 309 · 10,7 ms · 12,5 ms | 598 MB | 247 MB | 46 |

**Preparación de la biblioteca**
- **500 juegos:** 190 ms para importarlos y 6,3 s para añadir 1000 imágenes.
- **5000 juegos:** 1,5 s para importarlos y 74 s para añadir 10 000 imágenes.
- **Listar la biblioteca:** 1,9 ms con 500 juegos y 8,4 ms con 5000.

**Cuellos de botella encontrados y corregidos**
- **Agotamiento de la memoria de vídeo en el Librero con 5000 juegos:** aparecía `vmaCreateImage failed`.
  - Las carátulas expulsadas de la caché y los materiales creados en cada dibujado esperaban al recolector de basura.
  - Ahora la caché guarda los materiales y los libera al expulsarlos, y las carcasas comparten material por formato.
  - El error desapareció.
- **Paso del Librero de ~800 ms con 5000 juegos:**
  - La vista contiene más cajas (unas 550 durante el deslizamiento) que el límite de la caché (256). La caché se vaciaba entera y luego, al expulsar durante el propio dibujado, volvía a decodificar las carátulas en cada paso.
  - Ahora se expulsa lo menos reciente al final del dibujado, sin tocar lo visible.
  - El p95 bajó de 796 ms a 24 ms.
- **Sombras del Librero:** dos divisiones de sombra hasta 60 unidades en lugar de cuatro hasta 100. La portada y el lomo ya no proyectan sombra, porque van pegados a la caja. Las llamadas de dibujo bajaron de 1380 a 1000 y el reposo pasó de 757 a 916 FPS.
- **Cajas reutilizadas entre dibujados:** las que siguen a la vista se mueven en lugar de crearse de nuevo.
- **La propia medición:** antes no contaba el tiempo de atender la pulsación, que ocurre entre fotogramas, y ocultaba el problema anterior. Ya lo cuenta.

**Límites medidos que quedan**
- **Librero, primer paso a un estante nuevo:** decodifica de forma síncrona las carátulas de las cajas que aparecen. Es el peor caso, 237 ms con 5000 juegos y 129 ms con 500. Una carga asíncrona sería la mejora siguiente.
- **Librero, abrir con 5000 juegos:** 1,3 s.
- **Cuadrícula, cambio de página:** reconstruye la página. Ronda los 40 ms de p95 con cualquier tamaño de biblioteca.
- **Lo que no se midió:** no hay medidas en otras GPU, en gráficos integrados ni con el límite de FPS activo.

## Pruebas finales (F12-11, 2026-12-07, Windows 11 Insider 26300)

- **`Test.ps1 -Desktop`:** 223/223 pruebas .NET. La regresión de mando pasa sin ventana y en escritorio, con la auditoría de accesibilidad y la comprobación de Windows.
- **`Package.ps1`:** portable `build/portable-90c015fc`, con paquete oficial 1.1.0, avisos, licencias y guías. Pasan las pruebas de motor, arranque y mando. Aparece la advertencia conocida del cierre con 0xC0000409 del controlador AMD, después de que la prueba ya había terminado bien.
- **`InstallerTest.ps1` (real):** 5/5 sobre `ProjectLauncher-Setup-0.12.0.exe`. No quedan entrada de Aplicaciones, accesos ni carpetas.
- **`ConsoleLive.ps1` (real, con el portable final):** 5/5, sobre la barra de tareas real.
- **`Benchmark.ps1`:** 500 y 5000 juegos (ver «Medición»).

## Estado

**Cerrada el 2026-12-07 (Claude Code).** F12-01 a F12-11 están hechos y verificados en Windows 11. Lo que queda fuera del alcance viable y las validaciones que dependen de otro hardware o de decisiones del usuario están en TECHNICAL_PENDING.
