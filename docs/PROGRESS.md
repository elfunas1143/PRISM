# Estado inicial
Fase 0 completa. Fase 1 abierta por validación de mandos físicos y etapas del asistente que dependen de las interfaces y de incorporar más proveedores. Fase 2 abierta con importación manual, almacenamiento local, cola HTTPS y primera búsqueda de metadatos verificadas. Fases 3–12 pendientes. Ver [validaciones pendientes](TECHNICAL_PENDING.md).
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

### 2026-12-05 · Corrección del mando y primer incremento de fase 2

- La prueba del usuario encontró que el mando solo movía el foco. Se comprobó que Godot 4.6.3 asignaba la cruceta al movimiento, mientras que confirmar y volver carecían de asignaciones de mando. Ahora el botón inferior confirma, el derecho vuelve o cancela, y el stick izquierdo navega. Los campos editables incluyen teclado en pantalla.
- `Test.ps1 -Desktop` superó 15 pruebas .NET y las comprobaciones de Godot, Windows y WebView2. La comprobación adicional de Godot inyecta eventos de un segundo dispositivo y verifica menús, stick, teclado con A y B, guardado de perfil y una importación EXE sintética en la interfaz real. `Run.ps1 -Compatibility -Smoke` pasó con OpenGL. Queda por repetir la comprobación con el mando físico del usuario.
- La biblioteca compartida importa EXE, LNK, ROM/ISO, carpetas de ROM con filtro por extensiones y enlaces cloud. Permite buscar y editar títulos. Conserva registros ausentes y distingue ediciones. Cinco pruebas nuevas cubren migración, perfiles compartidos, deduplicación, edición, archivos ausentes, escaneo, enlaces y paginación.
- `Package.ps1` generó `build/portable-962d1f86/ProjectLauncher.exe` y comprobó el arranque, el mando y la importación en el ejecutable exportado. Se copió la base del portátil anterior con la API de respaldo de SQLite y se ejecutó la migración en la copia. Se preservaron todos los perfiles y la selección activa. La base original sigue en la versión 1.
- Pendientes de fase 2: tiendas, metadatos y su confirmación, recursos, almacenamiento y cola offline. El equipo tiene Steam instalado y manifiestos disponibles para probar la importación local. [Matriz de fase 2](PHASE_2.md)

### 2026-12-05 · Asistente, controles y almacenamiento local

- Fase 1. Se puede repetir el asistente del perfil activo, previsualizar y guardar ajustes de apariencia, cambiar la convención y los botones del mando, y gestionar respaldos y restablecimiento con confirmación. El respaldo se puede restaurar también desde el primer inicio. El foco sigue visible en formularios largos y en las pantallas con texto ampliado.
- Fase 2. Se adelantó el almacén local porque el asistente necesita una fuente de tamaños y tipos. Se copiaron recursos sin recomprimir, con deduplicación por SHA-256, comprobación de espacio local, filtros de almacenamiento y eliminación de copias sin referencias. El asistente muestra el espacio ocupado por recursos locales de las interfaces elegidas. Los respaldos conservan los vínculos, y las copias multimedia quedan fuera.
- `Test.ps1 -Desktop` compiló sin errores ni advertencias y superó 23 pruebas .NET. La regresión con mando simulado cambió la convención, guardó apariencia, añadió un recurso, creó un respaldo, canceló y confirmó un restablecimiento con datos ficticios, y recuperó perfil, controles, biblioteca y asociaciones. También pasaron Forward+, OpenGL, la comprobación Windows y WebView2. La revisión visual en Windows comprobó alto contraste, texto ampliado, menú de perfiles, filtros de almacenamiento y el cálculo en el asistente con una base ficticia.
- `Package.ps1` generó y comprobó `build/portable-7726f15a/ProjectLauncher.exe`. Se preparó una copia de la base de la compilación anterior y se aplicó la migración de esquema 2 a 4. Se verificaron perfiles, selección activa y biblioteca.
- Pendientes de fase 1: vistas previas y tutoriales de las interfaces reales, selector rápido, preferencias de proveedores y tipos de descarga, estimaciones de descargas y acciones que necesitan el contexto de juego. Pendientes de fase 2: tiendas, metadatos, proveedores de recursos, editor y recorte de imágenes, optimización sin pérdida y caché, descargas y su cola offline.
- Prueba física pendiente: confirmar, volver, navegación, teclado en pantalla, símbolos automáticos y aviso de desconexión/reconexión con el mando del usuario. Las integraciones de catálogo poseído de Steam y las consultas autenticadas de IGDB quedan pendientes de credenciales autorizadas. [Fase 1](PHASE_1.md) · [Fase 2](PHASE_2.md)

