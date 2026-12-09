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

### 2026-12-05 · Avisos del mando y estimación de la cola

- El usuario confirmó el funcionamiento del mando, incluidos los símbolos, e indicó que no vio avisos de desconexión ni reconexión. F1-08 ahora muestra un aviso durante siete segundos tras cada cambio de conexión y actualiza el conteo en Controles. Cuando se desconecta el mando activo se recuperan los indicadores de teclado y el puntero. La reconexión mantiene el foco actual hasta que se vuelve a usar el mando.
- F1-10. Recursos y descargas tiene el mismo pie fijo que Fuentes de metadatos. La estimación del asistente muestra el uso local deduplicado y los bytes por transferir de los enlaces en cola con tamaño conocido. Los enlaces sin tamaño se cuentan por separado. El cálculo respeta los tipos elegidos y los cambios del borrador. Las estimaciones de catálogos quedan pendientes de sus integraciones de fase 2.
- `Test.ps1 -Desktop` compiló sin advertencias ni errores y superó 40 pruebas .NET. Las comprobaciones de Godot pasaron en modo headless y escritorio. La regresión inyectó la señal de conexión en Godot, verificó ambos avisos, el conteo, el puntero y el foco. En una ventana de 640 × 360 comprobó el pie de Recursos y descargas y que un enlace sin tamaño desaparece de la estimación al desactivar su tipo. También pasaron OpenGL, Windows y WebView2.
- `Package.ps1` verificó `build/portable-a6ad27dd/ProjectLauncher.exe`. El portable pasó la prueba de escritorio con señales simuladas y abrió una copia del esquema 8 de la compilación anterior. Se comprobaron las filas de las diez tablas, la integridad y las referencias.
- La fase 0 está completa. La fase 1 queda abierta por las vistas previas, los tutoriales y el selector rápido, que dependen de las interfaces de las fases 4, 6 y 7. La detección física de desconexión y reconexión queda pendiente en esta compilación. La fase 2 sigue abierta y la fase 3 sigue sin iniciar. [Fase 1](PHASE_1.md) · [Fase 2](PHASE_2.md)

### 2026-12-05 · Cuadrícula en el asistente y el arranque

- El usuario confirmó que la desconexión y la reconexión pasaron la prueba física en `portable-a6ad27dd`. Con las pruebas anteriores de navegación y símbolos queda verificado ese recorrido de F1-08.
- F1-13 parcial. La vista previa del asistente usa Cuadrícula y conserva los cambios del formulario al cerrarse. Si la biblioteca está vacía, permite recorrer ejemplos temporales. Cuadrícula se abre al iniciar si es la interfaz predeterminada. El tutorial se guarda por perfil e interfaz y se incluye en respaldos. El selector rápido abre Cuadrícula cuando está habilitada y marca Librero y XMB como pendientes.
- F4-01 y F4-02 parciales. Se adelantó la navegación inicial de Cuadrícula porque F1-13 requiere una vista real. Usa la biblioteca compartida, pagina los juegos, muestra iconos y arte estático local, permite ajustar u ocultar la presentación y abre la ficha del juego seleccionado. La fase 4 conserva pendientes sus diseños editables, carpetas, colecciones, widgets, modos de desplazamiento e integraciones de inspección.
- `Test.ps1 -Desktop` compiló sin advertencias ni errores y superó las 40 pruebas .NET. La regresión de Godot verificó la vista previa y su navegación, el arranque en Cuadrícula, la persistencia y restauración del tutorial, el uso de arte local, el selector, la ficha, Opciones y el paso a la última página. El recorrido pasó en modo headless, Forward+ y OpenGL. También pasaron Windows y WebView2.
- `Package.ps1` generó `build/portable-08e77f22/ProjectLauncher.exe`. El portable superó el recorrido automatizado en escritorio. Una copia de los datos anteriores pasó del esquema 8 al 9 y conservó las filas de las diez tablas previas. SQLite validó su integridad y referencias.
- Fase 0 completa. Fase 1 abierta por la integración de Librero y XMB en el asistente, sus tutoriales y el selector. Fase 2 sigue abierta y la fase 3 sigue sin iniciar. La fase 4 tiene únicamente el incremento adelantado de Cuadrícula. Falta la revisión física del nuevo recorrido de Cuadrícula con el mando. [Fase 1](PHASE_1.md) · [Cuadrícula](INTERFACE_GRID.md)

### 2026-12-05 · Foco inferior de Cuadrícula y primera integración de XMB

- El usuario confirmó el recorrido de Cuadrícula con el mando, salvo el acceso a Anterior y Ocultar presentación. Se definió un recorrido explícito hacia el pie al pulsar abajo desde la última fila. Izquierda y derecha alcanzan los botones disponibles, y arriba devuelve el foco a la ficha seleccionada. Desde la primera fila, arriba lleva al menú superior.
- F1-13 avanzó con la segunda vista real. XMB usa la biblioteca por plataformas y admite navegación circular en ambos ejes. Se conectó al asistente, al arranque y al selector rápido. El tutorial se guarda por perfil e interfaz. Confirmar un juego abre su ficha y volver recupera la plataforma y el juego seleccionados.
- F7-01 y F7-02 parciales. Se adelantaron la navegación y el fondo local para comprobar XMB desde el asistente. El fondo aparece tras tres segundos y se retira al cambiar de selección. El fondo base reduce el movimiento según los ajustes del perfil. Siguen pendientes los iconos específicos de consola, las colecciones personalizadas, el audio, la presentación 3D y el lanzamiento.
- `Test.ps1 -Desktop` compiló sin avisos ni errores y superó 40 pruebas .NET. La regresión verificó el paso directo desde la última fila a Ocultar presentación y Anterior, el retorno por arriba, el cambio entre interfaces, la navegación circular en XMB y el temporizador con arte local. XMB se comprobó a 640 × 360 con texto al 145 %. Pasaron los recorridos headless, Forward+ y OpenGL, además de Windows y WebView2.
- `Package.ps1` verificó `build/portable-89d2ee05/ProjectLauncher.exe`. El ejecutable pasó el recorrido de escritorio y abrió una copia verificada de las once tablas de la base anterior con esquema 9.
- Fase 0 completa. Fase 1 abierta por Librero. Las fases 2 y 3 conservan sus pendientes del orden de desarrollo. El foco inferior corregido y los nuevos recorridos de XMB quedan por validar con el mando físico. [Fase 1](PHASE_1.md) · [Cuadrícula](INTERFACE_GRID.md) · [XMB](INTERFACE_XMB.md)

### 2026-12-06 · Barra superior de XMB y Librero integrado

- El usuario confirmó el recorrido físico de Cuadrícula y XMB, con una excepción en la barra superior de XMB. El botón superior del mando o F3 enfoca Interfaces. Izquierda y derecha recorren los tres botones superiores. Abajo vuelve al juego seleccionado. Cuando el botón superior se usa para confirmar o volver, L3 toma su función de acceso a la barra.
- F1-13 y primera parte de F6-01/F6-02. Librero abre juegos reales agrupados por plataforma en una habitación 3D. El ancho del mueble depende de la fila más larga. La cámara sigue la selección, la ficha elegida sobresale y se puede abrir su ficha de metadatos. Se conectaron la vista previa, el tutorial por perfil, el arranque y el selector rápido de las tres interfaces. El catálogo usa fichas de tamaño común mientras se completan los modelos físicos por edición.
- `Test.ps1 -Desktop` compiló sin avisos ni errores y superó las 40 pruebas .NET. La regresión recorrió la barra de XMB con el mando simulado, abrió el selector, verificó el acceso alternativo por L3, midió el fondo temporizado y comprobó la navegación circular. En Librero verificó geometría, renderizado, desplazamiento de cámara, selección por ratón, ficha, restauración de la selección y persistencia del tutorial. Pasaron Godot sin ventana, Forward+, WebView2 y la repetición aislada con OpenGL. La primera ejecución OpenGL en paralelo con la exportación quedó detenida. [Pendientes técnicos](TECHNICAL_PENDING.md)
- `Package.ps1` verificó `build/portable-49ed4a4a/ProjectLauncher.exe`. El portable pasó el recorrido de escritorio y abrió una copia del esquema 9 con las filas e integridad de las once tablas verificadas.
- Fase 0 completa. La implementación de fase 1 queda verificada automáticamente. Para cerrar la validación física, falta probar la barra de XMB corregida y recorrer Librero con el mando. Fase 2 abierta por tiendas, metadatos y recursos pendientes. Fase 3 sin iniciar. [Fase 1](PHASE_1.md) · [Librero](INTERFACE_SHELF.md)

### 2026-12-06 · Navegación directa a la barra de XMB

- En la prueba física se confirmó el recorrido de Librero y se volvió a detectar que Interfaces, Biblioteca y Menú quedaban fuera del recorrido direccional de XMB. Pulsar arriba desde el primer juego enfoca ahora Interfaces directamente. Un contorno indica el botón elegido. Izquierda y derecha recorren la barra, abajo conserva el juego seleccionado y arriba salta al último de la plataforma. Los atajos siguen disponibles.
- La Biblioteca guarda el contexto de entrada desde Cuadrícula, Librero y XMB. Volver recupera la selección de la vista. Entrar en fichas, recursos e importación y regresar mantiene la búsqueda y página de Biblioteca.
- `Test.ps1 -Desktop` compiló sin avisos ni errores y pasaron 40 pruebas .NET. El recorrido con cruceta y stick alcanzó los botones de XMB, abrió Interfaces, Biblioteca y Menú, y comprobó el regreso desde recursos a la búsqueda y después al mismo juego de XMB. También pasaron Forward+, OpenGL y WebView2.
- `Package.ps1` verificó `build/portable-664e0915/ProjectLauncher.exe`. El portátil pasó el recorrido de escritorio y abrió una copia de los datos anteriores. Se verificaron las once tablas del esquema 9.
- La fase 0 está completa. La implementación de fase 1 está verificada automáticamente y el recorrido de la barra corregida queda pendiente con el mando físico. Sigue abierta la fase 2 por tiendas, metadatos y recursos. La fase 3 sigue sin iniciar. [Fase 1](PHASE_1.md) · [Controles de XMB](INTERFACE_XMB.md)

### 2026-12-06 · Cierre de fase 1 y metadatos en lote

- El usuario confirmó que pasó la prueba física pendiente de la barra superior de XMB. La fase 1 queda cerrada junto con la fase 0.
- F2-10. Biblioteca de juegos permite revisar propuestas listas, marcar una coincidencia por juego y aplicar las elegidas de una vez. Si cambió alguna propuesta después de marcarla, la transacción revierte todo el lote. Los valores manuales y los campos existentes se conservan.
- F2-11. La edición manual en lote permite seleccionar juegos y cambiar uno de los siete campos existentes. Antes de aplicar se revisan el valor y los títulos incluidos. Cancelar es la opción inicial. El campo editado queda protegido contra propuestas posteriores, incluso si la edición lo deja vacío.
- `Test.ps1 -Desktop` compiló sin avisos ni errores y superó 42 pruebas .NET. Se comprobó la reversión ante una propuesta obsoleta, un juego ausente o un valor inválido. Con mando simulado se verificó que marcar no aplica cambios, que el lote omite los juegos sin marcar y que se puede cancelar o confirmar una edición manual. Pasaron las comprobaciones sin ventana, de escritorio, OpenGL y WebView2.
- `Package.ps1` verificó `build/portable-c69db2ce/ProjectLauncher.exe`. El portable pasó el recorrido de escritorio y abrió una copia verificada de las once tablas del esquema 9.
- La fase 2 sigue abierta por tiendas, catálogos y campos adicionales, y los flujos pendientes de recursos. La fase 3 sigue sin iniciar. [Fase 2](PHASE_2.md)

### 2026-12-06 · Importación de juegos instalados de Steam

- F2-05 parcial. Biblioteca detecta el cliente y sus bibliotecas locales, muestra una vista previa e importa los juegos instalados que puede clasificar. El filtro por origen separa Steam de ejecutables, ROM y enlaces cloud. La actualización automática es opcional y se ejecuta al abrir y cada cinco minutos.
- Las pruebas con archivos ficticios cubrieron varias bibliotecas, productos auxiliares, datos incompletos, cambios de unidad, desinstalación, conservación del título manual y activación y desactivación de la actualización. La instalación real se leyó en modo de solo lectura y produjo 15 juegos, 2 productos auxiliares y 0 productos sin clasificar. Los 15 juegos se importaron a una base desechable.
- La compilación con dependencias fijadas y las 45 pruebas .NET pasaron. El recorrido en Godot comprobó con mando simulado la detección, la importación, el filtro por origen y la opción de actualización. Pasaron los modos sin ventana, Forward+ y OpenGL, además de Windows y WebView2.
- `Package.ps1` generó `build/portable-e5655b64/ProjectLauncher.exe`. La exportación usa archivos de bloqueo separados. La compilación bloqueada pasó antes y después de empaquetar y los archivos de desarrollo conservaron su suma de comprobación. El portátil pasó el recorrido de escritorio y migró una copia de los datos del esquema 9 al 10. Se verificaron la integridad, las referencias y las filas de las once tablas anteriores.
- Las fases 0 y 1 están completas. En fase 2 quedan pendientes el catálogo poseído de Steam y las otras tiendas, los proveedores y campos adicionales de metadatos, y la edición y optimización de recursos. El lanzamiento de juegos sigue en la fase 3. [Fase 2](PHASE_2.md)

### 2026-12-06 · Editor de imágenes de la biblioteca

- F2-12. Recursos del juego permite recortar con el ratón o ajustar los márgenes en píxeles con el mando, aplicar proporciones predefinidas, girar de 90° en 90°, escalar y cambiar brillo, contraste y saturación. La vista previa muestra el encuadre y los ajustes de color. Guardar y Cancelar siguen visibles con los controles desplazados.
- SQLite guarda la asociación de la edición PNG por separado. Las presentaciones usan la edición mientras esté disponible. Se conserva el original, se puede restaurar y los archivos compartidos se limpian cuando pierden su última referencia. El editor admite PNG, JPEG, WebP estático y BMP con los límites documentados. [Recursos multimedia](MULTIMEDIA.md)
- `Test.ps1 -Desktop` compiló sin advertencias ni errores y superó 46 pruebas .NET. Godot comprobó los píxeles y dimensiones después de girar, recortar y escalar, el ajuste de saturación, la cancelación, la recuperación del original y la visibilidad de las acciones. Pasaron las comprobaciones sin ventana, en Forward+, de Windows y de WebView2. Se usó un mando simulado.
- `Package.ps1` generó `build/portable-e308153e/ProjectLauncher.exe`. El ejecutable verificó el arranque y el recorrido de mando, también en escritorio con Forward+ y OpenGL. Al abrir una copia del portable anterior se verificaron el paso del esquema 10 al 11, las filas de las 13 tablas previas, la integridad y las claves foráneas.
- Las fases 0 y 1 están completas. La fase 2 continúa abierta por las tiendas pendientes, la cobertura de metadatos, los proveedores de imágenes, la división automática de carátulas, la optimización y las cachés. La fase 3 sigue sin iniciar. [Fase 2](PHASE_2.md)

### 2026-12-06 · División de carátulas completas

- F2-13. Al seleccionar una carátula completa, la biblioteca propone dos cortes con el lomo centrado. La vista previa muestra las tres piezas. El mando, teclado y ratón permiten ajustar los cortes por píxel y cambiar el lado de la portada. El cálculo inicial usa la proporción del ancho de la imagen. [Recursos multimedia](MULTIMEDIA.md)
- Guardar crea las tres piezas PNG en una transacción. Si ya existen piezas, el botón indica el reemplazo. Se conserva la carátula completa y el guardado comprueba que la imagen de origen siga siendo la revisada. Cada pieza se puede editar desde Recursos del juego.
- `Test.ps1 -Desktop` compiló sin avisos ni errores y pasó 47 pruebas .NET. La regresión de Godot comprobó la propuesta, la corrección por cruceta, el cambio de lado, las dimensiones y los píxeles de las piezas, la cancelación del reemplazo y la conservación de la carátula. Pasaron Godot sin ventana, Forward+, Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-bbf48c69/ProjectLauncher.exe`. El recorrido del portable con mando simulado pasó en Forward+ y OpenGL. El portable abrió una copia del esquema 11 y conservó las filas de las 14 tablas. SQLite verificó la integridad y las claves foráneas.
- Las fases 0 y 1 están completas. La fase 2 sigue abierta por las tiendas pendientes, la cobertura de metadatos, los proveedores de recursos, la optimización sin pérdida y las cachés. La fase 3 sigue sin iniciar. [Fase 2](PHASE_2.md)

### 2026-12-06 · Caché de presentación

- F2-14. Cuadrícula, XMB y Librero reutilizan derivados PNG según el hash del recurso y el tamaño de destino. Se escriben en segundo plano cuando una vista reduce una imagen y se regeneran si el archivo temporal falta o está dañado. Los cambios en la imagen efectiva reciben su propia entrada.
- Almacenamiento muestra el recuento y el tamaño de la caché por separado. El usuario puede vaciarla desde esa pantalla. Al iniciar la aplicación y una vez al día se revisan los derivados con 30 días sin uso. Los archivos de recursos y los parciales de descarga se conservan. [Recursos multimedia](MULTIMEDIA.md)
- `Test.ps1 -Desktop` compiló sin avisos ni errores y superó 48 pruebas .NET. Se verificaron la reutilización por contenido, el rechazo de datos dañados, la caducidad y el alcance de la limpieza. Godot comprobó la generación de las vistas y sus píxeles antes y después de editar, y la limpieza mediante mando simulado. Pasaron las comprobaciones sin ventana, Forward+, Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-0ecc528d/ProjectLauncher.exe`. El recorrido de escritorio del exportado pasó en Forward+ y OpenGL. Se abrió una copia del portable anterior con esquema 11 y se comprobaron los registros de las 14 tablas, la integridad y las claves foráneas.
- Las fases 0 y 1 están completas. La fase 2 sigue abierta por tiendas, ampliación de metadatos, proveedores de recursos y optimización sin pérdida de originales. La fase 3 sigue sin iniciar. [Fase 2](PHASE_2.md)

### 2026-12-06 · Compresión sin pérdida de recursos nuevos

- F2-15. Las importaciones, las descargas y las ediciones nuevas habilitan la compresión transparente de Windows al escribir una copia administrada de 64 KiB a 30 GiB. Los archivos conservan sus bytes, tamaño lógico y SHA-256. Una unidad incompatible conserva la escritura normal. No cambió el esquema ni la ubicación de los objetos.
- Almacenamiento muestra los bytes ahorrados por compresión y deduplica el recuento por hash dentro del filtro. La prueba con un BMP sintético en NTFS midió 135 222 bytes de ahorro sobre 147 510 bytes lógicos. El original externo y los objetos de versiones anteriores conservan su estado.
- `Test.ps1 -Desktop` compiló sin advertencias ni errores y superó 50 pruebas .NET. Las pruebas nuevas verificaron contenido y hash exactos, deduplicación y limpieza al retirar la última referencia, y la ruta común de las importaciones y descargas. Pasaron Godot sin ventana, Forward+, Windows y WebView2. La ejecución restringida no pudo conectar con el proceso de pruebas y se repitió con permisos de ejecución.
- `Package.ps1` generó y verificó `build/portable-09a56b5a/ProjectLauncher.exe`. El recorrido con mando simulado del portable pasó en Forward+ y OpenGL. El ejecutable abrió una copia del esquema 11 y conservó las filas de sus 14 tablas. SQLite validó la integridad y las claves foráneas.
- Las fases 0 y 1 están completas. La fase 2 sigue abierta por tiendas, cobertura de metadatos, proveedores de recursos y optimización de objetos ya guardados o en volúmenes sin compresión transparente. La fase 3 sigue sin iniciar. [Fase 2](PHASE_2.md)

### 2026-12-06 · Ampliación de la ficha de juego