### 2026-12-05 · Foco de Apariencia y cambio de dispositivo

- La prueba con mando físico del usuario detectó que el foco se quedaba entre los campos de Apariencia y que el puntero seguía oculto al usar el ratón. Se definió un recorrido explícito hacia Aplicar y Cancelar. Volver cierra el desplegable activo antes que el diálogo.
- La detección de dispositivo incluye las ventanas de diálogo. Un movimiento del ratón muestra el puntero y el mando lo vuelve a ocultar. Windows permite comprobar el movimiento también fuera del cuadro mientras la ventana de la aplicación está activa.
- `Test.ps1 -Desktop` pasó las 23 pruebas .NET y el flujo de interfaz en modo headless y en una ventana real con eventos simulados. Se comprobaron Aplicar, Cancelar, Volver y la transición del puntero con movimiento de un píxel.
- `Package.ps1` verificó `build/portable-d582751f/ProjectLauncher.exe`. Se abrió con una copia de los perfiles, ajustes y biblioteca de la compilación anterior. Queda repetir con el mando y ratón físicos del usuario.

### 2026-12-05 · Preferencias de recursos y cola de enlaces HTTPS

- F1-10. El asistente permite elegir los tipos por perfil y el modo bajo demanda o anticipado. El cálculo se actualiza con la selección y cuenta cada contenido local una vez. Al desactivar recursos se ofrece conservarlos o retirar asociaciones sin uso en otros perfiles. Se conservan los originales externos.
- F2-08. Se adelantó esta dependencia porque el modo del asistente debe gobernar transferencias reales. Se agregó una cola persistente para enlaces directos, con hasta tres descargas simultáneas, reintento automático, reanudación por rango cuando el servidor lo admite y asociación al almacén deduplicado. Los respaldos excluyen los enlaces y los parciales.
- `Test.ps1 -Desktop` compiló sin errores ni advertencias y pasaron 31 pruebas .NET. Se verificaron la persistencia, la pausa por selección, la reanudación tras corte de red, el reinicio ante una respuesta completa, los reintentos, la concurrencia y la eliminación de una tarea en curso. El recorrido con mando simulado pasó en modo headless y en la ventana de Windows. También pasó la comprobación de OpenGL.
- La cola descargó un PNG de dominio público desde un servidor real y guardó exactamente 6310 bytes con la suma de comprobación publicada. La prueba usó un perfil y una biblioteca ficticios. [Archivo de prueba y suma de comprobación](https://commons.wikimedia.org/wiki/File:Example_image.png)
- `Package.ps1` verificó `build/portable-18e4413c/ProjectLauncher.exe`. Se migró una copia del esquema 4 al 6 y se comprobó la conservación de perfiles, selección activa, controles, biblioteca y referencias multimedia.
- Siguen abiertos los pendientes de fase 1 que dependen de las interfaces y los proveedores, además de la validación física del mando. Las tiendas y la confirmación de metadatos de fase 2 requieren sus integraciones. [Fase 1](PHASE_1.md) · [Fase 2](PHASE_2.md)

### 2026-12-05 · Fuente de metadatos y confirmación por juego

- F1-11 parcial. Se añadió Wikidata a la configuración del asistente y del menú general. Se puede buscar automáticamente al importar, solo al solicitar una búsqueda, o desactivar las consultas. El modo es global. Para las bases existentes se eligió el valor bajo demanda. En una instalación nueva el asistente ofrece búsqueda al importar.
- F2-06 y F2-09 parciales. Se adelantó la conexión necesaria para que la elección del asistente tenga efecto real. La tarea de búsqueda es persistente y espera cuando falla la conexión o el proveedor solicita una pausa. La ficha permite revisar, confirmar y descartar coincidencias, y editar siete campos. La aprobación conserva el título y las ediciones manuales. Los respaldos guardan la ficha aceptada y omiten las consultas pendientes.
- La prueba real de Wikidata encontró el videojuego Q17185964 y confirmó el año 2017 en una biblioteca ficticia. La consulta usó búsqueda REST y datos enlazados, sin credenciales. [Ficha de Wikidata verificada](https://www.wikidata.org/wiki/Q17185964)
- `Test.ps1 -Desktop` compiló sin advertencias ni errores y pasaron 36 pruebas .NET. Se probó con mando simulado la importación, la revisión y la confirmación en modo headless y en una ventana real. La regresión comprobó que la ficha aceptada vuelve al restaurar un respaldo. La prueba OpenGL también pasó.
- `Package.ps1` verificó `build/portable-ba4b4940/ProjectLauncher.exe`. Una copia de los datos de la versión anterior pasó del esquema 6 al 7. Se conservaron perfiles, controles, biblioteca, asociaciones de recursos y cola de descargas.
- Pendientes de fase 1: validación física del mando, vistas previas, tutoriales y selector rápido de las interfaces reales, y configuración del orden entre varios proveedores. Pendientes de fase 2: más fuentes, confirmación en lote, campos adicionales, tiendas e integraciones de recursos. [Fase 1](PHASE_1.md) · [Fase 2](PHASE_2.md)

### 2026-12-05 · Botones visibles y dos fuentes de metadatos

- El usuario confirmó que el mando funciona y detectó que el botón de confirmación quedaba fuera de la pantalla en Fuentes de metadatos. El cuadro ahora tiene un cuerpo desplazable y un pie fijo con Aplicar y Cancelar. La cruceta y Tab recorren los controles habilitados, incluidos los botones del pie.
- F1-11 y F1-12. El asistente y los ajustes guardan las fuentes activas y su orden. Biblioteca local propone fichas guardadas de otras ediciones sin conexión. Se habilita junto a Wikidata y queda primera por defecto. F2-06 y F2-09 avanzaron con la revisión de sugerencias de ambas fuentes y la confirmación sucesiva para completar campos vacíos.
- `Test.ps1 -Desktop` compiló sin errores ni advertencias y superó 40 pruebas .NET. La regresión de escritorio verificó que ambos botones caben a 640 × 360 con texto al 145 % y alto contraste. Los eventos simulados verificaron el recorrido de la cruceta, que Cancelar descarta cambios y que Aplicar y restaurar un respaldo conservan las preferencias. También pasaron el arranque con OpenGL y las comprobaciones de Windows y WebView2.
- `Package.ps1` verificó `build/portable-081a517d/ProjectLauncher.exe`. El ejecutable pasó el flujo de mando simulado en escritorio. Se migró una copia de la compilación anterior del esquema 7 al 8. Las filas de las diez tablas previas se conservaron y SQLite confirmó la integridad y las referencias.
- Fase 0 completa. La fase 1 sigue abierta por las vistas previas, los tutoriales y el selector rápido, que dependen de Cuadrícula, Librero y XMB. Queda validar con el mando físico del usuario el cuadro corregido, la detección de símbolos, la desconexión y la reconexión. La fase 2 sigue abierta por tiendas, más catálogos de metadatos y recursos, aprobación en lote, campos adicionales y edición y optimización de imágenes. La fase 3 sigue sin iniciar. [Fase 1](PHASE_1.md) · [Fase 2](PHASE_2.md)