- F2-16. La ficha pasó de 7 a 22 campos compartidos. La edición individual usa un formulario desplazable con Guardar y Cancelar fijos. Los campos nuevos también se pueden editar en lote. La fecha completa valida el calendario y el número de discos debe ser un entero positivo. La migración amplía la máscara de edición manual y conserva los registros existentes.
- Wikidata propone nuevos datos cuando están disponibles. La consulta real de Q17185964 recuperó la fecha 2017-03-03 y la franquicia The Legend of Zelda. El servicio limitó peticiones de etiquetas, de modo que el modo, los idiomas y la clasificación quedaron sin verificar en línea. Se comprobaron con respuestas de prueba. Ante el límite, el proveedor conserva los campos recibidos y respeta la pausa antes de consultar de nuevo. [Ficha de prueba en Wikidata](https://www.wikidata.org/wiki/Q17185964)
- `Test.ps1 -Desktop` compiló sin advertencias ni errores y pasó 52 pruebas .NET. Las pruebas comprobaron la migración de un registro anterior, el respaldo de campos ampliados, los borrados manuales protegidos y el tratamiento del límite de Wikidata. El recorrido con mando simulado comprobó la edición individual, el acceso a Guardar tras el último campo y la edición en lote de un campo nuevo. También pasaron Godot sin ventana, Forward+, Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-353b9cd6/ProjectLauncher.exe`. El recorrido de escritorio del ejecutable pasó en Forward+ y OpenGL. El portable migró una copia del esquema 11 al 12 y conservó las filas de las 14 tablas. Se validaron la integridad y las claves foráneas.
- Las fases 0 y 1 están completas. La fase 2 sigue abierta por tiendas, fuentes adicionales de metadatos, valoraciones y preferencias personales, proveedores de recursos y optimización pendiente. La fase 3 sigue sin iniciar. [Fase 2](PHASE_2.md)

### 2026-12-06 · Favoritos, valoración y estado por perfil

- F2-17. La ficha de juego ofrece **Mis datos del juego**. Permite marcar un favorito, guardar o quitar una valoración de 1 a 5 y asignar Pendiente, Jugando, Completado o Abandonado. Los datos pertenecen al perfil local y a la edición seleccionada. El respaldo incluye los datos personales.
- La biblioteca muestra los favoritos y el estado guardado y permite filtrar por favoritos o por cualquiera de los cuatro estados. Los filtros se combinan con el título y el origen y se conservan al volver de la ficha. [Fase 2](PHASE_2.md)
- `Test.ps1 -Desktop` compiló sin advertencias ni errores y pasó 53 pruebas .NET. Se comprobó el aislamiento entre dos perfiles y dos ediciones, la eliminación de una valoración y un favorito, los filtros y la restauración del respaldo. Con mando simulado se verificó la navegación por los tres campos, Guardar, Cancelar y el filtro de favoritos. Pasaron Godot sin ventana, Forward+, Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-af6b45d2/ProjectLauncher.exe`. El recorrido de escritorio del portable pasó en Forward+ y OpenGL. El ejecutable migró una copia del esquema 12 al 13 y conservó las filas de las 14 tablas previas. SQLite validó su integridad y claves foráneas.
- Las fases 0 y 1 están completas. En fase 2 siguen pendientes las valoraciones externas, tiendas y otros proveedores de metadatos y recursos, y la optimización pendiente. La fase 3 sigue sin iniciar. El seguimiento de sesiones pertenece al flujo de lanzamiento.

### 2026-12-06 · Valoraciones externas e identificadores de catálogo

- F2-18. Wikidata propone valoraciones externas e identificadores de catálogo. Se conservan la escala y la plataforma declaradas y se distinguen el promedio de la crítica y el porcentaje de recomendación cuando el origen registra el método. Las valoraciones de elementos parciales y las obsoletas se omiten. La ficha permite corregir o vaciar el campo individualmente y en lote.
- La consulta real del juego Q17185964 devolvió, entre otros datos, 96/100 como promedio de la crítica, 96 % de recomendación y el identificador OpenCritic 1548. Una etiqueta de plataforma quedó sin resolver y se mostró su ID. [Ficha de prueba en Wikidata](https://www.wikidata.org/wiki/Q17185964)
- `Test.ps1 -Desktop` compiló sin avisos ni errores y pasó 54 pruebas .NET. Se comprobó el filtrado y la deduplicación de puntuaciones, el respaldo, el borrado manual protegido y la independencia de la valoración personal. Con mando simulado se comprobó que una sugerencia espera confirmación, se puede editar y se conserva al cambiar la valoración personal. Pasaron Godot sin ventana, Forward+, Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-2ca59756/ProjectLauncher.exe`. El recorrido de escritorio del portable pasó en Forward+ y OpenGL. El ejecutable abrió una copia de los datos anteriores con esquema 13 y conservó las filas de las 15 tablas. SQLite validó la integridad y las claves foráneas.
- Las fases 0 y 1 están completas. La fase 2 sigue abierta por tiendas, proveedores adicionales de metadatos y recursos, y la optimización de objetos ya guardados o en volúmenes sin compresión transparente. La fase 3 sigue sin iniciar. [Fase 2](PHASE_2.md)

### 2026-12-06 · Importación de juegos instalados de Epic Games

- F2-05 parcial. Biblioteca detecta instalaciones de Epic leyendo manifiestos locales `.item`, muestra una vista previa e importa los juegos confirmados. El filtro por origen muestra los registros de Epic. La actualización opcional se ejecuta al abrir y cada cinco minutos, y se puede desactivar. Un juego movido o desinstalado conserva su ficha y sus datos personales.
- La prueba local leyó un manifiesto real, detectó un juego instalado y lo importó a una base desechable. Se comprobaron las sumas de los manifiestos antes y después. Las pruebas sintéticas cubrieron complementos, herramientas, instalaciones incompletas, rutas fuera de la carpeta, cambios después de la vista previa, cambios de ubicación, lecturas parciales y desinstalación.
- `Test.ps1 -Desktop` compiló sin advertencias ni errores y pasó 56 pruebas .NET. Con mando simulado se verificaron la detección, la importación y el filtro de Epic, además de la regresión de Steam. Pasaron Godot sin ventana, Forward+, Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-a0d293ae/ProjectLauncher.exe`. El recorrido del ejecutable pasó en Forward+ y OpenGL. El portable migró una copia del esquema 13 al 14 y conservó las filas de las 15 tablas anteriores. SQLite validó su integridad y claves foráneas.
- Las fases 0 y 1 están completas. La fase 2 sigue abierta por los catálogos poseídos de Steam y Epic, las otras tiendas, los proveedores de metadatos y recursos que faltan y la optimización pendiente. Epic se verificó con el formato `.item` del equipo. La fase 3 sigue sin iniciar. [Fase 2](PHASE_2.md)

### 2026-12-06 · Arte local de Steam y optimización de recursos existentes

- F2-19. Desde Recursos del juego, una ficha de Steam puede buscar arte de su App ID, revisar las imágenes candidatas y copiar las escogidas. Se detectan iconos, logos, tarjetas, fondos y portadas en los formatos planos y por carpeta de la caché. Se conservan las asociaciones existentes.
- La prueba con Steam real detectó 13 juegos instalados y 45 candidatos. Se copiaron las 45 imágenes a una biblioteca desechable y se compararon las sumas de las imágenes originales y almacenadas.
- F2-20. Almacenamiento permite comprimir recursos ya guardados en unidades compatibles. Solo se sustituye una copia administrada cuando la versión comprimida ocupa menos y se verifican su SHA-256 y longitud. Los originales externos y los vínculos de juegos se conservan.
- `Test.ps1 -Desktop` compiló sin avisos ni errores y pasó 58 pruebas .NET. Las pruebas cubrieron el filtrado por App ID, la conservación de recursos personalizados, la deduplicación y la optimización de un objeto anterior compartido. Con mando simulado se comprobó la selección y copia de un fondo desde la caché. Pasaron Godot sin ventana, Forward+, Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-f9f11974/ProjectLauncher.exe`. El recorrido del portable pasó en Forward+ y OpenGL. El ejecutable abrió una copia de la base anterior con esquema 14 y conservó las filas de las 17 tablas. SQLite validó la integridad y las claves foráneas.
- La fase 2 sigue abierta por los catálogos poseídos, otras tiendas y proveedores, las preferencias regionales de arte y la optimización en volúmenes sin compresión transparente. No se detectaron instalaciones de prueba en las ubicaciones revisadas de GOG, Ubisoft, Battle.net, Xbox, EA y Amazon. La fase 3 sigue sin iniciar. [Fase 2](PHASE_2.md)

### 2026-12-06 · Búsqueda y descarga desde Wikimedia Commons

- F2-21. **Recursos del juego** permite buscar imágenes en Commons por título o nombre de archivo. El catálogo muestra originales raster con CC0 y permite consultar la ficha antes de elegir un tipo de recurso. La cola conserva la preferencia del perfil y comprueba el checksum registrado. La asociación guarda un enlace a la ficha original.
- La prueba real encontró la captura CC0 de Anarch por título y por nombre exacto. Se descargaron 82 305 bytes en una biblioteca desechable y se verificaron el checksum y el enlace de origen. [Captura de prueba en Commons](https://commons.wikimedia.org/wiki/File:Anarch_screenshot.png)
- `Test.ps1 -Desktop` compiló sin avisos ni errores y pasó 60 pruebas .NET. Se verificaron el filtrado de licencias, los formatos, el límite de tamaño, el rechazo de una descarga modificada y la conservación de la fuente en el respaldo. Con mando simulado se comprobó el acceso a Commons desde Recursos y la cancelación del diálogo. Pasaron Godot sin ventana, Forward+, Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-de0bb36c/ProjectLauncher.exe`. El recorrido del ejecutable pasó en Forward+ y OpenGL. El portable migró una copia de los datos del esquema 14 al 15 y conservó las filas y los valores previos de las 17 tablas. SQLite validó la integridad y las claves foráneas.
- Las fases 0 y 1 están completas. La fase 2 sigue abierta por los catálogos poseídos, otras tiendas, otros proveedores de metadatos y recursos, la prioridad regional y la optimización en unidades sin compresión transparente. La fase 3 sigue sin iniciar. [Fase 2](PHASE_2.md)

### 2026-12-06 · Prioridad regional del arte de Steam

- F2-22. El usuario puede guardar una región global y elegir una excepción para un juego de Steam. Se ordenan primero las variantes de esa región y después las imágenes sin etiqueta. La vista previa conserva la selección manual de las demás variantes. Una búsqueda nueva toma la preferencia vigente.
- La prueba de solo lectura de la caché real confirmó la prioridad en 57 combinaciones de juego y tipo para España y en 26 para América Latina. Las variantes de Brasil, Japón y Corea del Sur usan los códigos documentados por Steam. [Idiomas de Steamworks](https://partner.steamgames.com/doc/store/localization/languages)
- `Test.ps1 -Desktop` compiló sin avisos ni errores y pasó 62 pruebas .NET. Se verificaron el orden, el arte genérico de reserva, el respaldo, el restablecimiento y la herencia. El mando simulado guardó España como preferencia global y América Latina para un juego, y copió la imagen de esa variante. Pasaron Godot sin ventana, Forward+, Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-f4a7fecc/ProjectLauncher.exe`. El recorrido de escritorio del portable pasó en Forward+ y OpenGL. El ejecutable migró una copia del esquema 15 al 16 y conservó las filas de las 17 tablas anteriores. SQLite validó las claves foráneas y la integridad.
- Las fases 0 y 1 están completas. La fase 2 sigue abierta por los catálogos poseídos, otras tiendas y proveedores, la prioridad regional fuera de Steam y la optimización en unidades sin compresión transparente. La fase 3 sigue sin iniciar. [Fase 2](PHASE_2.md)

### 2026-12-06 · Compresión independiente del volumen

- F2-23. El almacenamiento usa Brotli como alternativa cuando Windows rechaza la compresión nativa. **Preferir compresión portátil** permite usarla en unidades compatibles con ambas opciones. Se conserva el hash original y se descarta la versión comprimida si no reduce el tamaño. El modo también puede aplicarse a archivos existentes desde Almacenamiento.
- Al copiar una biblioteca de prueba a otra carpeta se recuperaron los 262 144 bytes originales de un BMP sintético de datos repetidos. Su representación tenía 60 bytes y se verificó el SHA-256. El cálculo expresa el tamaño del archivo codificado y no la asignación de clústeres de la unidad.
- `Test.ps1 -Desktop` compiló sin avisos ni errores y superó 64 pruebas .NET. Se comprobaron la lectura y recuperación de datos dañados, la deduplicación, el archivo incomprimible y la optimización de una copia antigua. El recorrido con mando simulado activó la preferencia y Godot cargó un BMP comprimido con sus dimensiones y píxeles originales. Pasaron Windows y WebView2.
- Verificación en una sesión posterior de Claude Code: `Build.ps1 -Restore` compiló sin avisos ni errores y `Test.ps1 -Desktop` repitió las 64 pruebas .NET, la regresión de mando sin ventana y en escritorio, Forward+, Windows y WebView2. `Package.ps1` generó y verificó `build/portable-f85d7db3/ProjectLauncher.exe` con arranque, base de datos y mando simulado. El portable migró una copia de los datos de `portable-f4a7fecc` del esquema 16 al 17 y conservó las filas de las 19 tablas anteriores. SQLite validó la integridad y las claves foráneas. La repetición del recorrido del portable con OpenGL no se ejecutó en esta verificación.
- Se verificó el modo portátil en NTFS. El equipo solo tiene volúmenes NTFS, por lo que falta la validación con una unidad exFAT real. Las fases 0 y 1 están completas. La fase 2 conserva los pendientes de tiendas, catálogos poseídos, proveedores y prioridad regional fuera de Steam. La fase 3 sigue sin iniciar. [Fase 2](PHASE_2.md)

### 2026-12-06 · Fase 3, primer incremento: lanzamiento y sesiones observadas

- Sesión de Claude Code. Se verificó y confirmó F2-23 de Codex (`d3557cf`) y se estableció la continuidad entre agentes con docs/HANDOFF.md (`5bb375e`). La fase 2 queda abierta solo por pendientes bloqueados u opcionales y comienza la fase 3. [Matriz de fase 3](PHASE_3.md)
- F3-01. La ficha del juego, común a Biblioteca, Cuadrícula, Librero y XMB, tiene **Jugar** como primera acción. Los EXE se inician con su carpeta como directorio de trabajo y los LNK mediante Windows. Antes de lanzar se comprueba la cabecera del ejecutable: un archivo que no es un programa de Windows de 32 o 64 bits se rechaza con un mensaje propio, sin que Windows muestre su diálogo de aplicación incompatible. El usuario detectó ese diálogo durante el empaquetado. Cada intento se registra en `data/logs/launch.log` sin rutas ni secretos.
- F3-02 y F3-03. Los enlaces cloud se abren en el navegador. Steam usa `steam://rungameid` y `steam://install`, y Epic el URI del cliente con el identificador guardado al importar. Implementados sin verificar con los clientes reales: falta la prueba manual de lanzar e instalar desde Steam y Epic.
- F3-06. Las sesiones se guardan por perfil y juego en el esquema 18. La duración va desde la primera hasta la última vez que se observa el juego: el proceso iniciado o, para tiendas y lanzadores intermedios, procesos cuya imagen está en la carpeta de instalación, excluyendo carpetas raíz, del sistema, compartidas o del propio launcher. Sin observación, la partida se cuenta sin duración. Si el launcher se cierra, se conserva lo observado. La ficha muestra tiempo jugado, última partida y número de partidas.
- F3-07 parcial. Mientras un juego observado tiene el primer plano, el launcher deja de dibujar y reduce su consumo; vuelve a dibujar al recuperar el foco. Al terminar el juego, la ventana vuelve al frente con el foco en Jugar, y Volver regresa a la interfaz con el mismo juego seleccionado.
- `Test.ps1 -Desktop` compiló sin avisos ni errores y pasó 72 pruebas .NET. Las nuevas usan copias de `whoami.exe` y `cmd.exe` para iniciar procesos reales, seguir un juego iniciado por otro programa, cancelar durante el juego, cerrar sesiones interrumpidas, separar perfiles y restaurar respaldos. La regresión de mando, sin ventana y en escritorio, comprueba el rechazo del EXE sintético y un lanzamiento real desde XMB con sesión medida, retorno del foco y de la selección. Pasaron Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-83afd2d9/ProjectLauncher.exe`. El portable migró una copia del esquema 17 al 18 y conservó las filas de las 20 tablas anteriores. SQLite validó la integridad y las claves foráneas.
- Pendiente de prueba manual: lanzar un juego real de Steam y otro de Epic, comprobar que el launcher deja de dibujar durante la partida y que vuelve al frente al cerrar el juego. Siguen F3-04 y F3-05 (emuladores), F3-08 (lanzamiento directo, pendiente de la decisión del usuario) y F3-09 (estadísticas).

### 2026-12-06 · Lanzamiento directo desde las interfaces

- El usuario confirmó que funcionan el lanzamiento de juegos reales de Steam y Epic, la suspensión del renderizado y el retorno al launcher del portable `portable-83afd2d9`. Decidió que Confirmar inicie el juego directamente.
- F3-08. Confirmar en Cuadrícula, Librero y XMB inicia el juego seleccionado y muestra el resultado bajo la vista. Al terminar, el foco vuelve al mismo juego. La barra superior de las tres interfaces incluye **Ficha**; en Cuadrícula también está en Opciones. Los tutoriales se actualizaron en español e inglés.
- La regresión registra los enlaces y URI de tiendas sin entregarlos a Windows, de modo que no abre el navegador ni los clientes. El tope de seguridad de la regresión de mando pasó de 1200 a 2400 fotogramas porque el recorrido completo ya rozaba el límite; el portable mantiene su límite de 30 s.
- `Test.ps1 -Desktop` compiló sin avisos ni errores y pasó 72 pruebas .NET. La regresión de mando, sin ventana y en escritorio, comprobó el lanzamiento con Confirmar en las tres interfaces (EXE inválido en Cuadrícula y XMB, enlace cloud en Librero y un proceso real medido en XMB), el botón Ficha y el retorno a la selección. Pasaron Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-2a247ad3/ProjectLauncher.exe`. No cambió el esquema.

### 2026-12-06 · Emuladores y lanzamiento de ROM

- F3-04. **Perfiles locales → Emuladores** permite añadir, editar y eliminar emuladores instalados con nombre, ejecutable, plantilla de argumentos y plataformas. Cada plataforma de la biblioteca se marca como No usar, Usar o Predeterminado, y se pueden escribir otras. Se rechazan rutas relativas o de red, archivos que no son .exe de Windows, ejecutables ausentes, nombres repetidos y comillas sin cerrar. Esquema 19.
- F3-05. Las ROM se lanzan con el emulador elegido para el juego o el predeterminado de su plataforma. La plantilla se divide en argumentos independientes y se pasan sin intérprete de comandos; `{rom}`, `{romdir}` y `{romname}` se sustituyen dentro de cada argumento. La ficha de una ROM muestra el emulador en uso y **Emulador del juego** guarda la elección y argumentos propios por juego y emulador. Sin emulador, el mensaje indica dónde añadirlo. Las sesiones se miden con el proceso del emulador.
- `Test.ps1 -Desktop` compiló sin avisos ni errores y pasó 77 pruebas .NET. Las nuevas cubren validación, predeterminados únicos y su promoción, elección y argumentos por juego, borrado, respaldo y una ejecución real en la que el emulador simulado recibe intacta la ruta `My ROMs\Space & Time (USA).sfc`. La regresión de mando añadió un emulador con una ruta errónea y otra correcta, lanzó una ROM desde XMB con sesión medida y guardó argumentos propios. Pasaron Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-5a6bcc0f/ProjectLauncher.exe`. El portable migró una copia del esquema 18 al 19 y conservó las filas de las 21 tablas previas. SQLite validó la integridad y las claves foráneas.
- Falta la prueba con un emulador real del usuario. Siguiente: F3-09, estadísticas.

### 2026-12-06 · Estadísticas de juego y cierre de la fase 3

- F3-09. **Perfiles locales → Estadísticas de juego** muestra para el perfil activo el tiempo observado total, las partidas por plataforma con número de juegos, los más jugados con su última partida y las 30 partidas más recientes. Las partidas sin duración medible se cuentan aparte. La ficha incluye **Historial de partidas** con las sesiones del juego. Las listas se recorren con el mando. Las plataformas se agrupan sin distinguir mayúsculas, igual que la biblioteca. Los datos están en el respaldo desde el esquema 18.
- `Test.ps1 -Desktop` compiló sin avisos ni errores y pasó 78 pruebas .NET. La prueba nueva combina dos perfiles, plataformas con distinta capitalización y partidas sin duración. La regresión de mando abrió las estadísticas, comprobó plataformas, juegos y resumen, y el historial desde la ficha de XMB. Pasaron Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-d5bedc2e/ProjectLauncher.exe`. No cambió el esquema.
- La fase 3 queda implementada: F3-01 a F3-09 verificados. F3-10 (RetroAchievements) sigue bloqueado por credenciales. Quedan pruebas manuales con un emulador real y con la instalación de un juego de Epic. [Fase 3](PHASE_3.md)

### 2026-12-06 · Fase 4, colecciones de Cuadrícula

- Se creó la matriz [PHASE_4.md](PHASE_4.md) (F4-01 a F4-08). F4-01, F4-02 y F4-08 venían de la fase 1.
- F4-03. **Opciones → Colección** combina plataforma, género, franquicia, etiqueta, tienda u origen, estado personal y las casillas disponibles, favoritos y jugados recientemente. Entre criterios deben cumplirse todos. Los valores de género, franquicia y etiquetas salen de los metadatos y aceptan comas o punto y coma. Recientes ordena por el último lanzamiento del perfil. La colección se guarda por perfil (esquema 20) y aparece junto a la paginación. Si la combinación queda vacía, el mensaje explica cómo cambiarla. **Todos los juegos** la restablece.
- `Test.ps1 -Desktop` compiló sin avisos y pasó 80 pruebas .NET: combinaciones por perfil, valores disponibles, normalización, límites y respaldo. La regresión de mando filtró por plataforma, combinó con favoritos y restableció la biblioteca. Pasaron Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-833feca5/ProjectLauncher.exe`. El portable migró una copia del esquema 19 al 20 con integridad y claves foráneas correctas.
- Siguiente: F4-04 y F4-05, un control de cuadrícula propio con modos de navegación, tamaños y diseño editable.

### 2026-12-06 · Vistas de Cuadrícula y diseño editable

- F4-04. **Opciones → Vista de cuadrícula** elige por páginas, horizontal continuo o vertical continuo, y tamaño pequeño (8 × 4), mediano (6 × 3) o grande (4 × 2), por perfil. En páginas, izquierda o derecha desde el borde cambian de página.
- F4-05. **Opciones → Editar diseño** coloca los juegos libremente y deja huecos. Con el mando, Confirmar toma un juego y lo suelta en otra celda, intercambiándolo si está ocupada; con el ratón se arrastra. Opciones inserta un hueco, quita el hueco enfocado o restablece el diseño con confirmación. Atrás suelta el juego tomado y después termina. Fuera del editor los huecos no reciben el foco. El diseño se guarda por perfil (esquema 21) y entra en los respaldos. Los juegos nuevos se añaden al final y los eliminados dejan su hueco.
- La Cuadrícula pasó de `ItemList` a un control propio (`GridSurface` y `GridTileButton`). Se corrigieron dos errores encontrados al probarlo. Primero, un bucle de realimentación de tamaño, porque un eje con desplazamiento desactivado transmitía el tamaño del contenido; bloqueaba la regresión y Godot fallaba al cerrar. Segundo, en modo horizontal la navegación usaba el orden de los hijos en vez del índice de celda.
- `Test.ps1 -Desktop` compiló sin avisos y pasó 81 pruebas .NET. La nueva cubre mover, intercambiar, insertar y quitar huecos, juegos nuevos y eliminados, perfiles independientes, restablecer y respaldo. La regresión de mando recorrió las vistas vertical pequeña y horizontal grande con desplazamiento real, y la paginación mediana, incluido el cambio de página desde el borde. También probó el editor: tomar, intercambiar, insertar hueco, soltar por arrastre, quitar hueco, Atrás en dos pasos y salto de huecos fuera del editor. Siguen pasando el asistente, la colección y el lanzamiento. Pasaron Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-213b5a79/ProjectLauncher.exe`. Migración 20 → 21 con integridad y claves foráneas correctas.
- Siguiente: F4-06, carpetas manuales y automáticas.

### 2026-12-06 · Carpetas de Cuadrícula

- F4-06. **Opciones → Nueva carpeta** crea carpetas manuales o automáticas, que se abren en ventana o a pantalla completa. Las manuales reciben juegos con **Mover a carpeta** o soltando un juego sobre ellas en el editor, y los juegos dejan la cuadrícula principal. En la ventana, **Sacar de la carpeta** los devuelve; a pantalla completa se hace desde Opciones. Las automáticas usan el mismo editor de filtros que Colección y se actualizan solas. Con una carpeta enfocada, Opciones ofrece abrirla, editarla (nombre, tipo, filtro y forma de abrirla) o eliminarla con confirmación. Atrás desde una carpeta a pantalla completa vuelve a la cuadrícula con la carpeta seleccionada. Esquema 22: la migración reconstruye `grid_cells` para admitir carpetas y conserva las posiciones.
- `Test.ps1 -Desktop` compiló sin avisos y pasó 82 pruebas .NET. La nueva cubre nombres inválidos, colocación en hueco, un juego en una sola carpeta, carpetas de otro perfil, conversión a automática, eliminación, respaldo y restablecimiento. La regresión de mando creó una carpeta, rechazó un nombre vacío, movió, abrió, sacó y soltó juegos en una manual, creó una automática a pantalla completa, volvió con Atrás y eliminó con confirmación. Siguen pasando los pasos anteriores, Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-590e6223/ProjectLauncher.exe`. El portable migró una copia del esquema 21 con una celda colocada al esquema 22, conservando la celda, con integridad y claves foráneas correctas.
- Siguiente: F4-07, widgets básicos e imágenes o GIF en celdas.

### 2026-12-06 · Widgets e imágenes en la Cuadrícula; cierre de la fase 4

- F4-07. **Opciones → Añadir widget** coloca un reloj, el último juego (Confirmar lo relanza), el tiempo jugado (Confirmar abre las estadísticas) o una imagen PNG, JPEG, WebP, BMP o GIF local. Se colocan en el hueco enfocado del editor o al final. Las imágenes se copian a `data/grid-media` con nombre SHA-256 y se borran cuando ningún widget las usa. Los GIF se animan en la celda con un decodificador propio, salvo con Reducir movimiento. **Quitar widget** está en Opciones. Esquema 23: `grid_cells` admite widgets y conserva las posiciones.
- Corregido un error previo: Estadísticas de juego sin partidas dejaba sin liberar su lista. Godot lo avisaba al cerrar y la regresión lo detectó al abrirlas desde el widget.
- `Test.ps1 -Desktop` compiló sin avisos y pasó 86 pruebas .NET. Las nuevas cubren el decodificador GIF (composición con transparencia y eliminación, entrelazado, LZW con códigos crecientes y archivos inválidos), widgets como celdas, copias deduplicadas, rechazo de formatos, rutas ajenas y GIF dañados, limpieza de copias y respaldo. La regresión de mando añadió el reloj, rechazó un archivo que no era imagen y añadió un GIF, comprobando que se anima solo sin Reducir movimiento. También abrió las estadísticas desde el widget y quitó un widget desde Opciones. Pasaron Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-033a0374/ProjectLauncher.exe`. Migración 22 → 23 conservando la celda colocada, con integridad y claves foráneas correctas.
- La fase 4 queda implementada: F4-01 a F4-08 verificados. [Fase 4](PHASE_4.md). Siguiente: fase 5, inspección 3D compartida.

### 2026-12-06 · Fase 5: inspección 3D compartida y formatos físicos

- [Fase 5](PHASE_5.md) desglosada en F5-01 a F5-09.
- F5-01 a F5-06 implementados:
  - Contrato de modelos (unidades, orientación, pivotes, superficies y animaciones).
  - Catálogo de formatos con medidas reales, marcando las aproximadas: jewel, jewel multidisco, DVD, GameCube, Blu-ray de consola, DS, Switch, cartón de N64, folleto digital y caja virtual.
  - Propuesta automática por plataforma, origen y número de discos, corregible por juego (esquema 24, `game_physical_formats`).
  - Visor compartido con rotación libre y continua, cuatro vistas, zoom, apertura, extracción disco a disco y lanzamiento desde el soporte extraído. Se abre con X/F4 desde Cuadrícula, Librero y XMB, desde Opciones de la Cuadrícula y desde la ficha.
  - Folleto y caja virtual con reverso de metadatos y código decorativo no canjeable. Las superficies sin arte quedan vacías y Reducir movimiento aplica las animaciones al instante.
- `Test.ps1 -Desktop` compiló sin avisos y pasó 89 pruebas .NET (equivalencias y separaciones de formatos, discos, elección manual con respaldo y código decorativo). La regresión de mando abrió la inspección desde XMB, Librero, Cuadrícula y ficha. Comprobó la caja multidisco con dos discos, que el reverso sin arte queda vacío, el giro, las vistas, el zoom, abrir, sacar y guardar el disco, cerrar, volver a la misma selección y cambiar al folleto con metadatos y código. También comprobó que el menú principal cierra la inspección. Revisé capturas reales del visor en escritorio y corregí el tamaño del panel, el fondo, el desbordamiento del texto y el anclaje del reverso.
- `Package.ps1` generó y verificó `build/portable-907f42e2/ProjectLauncher.exe`. Migración 23 → 24 con integridad y claves foráneas correctas.
- Pendiente: F5-07 (manuales), F5-08 (GLB/glTF) y F5-09 (variantes y medidas por verificar). Falta la prueba visual en tu pantalla.

### 2026-12-06 · Manuales desde la inspección (F5-07)

- **Leer manual** aparece en la inspección cuando el juego tiene un recurso Manual. El lector pagina imágenes y CBZ (ZIP de imágenes en orden natural, sin carpetas `__MACOSX`, hasta 2000 páginas de 16 MB) con los botones, los hombros o Re Pág y Av Pág, y escala cada página a 2048 px como máximo. Si el CBZ está guardado con compresión portátil, se copia a un archivo temporal que se borra al cerrarlo. Un PDF se acepta, pero el lector explica que todavía no puede paginarlo.
- `Test.ps1 -Desktop` pasó 90 pruebas .NET, entre ellas la de manuales: orden natural, páginas no válidas descartadas, CBZ comprimido, imagen suelta, PDF no admitido y CBZ sin páginas. La regresión de mando abrió el manual desde la inspección en la ficha, pasó página con el hombro, se detuvo en la última y volvió a la acción. Pasaron Windows y WebView2.
- `Package.ps1` generó y verificó `build/portable-f25c75c4/ProjectLauncher.exe`.
- Pendiente: renderizador de PDF, por elegir entre `Windows.Data.Pdf` y PDFium ([TECHNICAL_PENDING.md](TECHNICAL_PENDING.md)).

### 2026-12-06 · Modelos GLB/glTF según el contrato (F5-08)

- La inspección carga `data/models/<formato>.glb` o `.gltf`, o el modelo oficial de `models/` junto al ejecutable, cuando cumple el contrato: pivote de su plantilla, soportes hasta la capacidad del formato y medidas exteriores con una diferencia máxima del 15 %. Aplica el arte del juego, oculta las superficies sin arte y los discos que sobran, y anima los pivotes. Los archivos que no cumplen se ignoran y se usa el modelo procedural. La ficha del formato indica el origen del modelo.
- Corregidos avisos CS8631 de nulabilidad en `CollectionTests.cs` que solo aparecían al recompilar desde cero. Al empaquetar, la regresión del portable superaba por poco el límite de 30 s (tardó 30,5 s y pasó al repetirla a mano), así que el límite subió a 120 s.
- `Test.ps1 -Desktop` compiló sin avisos y pasó 90 pruebas .NET. La regresión de mando exportó el modelo procedural a GLB y lo volvió a cargar con dos de sus cuatro discos visibles y la portada. Lo abrió, sacó un disco y rechazó un GLB sin pivote. Pasaron Windows y WebView2. `Package.ps1` generó y verificó `build/portable-b64ad9f7/ProjectLauncher.exe`.
- Pendiente: modelos artísticos con PBR y licencia compatible (evaluar calidad), animaciones incluidas en el archivo y paquetes comunitarios seguros (fase 11).

### 2026-12-06 · Cierre de sesión de Claude Code y traspaso a Codex

- El usuario probó la inspección 3D en su pantalla: funciona.
- Decisiones del usuario registradas en DECISIONS y resumidas en AGENTS:
  - Medidas verificadas, aproximadas o personalizadas, con fuente, sin bloquear el desarrollo.
  - Variantes de formato con evidencia y medidas personalizadas.
  - Lector de PDF con `Windows.Data.Pdf` sustituible por PDFium, con zoom, pantalla completa y última página.
- PHASE_5 y TECHNICAL_PENDING actualizados: F5-07 parcial y F5-09 pendiente, ya desbloqueado.
- HANDOFF reescrito con la siguiente tarea exacta (PDF) y el plan de F5-09.
- No se implementó código nuevo en este bloque. `Test.ps1 -Desktop` se volvió a ejecutar antes del commit de cierre; el resultado está en HANDOFF.

### 2026-12-06 · F5-07, lector integrado

- Renderizado paginado con Windows.Data.Pdf y motor sustituible. Imagen, CBZ y PDF comparten zoom, desplazamiento, pantalla completa y última página por perfil y juego (migración 25).
- Build con archivos de bloqueo y cero avisos. `Test.ps1 -Desktop` pasó 91/91, Windows, WebView2 y la regresión de mando sin ventana y en escritorio. El PDF sintético verifica dos orientaciones, cambio de página, zoom y reapertura. `Package.ps1` verificó el mismo recorrido en `build/portable-0dbc22bb/ProjectLauncher.exe`.
- Pendiente de prueba física en una instalación separada de Windows 10 1809.

### 2026-12-07 · Variantes, medidas y animaciones de los GLB (F5-09, F5-08). Cierre de la fase 5

- **Recuperación del trabajo de Codex.** Al agotar su límite, Codex dejó sin confirmar el avance de F5-09 (8 archivos):
  - Enum de procedencia y tabla `game_physical_dimensions` (esquema 26).
  - Formatos nuevos, asignación por región y edición, y diálogo de medidas personalizadas.
  - Claude Code lo compiló y lo probó: 92/92 pruebas y regresión de mando sin ventana y en escritorio. Se confirmó en el commit 67413aa sin cambios.
- **Fuentes revisadas.**
  - Wikipedia (Keep case, Optical disc packaging), psxpaldb, duplication.com e iFixit cargaron; steelbook.com no publica medidas y generalstaff.org devolvió 403.
  - Correcciones: la DS es 122 × 135 × 15 (Codex había intercambiado ancho y alto) y la DS europea, 20 mm. La Switch pasa a 104 × 170 × 10, la jewel de CD a 142 × 125 × 10 y la GameCube japonesa queda en 107 × 149 × 17, ahora verificada. La long box de PS1 se deduce de la vitrina: unos 144,5 × 206,4 × 20,6.
  - La jewel PAL baja a aproximada porque su fuente se contradice. Las SteelBook y la Big Box quedan como estimaciones explícitas, y las fuentes inventadas («Project Launcher · F5-02») se sustituyen por referencias reales.
- **Catálogo.** Nueva caja de 3DS (12 mm, separada de la DS). Las plantillas virtuales tienen su propia categoría y nunca figuran como verificadas. Las fuentes son bilingües y la ficha del formato muestra la clasificación y la fuente.
- **F5-08.** Los GLB/glTF pueden incluir las animaciones `Open` y `Medium<N>Extract`, que sustituyen a las procedurales (se invierten para cerrar o guardar y saltan al final con Reducir movimiento). Se conservan sus materiales PBR.
- **Pruebas.** `Test.ps1 -Desktop` compiló sin avisos y pasó 93/93 pruebas .NET.
  - La nueva prueba cubre la clasificación y las fuentes, las medidas de referencia y que ninguna estimación figure como verificada. También se amplió la de región y edición: DS y 3DS, GameCube PAL, PS1 con dos discos en NTSC-U y PAL, y PC jewel, Big Box o folleto. Otra cubre las medidas personalizadas sobre la propuesta automática y su restablecimiento.
  - La regresión de mando, sin ventana y en escritorio, comprobó:
    - Activar las medidas personalizadas con el mando, el rechazo de 0 mm con explicación y la aplicación de 147,5 mm.
    - La ficha con «medidas personalizadas», el restablecimiento al desmarcar (plantilla virtual con su fuente) y el material PBR del GLB.
    - La apertura a -120° y la extracción vertical, que solo pueden venir de las animaciones del archivo.
  - Pasaron Windows y WebView2.
- **Portable.** `Package.ps1` generó y verificó `build/portable-3bca9232/ProjectLauncher.exe`.
- **Fase 5 cerrada:** F5-01 a F5-09 verificados. Las medidas aproximadas, los modelos artísticos y la prueba en Windows 10 1809 están en [TECHNICAL_PENDING.md](TECHNICAL_PENDING.md). Siguiente: fase 6, Librero.

### 2026-12-07 · Fase 6: Librero completo

- Decisión del usuario: el Librero tiene un botón para jugar directamente y otro para inspeccionar la caja, desde donde se saca el disco y se juega. En Cuadrícula y XMB el juego se abre directamente y la inspección también permite jugar desde el disco.
- **Núcleo (esquema 27).**
  - `ShelfStore`: preferencias validadas, estantes por plataforma y colección, orden de juegos y estantes, y decoración.
  - `UserCollections`: colecciones manuales y automáticas por perfil.
  - `ShelfLayout`: disposición física.
  - `PhysicalFormats.AssignMany`: asignación en bloque.
- **Escena.** Cajas a tamaño real; los folletos se colocan de frente. La cámara queda limitada a la habitación, con presets de zoom. La caja seleccionada sobresale y un panel flotante ofrece Jugar e Inspeccionar caja.
- **Opciones.** Vista y orden, mover juego o estante, colecciones, personalizar habitación (color, material y textura), iluminación (intensidad, temperatura, sombras y ciclo de día y noche) y base decorativa (stickers, GIF y widgets). La TV y el mueble musical quedan colocados.
- **Pruebas.** `Test.ps1 -Desktop` compiló sin avisos y pasó 99/99 pruebas .NET.
  - Las nuevas `ShelfTests` cubren filas y colecciones, órdenes, movimientos, validación de preferencias y texturas, decoración con límites y respaldo, asignación en bloque, la disposición con una Big Box y una fila de 400 cajas, y la lectura del año.
  - La regresión de mando, sin ventana y en escritorio, recorre todas las opciones del Librero (detalle en [PHASE_6.md](PHASE_6.md)). Pasaron Windows y WebView2.
- **Portable.** `Package.ps1` generó y verificó `build/portable-55991a1c/ProjectLauncher.exe`.
- **Fase 6 cerrada.** Pendiente: tu revisión visual en pantalla completa. Siguiente: fase 7, XMB.

### 2026-12-07 · Fase 7: XMB completa

- El usuario validó visualmente el Librero en pantalla completa.
- **Núcleo (esquema 28).**
  - `XmbStore`: apariencia (colores de ondas y fondo, imagen propia), representación global con excepciones por juego, música opcional y categorías compartidas con el Librero.
  - `ResourceStore.ReadMusic`.
  - `BuildPhysicalModel`: el modelo 3D sale de la inspección y se comparte.
  - Los diálogos de colecciones del Librero pasan a ser métodos compartidos.
- **Interfaz.**
  - Categorías con icono procedural y nombre; colecciones manuales y automáticas.
  - A los 3 s: fondo, música (OGG, MP3 o WAV) y la caja o el folleto 3D, que entra animado y gira hasta la inspección. Moverse lo cancela.
  - Opciones: inspeccionar, apariencia, presentación global, presentación del juego y colecciones.
  - Movimiento reducido y ventana compacta.
- **Pruebas.** `Test.ps1 -Desktop`: compilación sin avisos y 103/103 pruebas .NET (nuevas: `XmbTests`). La regresión de mando sin ventana y en escritorio pasa con la nueva `CheckXmbPresentation`, y también Windows y WebView2.
- **Regresión.** Su límite sube de 2400 a 6000 fotogramas, porque ya dura unos 42 s.
- **Portable.** `Package.ps1` generó y verificó `build/portable-4b22b3a6/ProjectLauncher.exe`.
- **Fase 7 cerrada.** F7-10 (categorías de música y vídeo) depende de las fases 8 y 9. Siguiente: fase 8, biblioteca musical.

### 2026-12-07 · Fase 8: núcleo, sección Música y vinilo

- Núcleo (90d667c):
  - Esquema 29 con álbumes, canciones, favoritos, listas, escuchas y preferencias por perfil.
  - Escaneo de carpetas con etiquetas leídas por LibVLC; cola de reproducción.
  - Motor LibVLC 3.0.24, solo con los binarios nativos de win-x64.
- Sección Música (65f16b0):
  - Reproductor global con pausa al jugar.
  - Pestañas de bandas sonoras, álbumes, listas, favoritos y estadísticas; búsqueda, cola, aleatorio, repetición y volumen.
  - Importación con clasificación obligatoria; edición de álbum, canción e imágenes.
  - Menú rápido.
  - Funda y vinilo 3D inspeccionables.
  - La música de juego de la XMB suena en FLAC, M4A y AAC.
- Corrección: LibVLC devuelve el nombre del archivo como título cuando no hay etiqueta. Ahora se descarta y el título se deriva del nombre.
- Corrección: el botón Música ensanchaba la barra en ventanas compactas. El título de la barra ahora se recorta.
- Pruebas: 120/120 .NET y regresión de mando sin ventana correctas.

### 2026-12-07 · Fase 8: Librero, XMB y cierre

- Librero (b66b0b6):
  - Mueble de vinilos con dos compartimentos y fundas reales.
  - Tornamesa con extracción animada, plato a 33⅓ rpm, brazo y controles flotantes sincronizados.
  - Inspección durante la reproducción y material personalizable.
- XMB (07e3adb):
  - Categorías de bandas sonoras y álbumes, y álbumes que se abren en canciones.
  - Funda 3D en la presentación.
  - Reproductor de estilo PS3.
  - Seis visualizadores reactivos, con cambio manual o automático y pantalla completa.
  - Preferencias de música.
- Arte del CD en fundas sin portada o reverso; nunca en el vinilo.
- Correcciones:
  - El botón Música ensanchaba la barra de la XMB en ventanas compactas. Ahora es un símbolo ♪ con nombre accesible.
  - Los controles flotantes de la tornamesa tapaban la ficha. Ahora se apartan.
  - Las fundas de 5 mm no se distinguían. La elegida sale girada mostrando su portada.
- Pruebas:
  - 120/120 .NET.
  - Regresión de mando sin ventana y en escritorio.
  - El portable `build/portable-ad1b1033` pasa la regresión completa, que incluye la reproducción con LibVLC.
- Fase 8 cerrada salvo F8-13 (YouTube), bloqueado y pendiente de decisión del usuario.

### 2026-12-07 · Fase 8, F8-13: YouTube (implementado; verificado sin red)

- Por decisión del usuario, YouTube se integra con yt-dlp:
  - Importación de listas, álbumes y vídeos con la clasificación obligatoria.
  - Streaming de audio sin reproductor visible a través del reproductor global.
  - Descargas por canción y por álbum con el mejor audio, sin recodificar.
  - Instalación y actualización de yt-dlp bajo petición, verificada con SHA-256.
- Pruebas en Windows:
  - `Test.ps1 -Desktop`: 140/140 pruebas .NET (20 nuevas en `YouTubeMusicTests`). La regresión de mando pasa sin ventana y en escritorio, con `CheckYouTubeMusic` sobre un yt-dlp simulado.
  - `Package.ps1`: `build/portable-e6773b23` con las comprobaciones de motor, arranque y mando correctas.
- Commit: 16311e9.
- Pendiente: prueba contra YouTube real. Los permisos de la sesión bloquearon descargar y ejecutar yt-dlp.

### 2026-12-07 · Fase 8: YouTube verificado contra el servicio real y bandas sonoras por juego (F8-13, F8-14). Cierre definitivo

- **Bandas sonoras por juego (F8-14, commits 9fa358a y 0d84e44, esquema 30):**
  - Búsqueda desde la ficha con el nombre del juego y sus variantes.
  - Varios resultados de álbumes de YouTube Music y listas de YouTube, con marca «oficial» solo con evidencia.
  - Vista previa, selección múltiple, confirmación, cancelación y sin duplicados.
  - Asociaciones editables que nunca borran el álbum.
- **Deno opcional** con SHA-256. FFmpeg innecesario porque no se recodifica.
- **Verificación real (`scripts/YouTubeLive.ps1`, contenido CC BY de Kevin MacLeod):**
  - Cubre instalación y actualización de yt-dlp y Deno, lectura e importación de vídeo, lista y álbum con portadas, búsqueda y vista previa, streaming con cambio, pausa, reanudación y salto, y las tres interfaces con la tornamesa, el visualizador y el menú rápido.
  - Cubre también la descarga de una canción sin recodificar (formato 251, tamaño idéntico al anunciado) y de un álbum completo, la reproducción sin conexión y los errores sin conexión y con un vídeo inexistente.
  - Correcta sin ventana, en escritorio y en el portable `build/portable-ab9b5fe4`.
- **Correcciones que salieron de la prueba real:**
  - Los enlaces recién resueltos daban 403 a LibVLC. Ahora LibVLC lee por `RangedHttpStream`, con rangos, reintentos y la familia IP del enlace.
  - La portada de 1200 px de YouTube Music daba 404. Ahora se prueba por tamaños.
  - La búsqueda sin conexión parecía vacía. Ahora muestra el error.
  - Se afinaron la regla «oficial» y el orden.
- **Pruebas simuladas (sin red):**
  - `Test.ps1 -Desktop`: 152/152 .NET. Incluye `YouTubeMusicTests` (consultas, varios resultados, orden, asociaciones, duplicados, errores, vacíos, cancelación, reproducción sin conexión) y `RangedHttpStreamTests`.
  - Regresión de mando sin ventana y en escritorio, con la pantalla de bandas sonoras desde Cuadrícula, Librero y XMB.
- **Portable:** `Package.ps1` generó `build/portable-ab9b5fe4`, que pasa las comprobaciones de motor, arranque y mando.
- **Aviso:** el controlador AMD a veces falla al cerrar Godot tras completar la regresión (0xC0000409 en `amdxx64.dll`). Se reprodujo también sin cambios en 9fa358a; ver TECHNICAL_PENDING.
- **Fase 8 cerrada.** No se empezó la fase 9, por indicación del usuario.

### 2026-12-07 · Fase 9: vídeos (F9-01 a F9-12). Cierre

- **Núcleo (a637c5f, esquema 31):**
  - `GameVideos.cs`: vídeos por juego (tráiler, anuncio, entrevista, documental, diario de desarrollo, otro), clasificador y exclusión de gameplay.
  - Consultas en el idioma del programa, búsqueda con yt-dlp `ytsearch` sin clave de API, calidad automática y preferencias por perfil.
  - `VlcVideoDecoder` (LibVLC a RGBA y PCM, sonido separado con `:input-slave`), `LocalStreamProxy` y `SyntheticVideo`.
- **Interfaz (96d59c4):**
  - Gestión desde la ficha: búsqueda con vista previa y confirmación, enlace manual, archivo local, tipo, título, descarga y quitar.
  - Reproductor en ventana o a pantalla completa en la Cuadrícula, integrado en la XMB (categoría Vídeos, cierra F7-10) y en el TV del Librero, con cámara de frente y estilos moderno, LCD, CRT y madera con efectos.
  - La música se pausa durante el vídeo.
- **Verificación (40cb8e1):** comprobación real en `YouTubeLive.ps1` y más cobertura del reproductor en la regresión (+10 s, arrastrar la posición, doble clic, enlace que parece gameplay).
- **Pruebas simuladas, sin red:** `Test.ps1 -Desktop` pasa 187/187 pruebas .NET (35 de `VideoTests`), sin avisos, y la regresión de mando sin ventana y en escritorio.
- **Pruebas reales contra YouTube** (`YouTubeLive.ps1`, tráiler de Sintel de Blender, CC BY):
  - Búsqueda con exclusión de gameplay (15 de 15 excluidos en una búsqueda de walkthrough) y sin duplicados.
  - Streaming a 546p con sonido y pausa de la música, pausa, reanudación y salto; cierre al terminar y medida de velocidad para la calidad automática.
  - Reproducción integrada en la XMB y en el TV del Librero.
  - Descarga de la imagen de 1080p y el sonido M4A sin unir ni recodificar, reproducción sin conexión, error explicado sin conexión, y quitar el vídeo borra la copia.
- **Correcciones que salieron de la prueba real** (todas en la propia comprobación, no en el launcher):
  - Los tutoriales de primer uso tapaban el reproductor.
  - La ventana headless de 64 px invalidaba la comparación de tamaños.
  - Confirmar debía enviarse como tecla real.
- **Portable:** `Package.ps1` generó `build/portable-be1fae28`, con las comprobaciones de motor, arranque y mando correctas; también pasa la verificación real de YouTube.
- **Pendiente:** la validación visual del TV y del reproductor por el usuario, y Windows 10. La fase 10 no se empezó, por indicación del usuario.

### 2026-12-07 · Fase 10: integración con Windows (F10-01 a F10-13). Cierre

- **Commit f5db2fe y siguientes, esquema 32:** nuevo proyecto `ProjectLauncher.Windows`.
  - Modo consola con vigilante y recuperación.
  - Menú universal en las tres interfaces.
  - Aplicaciones externas.
  - Audio general y por aplicación.
  - Rendimiento, monitor, planes de energía, inicio con Windows y páginas de ajustes.
  - Salida y energía confirmadas.
  - Actualizaciones firmadas con reversión.
- **Pruebas (Windows 11):**
  - `Test.ps1 -Desktop`: 208/208 .NET, sin avisos. Hay 21 nuevas en `WindowsIntegrationTests`, algunas contra el sistema real.
  - Regresión de mando correcta sin ventana y en escritorio, con `CheckWindowsIntegration`.
  - Prueba real de la barra de tareas con fallo simulado.
  - `scripts/ConsoleLive.ps1` correcto con el portable `build/portable-45e04943`.
- **Hallazgos:**
  - En Windows 11 Insider 26300, `ISimpleAudioVolume` no está disponible en las sesiones de otras aplicaciones; se ofrece el mezclador de Windows.
  - Windows devolvía el foco al minimizar; ahora se ignora durante la minimización.
- **Pendiente:**
  - Windows 10.
  - El volumen por aplicación en Windows estable.
  - La clave y el canal de publicación (decisión del usuario).

### 2026-12-07 · Fase 11: paquetes comunitarios, editor y modelos (F11-01 a F11-12). Cierre

- **Commits cef1148, 266bb0d y siguientes, esquema 33:**
  - Paquetes `.plpack` validados (SafeArchive, manifiesto, glTF, imágenes y widgets) e instalados de forma atómica, con activación, dependencias y desinstalación.
  - Elección de TV, tornamesa, modelos por formato y plantillas.
  - Materiales del Librero.
  - Widgets declarativos en vivo en la Cuadrícula y el Librero.
  - Editor de widgets con mando, con exportación.
  - Paquete oficial CC0 generado por código e instalado por la versión portable.
- **Pruebas (Windows 11):**
  - `Test.ps1 -Desktop`: 220/220 .NET, 16 de ellas en `CommunityPackageTests`.
  - Regresión de mando correcta sin ventana y en escritorio, con `CheckCommunityPackages` y un modelo de caja desde un paquete en la inspección.
  - Portable `build/portable-dfb71b9c` correcto, con el paquete oficial instalado al arrancar.
- **Hallazgos:**
  - Reabrir la lista de paquetes chocaba con el nombre del diálogo que se cerraba.
  - Cerrar en modo de generación del paquete oficial desconectaba una señal que nunca se había conectado.
  - En una ejecución del portable falló una vez la restauración de un respaldo con una `SqliteException`; no se reprodujo después. Ahora el aviso registra el código de SQLite (ver TECHNICAL_PENDING).
- **Pendiente:** la calidad artística de los modelos (fase 12) y la revisión visual del usuario.

### 2026-12-07 · Fase 12, bloque 1: F12-02, F12-03 y F12-04

- **Hecho:**
  - Motivos de rechazo de paquetes y archivos en español e inglés.
  - El modo consola vuelve a ocultar la barra si Explorer la recupera.
  - La cámara del Librero se desliza con animación y salta con Reducir movimiento.
- **Pruebas (Windows 11):**
  - `Test.ps1 -Desktop`: 220/220 .NET; regresión de mando correcta sin ventana y en escritorio, más la comprobación de Windows.
  - `Package.ps1`: portable `build/portable-becd43ad` correcto, con la advertencia del cierre del controlador AMD.
  - `ConsoleLive.ps1` real con ese portable: 5/5 comprobaciones, incluida la barra que reaparece.

### 2026-12-07 · Fase 12, bloques 2 y 3: atajos, accesibilidad, rendimiento, modelos, instalador y cierre

- **Hecho:**
  - F12-01: atajos reasignables por botón y tecla, con conflictos y restablecimiento.
  - F12-05: auditoría de accesibilidad en la regresión.
  - F12-09: «Acerca de», avisos de terceros y `licenses/`.
  - F12-08: instalador de Inno Setup por usuario.
  - F12-10: guías de usuario en español e inglés y README.
  - F12-07: modelos oficiales biselados y con PBR; paquete 1.1.0.
  - F12-06: medición con 500 y 5000 juegos.
    - Se corrigió el agotamiento de VRAM del Librero.
    - El paso con 5000 juegos baja de ~800 ms a 24 ms de p95.
- **Pruebas (Windows 11):**
  - `Test.ps1 -Desktop`: 223/223.
  - `Package.ps1`: `build/portable-90c015fc`.
  - `InstallerTest.ps1` real: 5/5.
  - `ConsoleLive.ps1` real: 5/5.
  - `Benchmark.ps1`: 500 y 5000 juegos.
- **Fase 12 cerrada.** Detalle en PHASE_12.

### 2026-12-08 · Rediseño, fase R0 (Claude Code)

- **Nueva etapa:** rediseño visual con fases R0–R18. Su progreso se registra en [redesign/REDESIGN_PROGRESS.md](redesign/REDESIGN_PROGRESS.md) y el detalle de R0 en [redesign/R0.md](redesign/R0.md).
- **Hecho:** etiqueta `pre-redesign-r0` (`3818753`), respaldo de los datos reales fuera de Git, auditoría e inventario de pantallas, suspensión del contenido comunitario y de la monitorización de rendimiento con `LauncherFeatures`, y documentación de la etapa.
- **Pruebas (Windows 11, verificadas):** `Test.ps1 -Desktop` 223/223 .NET y regresión de mando correcta sin ventana y en escritorio; `Package.ps1` correcto (`build/portable-d036bd01`); arranque del portable con una copia de los datos reales sin pérdidas.
- **Siguiente paso:** esperar la autorización y las especificaciones de R1.

### 2026-12-08 · Rediseño, fase R1 (Claude Code)

- **Detalle:** [redesign/R1.md](redesign/R1.md) y [redesign/REDESIGN_PROGRESS.md](redesign/REDESIGN_PROGRESS.md).
- **Hecho:**
  - datos reales migrados a la carpeta persistente `user-data/`, con respaldo e integridad SQLite comprobada;
  - las tres interfaces a ventana completa, sin barra superior;
  - estilos independientes;
  - atajos aprobados (A, X/I, Y/O, View/F3, Menu/F6, B) e indicaciones de controles;
  - buscador desde las tres interfaces;
  - capa común de ventanas con recuperación del foco (corrige P-R0-04);
  - adaptación a resoluciones de 720p a 4K.
- **Pruebas (Windows 11, verificadas):**
  - `Test.ps1 -Desktop`: 230/230 .NET y regresión de mando correcta sin ventana y en escritorio, con resoluciones y pantalla completa;
  - `Package.ps1` correcto (`build/portable-68277225`), y el portable resuelve `user-data`;
  - arranque con una copia de los datos reales.
- **Pendiente:**
  - prueba con un mando físico y con monitores de más de 1080p (simulados);
  - escalado de las piezas de tamaño fijo (R3, R5, R6, R17).
- **Siguiente paso:** esperar la revisión de R1 y las especificaciones de R2.

### 2026-12-08 · Rediseño, fase R2 (Claude Code)

- **Detalle:** [redesign/R2.md](redesign/R2.md) y [redesign/REDESIGN_PROGRESS.md](redesign/REDESIGN_PROGRESS.md).
- **Hecho:**
  - identidad universal inspirada en PS5;
  - menú lateral derecho del 35 % con 11 secciones y submenús en pila;
  - «Perfiles locales» eliminada, con sus funciones reubicadas;
  - B y Esc sin acción en el nivel principal;
  - asistente separado del selector de perfiles;
  - opciones del videojuego con encabezado;
  - confirmaciones y avisos comunes;
  - F1 y F2 como accesos alternativos;
  - versión instalada con datos en LocalAppData y traslado seguro;
  - corregida la restauración intermitente de respaldos (P-R0-06).
- **Pruebas (Windows 11, verificadas):**
  - `Test.ps1 -Desktop`: 234/234 .NET, motor, regresión de mando de 652 comprobaciones sin ventana y en escritorio, Windows y WebView2;
  - `InstallerTest.ps1` correcto;
  - `Package.ps1` correcto (`build/portable-621ba2f7`): el portable resuelve `user-data` sin escribir en ella.
- **Pendiente:** prueba con un mando físico y con monitores mayores de 1080p; diálogos de Godot restantes (R12).
- **Siguiente paso:** esperar la revisión de R2 y las especificaciones de R3.
- **Ajustes tras la revisión del usuario (D-R2-10):**
  - fondo más suave;
  - textos e iconos del menú mayores;
  - icono de engranaje;
  - solo la ventana activa se ve resaltada y las de debajo se atenúan;
  - indicaciones del contexto activo;
  - sin artefactos en las esquinas;
  - «Organizar videojuego» para todos los juegos.
  - Además, `Test.ps1` corta una prueba de mando que no termina (P-R2-06).
  - **Verificación:** `Test.ps1 -Desktop`, 234/234 y regresión de 652 comprobaciones; portable `build/portable-621ba2f7`.

## 2026-12-08 · Rediseño R3: Cuadrícula (Claude Code)

- Nueva Cuadrícula inspirada en iiSU y Cocoon: superficie virtualizada, iconos redondeados dibujados, selección luminosa, presentación superior o cuadrícula completa, cinco tamaños, tres desplazamientos, cuatro fondos, formato de icono global y por juego, carpetas con tres aspectos y tres aperturas, widgets de varias celdas, accesos a aplicaciones y música, edición con huecos e indicadores. Migración 35.
- Corrección: `busy_timeout` en cada conexión SQLite («database is locked» al escribir mientras se leían imágenes).
- **Verificación:** `Test.ps1 -Desktop`, 241/241 y regresión de 682 comprobaciones; `Benchmark.ps1` (R3.md, apartado 8); 24 capturas en `redesign/screenshots/R3/`.
- **Sin verificar:** mando físico, televisor y monitores mayores de 1080p. Al cerrar la fase (tras la aprobación) se verificaron la transición de ejecución, los sonidos y los tráilers.
- **Siguiente paso:** esperar la revisión de R3 y las especificaciones de R4.


### 2026-12-09 · Rediseño, R4 cerrada y planificación de R5–R18 (Claude Code)

- R4 (con R4.1 y R4.2) aprobada por el usuario. Planificación completa de R5 a R18 en `redesign/R5.md`–`R18.md`, con tareas, dependencias, criterios y aclaraciones (P-PLAN-01 a 07). Detalle en [redesign/REDESIGN_PROGRESS.md](redesign/REDESIGN_PROGRESS.md).
- R5 · Librero 3D y habitación implementada (2026-12-09), pendiente de la revisión del usuario. Detalle en [redesign/R5.md](redesign/R5.md) y [redesign/REDESIGN_PROGRESS.md](redesign/REDESIGN_PROGRESS.md).
- **Siguiente paso:** revisión de R5 por el usuario; después, R6 · XMB.
