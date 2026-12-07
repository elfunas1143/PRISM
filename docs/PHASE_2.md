# Fase 2

| ID | Criterio | Evidencia prevista |
| --- | --- | --- |
| F2-01 | Migrar una base con perfiles a biblioteca compartida | Prueba de migración desde versión 1 y apertura por dos perfiles |
| F2-02 | Importar EXE, accesos directos, ROM e ISO y enlaces cloud | Alta manual, validación de ruta o URL, persistencia y prueba en la aplicación |
| F2-03 | Escanear una carpeta de ROM con plataforma indicada | Filtros por extensión, subcarpetas opcionales y reimportación |
| F2-04 | Conservar ediciones separadas y registros ausentes | Pruebas de identidad, edición y disponibilidad al desaparecer el archivo |
| F2-05 | Importar tiendas verificadas y actualizar en segundo plano | Pruebas con manifiestos y cuenta real cuando sea necesario |
| F2-06 | Confirmar coincidencias de metadatos y preservar ediciones manuales | Pruebas con proveedor real y escenarios sin red |
| F2-07 | Gestionar recursos deduplicados, almacenamiento y cola offline | Pruebas de hash, referencias, descarga y reanudación |
| F2-08 | Descargar recursos en segundo plano según las preferencias del asistente | Persistencia sin red, reanudación HTTP, elección bajo demanda y asociación al juego |
| F2-09 | Buscar coincidencias de un proveedor y confirmarlas sin perder ediciones | Respuesta real y simulada, control de idioma, espera offline, confirmación y protección de campos |
| F2-10 | Confirmar en lote coincidencias seleccionadas individualmente | Aprobación explícita por juego, protección de campos y cancelación de toda la operación si una propuesta caducó |
| F2-11 | Editar un campo de metadatos en varios juegos elegidos | Revisar el campo, el valor y los juegos antes de aplicar. Conservar los otros campos y proteger el valor manual |
| F2-12 | Recortar, girar, escalar y ajustar imágenes conservando el original | Comparar píxeles y tamaño de la edición, volver al original, cancelar sin guardar y conservar referencias compartidas |
| F2-13 | Dividir una carátula completa en portada, lomo y contraportada | Revisar y corregir dos cortes propuestos, invertir la orientación, guardar las tres piezas en una transacción y conservar la carátula |
| F2-14 | Reutilizar y limpiar derivados de presentación | Reutilización por contenido y tamaño, cambios de original o edición, recuperación de caché dañada y limpieza sin tocar multimedia ni descargas |
| F2-15 | Comprimir sin pérdida los archivos administrados nuevos | Comparar bytes y hash antes y después, contabilizar el ahorro sin duplicados y comprobar la lectura de la copia portable |
| F2-16 | Ampliar los campos compartidos de la ficha | Migrar fichas existentes, editar y confirmar campos nuevos individualmente y en lote, y conservar correcciones y borrados manuales |
| F2-17 | Guardar y filtrar favoritos, valoración personal y estado | Probar aislamiento entre perfiles y ediciones, cancelar cambios y preservar los datos al restaurar un respaldo |
| F2-18 | Proponer valoraciones externas e identificadores de catálogo | Verificar la aprobación, las escalas originales, la plataforma, la conservación de ediciones manuales y la separación de la valoración personal |
| F2-19 | Revisar y copiar arte local de Steam | Verificar los formatos de caché, la identidad del juego, la confirmación y la conservación de recursos existentes |
| F2-20 | Optimizar recursos administrados ya guardados | Verificar el hash y la longitud de la copia, medir el ahorro y conservar las referencias existentes |
| F2-21 | Buscar y descargar imágenes CC0 de Wikimedia Commons | Verificar licencia, tamaño, origen, checksum, descarga bajo demanda y conservación de la ficha fuente |
| F2-22 | Priorizar variantes regionales de arte con excepciones por juego | Probar variantes locales de Steam, archivo genérico de reserva, respaldo y herencia |
| F2-23 | Comprimir recursos mediante un formato independiente del volumen | Verificar lectura, hash, deduplicación, reparación por reimportación y conservación de archivos sin ahorro |

## Primer incremento

- F2-01 a F2-04. La migración SQLite conserva los perfiles. Todos los perfiles usan una sola biblioteca. Se añaden EXE, accesos directos LNK, ROM e imágenes de disco, carpetas de ROM filtradas por extensión y enlaces HTTP/S. Se puede buscar y editar el título. Reimportar conserva el título editado. Las ediciones identificadas por separado y las distintas rutas conservan sus propios registros.
- La interfaz informa si falta un archivo y conserva el registro para recuperar la disponibilidad cuando el archivo vuelva. Los enlaces quedan guardados sin consultarlos. El lanzamiento se implementa en la fase 3.
- F2-05 parcial. Los juegos instalados de Steam y Epic Games se detectan e importan en local. Los catálogos poseídos y las otras tiendas siguen pendientes. Para el catálogo poseído de Steam, Valve exige clave de API, identificador Steam y visibilidad de los datos. [Steamworks GetOwnedGames](https://partner.steamgames.com/doc/webapi/IPlayerService#GetOwnedGames)
- IGDB documenta autenticación Twitch mediante Client ID y Client Secret, y uso no comercial bajo los términos correspondientes. Las integraciones que requieran cuenta y API se verificarán con credenciales autorizadas. [Documentación de IGDB](https://api-docs.igdb.com/)

## Steam instalado en Windows

- El importador usa la carpeta detectada de Steam o la indicada por el usuario. Recorre sus manifiestos de instalación y clasifica cada producto con la caché de aplicaciones. Solo importa productos identificados como juegos e instalados. La pantalla informa los productos auxiliares y los que quedaron sin clasificar. La caché monolítica se leyó de la instalación local. El formato por archivos de caché se comprobó con una prueba reproducible. [Formato de Steam AppInfo](https://github.com/xPaw/SteamAppInfo/blob/master/README.md)
- Cada juego se identifica por su App ID. Al mover o desinstalar el juego, la ficha, la edición del nombre, los metadatos y sus asociaciones conservan la misma identidad. Durante una lectura parcial, se conservan las rutas conocidas. La detección previa revisa el catálogo sin escribirlo.
- La actualización automática se activa al importar si el usuario marca la opción. Con esa preferencia guardada, se revisa al iniciar y cada cinco minutos. La pantalla permite desactivarla. El filtro por origen permite consultar las entradas de Steam en Biblioteca.

## Epic Games instalado en Windows

- El importador lee los manifiestos locales `.item` y presenta una vista previa. Comprueba la categoría y el archivo instalado. Omite complementos, productos auxiliares e instalaciones incompletas. Si cambia el catálogo visible entre detectar y guardar, se solicita una nueva revisión.
- La identidad combina el espacio de nombres, el ID de catálogo y el nombre del artefacto. Mover o quitar una instalación conserva la ficha. Los escaneos incompletos conservan las ubicaciones de los juegos ausentes del resultado. La actualización opcional se ejecuta al abrir y cada cinco minutos. Se desactiva desde la pantalla de importación.
- El escaneo se verificó con un manifiesto real del cliente clásico. El catálogo poseído y la compatibilidad con clientes que solo guarden manifiestos binarios siguen pendientes. [Formato observado en el cliente clásico](https://github.com/lutris/lutris/issues/6899) · [Manifiestos de clientes recientes](https://github.com/PhilipK/BoilR/issues/641)

## Almacenamiento local para el asistente

- F2-07 parcial. La copia conserva los bytes originales. Se comparte una sola copia por SHA-256 aunque varios juegos o tipos la usen. Se admiten asociaciones múltiples para capturas y discos y una asociación para cada uno de los demás tipos. Estas operaciones conservan el archivo externo original.
- Se verifica el espacio de la unidad local antes de copiar. La limpieza mantiene archivos referenciados y recupera espacio tras quitar la última asociación. La vista de almacenamiento permite filtrar por plataforma y tipo. Cada juego muestra sus recursos y su tamaño. Los archivos administrados ausentes conservan su asociación.
- El respaldo conserva asociaciones y tamaños declarados en la base. Restaurarlo sin esos archivos muestra los recursos como ausentes. Reimportar el mismo contenido recupera las asociaciones compartidas.

## Cola de enlaces directos

- F2-08. Los enlaces HTTPS agregados a un juego se conservan al cerrar la aplicación. Se inician de forma explícita en modo bajo demanda o en segundo plano en modo anticipado. Se procesan hasta tres a la vez y solo para tipos admitidos por el perfil activo. Las descargas se asocian al juego sin reemplazar una copia local existente de un tipo único.
- La cola reintenta los fallos temporales y respeta el plazo de reintento comunicado por el servidor. Los parciales se guardan en la caché y se reanudan con un ETag fuerte y una respuesta de rango válida. Cuando el servidor devuelve el recurso completo, la copia parcial se reemplaza. Los respaldos excluyen la cola y los enlaces transitorios. [Semántica HTTP de If-Range](https://developer.mozilla.org/en-US/docs/Web/HTTP/Reference/Headers/If-Range)
- Aún faltan proveedores adicionales de recursos en línea, cobertura adicional de metadatos, tiendas y cálculo de descargas a partir de catálogos. La cola acepta enlaces directos y resultados confirmados de Commons. Las integraciones autenticadas mantienen sus requisitos de credenciales.

## Imágenes de Wikimedia Commons

- F2-21. Busca en el catálogo público o por el nombre exacto de un archivo. Solo ofrece imágenes originales PNG, JPEG o WebP de hasta 16 MiB con CC0 y sin restricciones adicionales indicadas en los metadatos. La página de Commons permite verificar la imagen y la licencia antes de añadirla a la cola. [Metadatos de licencias de Commons](https://commons.wikimedia.org/wiki/Commons:Machine-readable_data)
- La descarga usa la preferencia anticipada o bajo demanda, comprueba el checksum publicado y conserva la página fuente de la imagen. Las descargas de tipos únicos conservan una asociación local que ya exista. La página de origen queda en el respaldo junto a la asociación del recurso.

## Arte local de Steam

- F2-19. El programa busca por App ID en la caché de Steam. Reconoce icono, logo, tarjeta, fondo y portada en archivos planos y en carpetas por aplicación, incluidas las subcarpetas con hash. La vista previa permite omitir tipos o elegir un archivo. Solo ofrece tipos habilitados y conserva todas las asociaciones existentes. Las imágenes originales de Steam permanecen intactas. [Formatos observados en la caché](https://github.com/Nonary/Vibepollo/issues/554)
- F2-22. La preferencia global y la excepción por juego se guardan en los respaldos. Steam prioriza los archivos etiquetados con la variante elegida y después el arte sin etiqueta regional. Cuando solo quedan variantes de otras regiones se ofrecen para elegir manualmente. La preferencia se aplica a las variantes detectables por nombre en la caché de Steam. La prioridad regional para Commons y otros proveedores queda pendiente mientras no haya datos fiables de edición o región. [Códigos regionales de Steam](https://partner.steamgames.com/doc/store/localization/languages)

## Búsqueda y confirmación de metadatos

- F2-06 y F2-09 parciales. Wikidata busca por título o identificador y propone entidades registradas directamente como videojuego. La búsqueda prioriza los textos en el idioma de la aplicación y usa el idioma nativo cuando está identificado. El usuario confirma o descarta las coincidencias. La confirmación completa campos vacíos y conserva el título de la biblioteca y los valores editados, incluso si el usuario los borró deliberadamente.
- La ficha permite editar 23 campos. A los siete iniciales se suman fecha exacta, franquicia, etiquetas, jugadores, modos, idiomas, clasificación de edad, dispositivos de entrada, región, formato, discos, identificadores, requisitos, espacio, datos técnicos y valoraciones externas. Los respaldos conservan los datos aceptados y las correcciones manuales. Las búsquedas transitorias quedan fuera.
- Biblioteca local propone fichas guardadas de otros registros con el mismo título normalizado y muestra plataforma y edición para su revisión. Con ambas fuentes activas, las propuestas se ordenan según las preferencias. Las coincidencias locales disponibles se muestran incluso si Wikidata falla. Se pueden confirmar sugerencias sucesivas para completar campos todavía vacíos.
- Las consultas usan búsqueda REST, datos enlazados y etiquetas de Wikidata. Se verificaron con el videojuego de prueba Q17185964. Los datos estructurados de Wikidata están disponibles bajo CC0. Siguen pendientes las fuentes de catálogo adicionales, los campos restantes y las imágenes de proveedor. [Acceso a datos de Wikidata](https://www.wikidata.org/wiki/Wikidata:Data_access)
- Wikidata también propone fecha completa cuando se conoce el día, franquicia o serie, jugadores, modos, idiomas, clasificaciones de edad, dispositivos de entrada, formato y motor cuando el catálogo los ofrece. Si limita las peticiones de etiquetas, la propuesta conserva los datos ya recibidos y el proveedor espera antes de otra consulta. [Propiedades de videojuegos en Wikidata](https://www.wikidata.org/wiki/Wikidata:WikiProject_Video_games/Properties)
- F2-18. Wikidata propone puntuaciones en su escala original y conserva la plataforma declarada. Distingue el promedio de la crítica del porcentaje de recomendación cuando el catálogo declara esos métodos. Si falta la etiqueta de plataforma, muestra su identificador. También propone identificadores de Steam, OpenCritic, IGDB y MobyGames. Las correcciones manuales y los campos vaciados se respetan en coincidencias posteriores. [Valoraciones en Wikidata](https://www.wikidata.org/wiki/Property:P444)

## Operaciones en lote

- F2-10. La pantalla muestra las propuestas listas y permite marcar o desmarcar una por juego. Aplicar lote guarda solo las marcadas en una transacción. Si cambió alguna propuesta desde la revisión, se conserva el estado anterior y se solicita revisar nuevamente. La aprobación conserva los cambios manuales y los campos que ya tienen datos.
- F2-11. La edición manual permite buscar y marcar juegos, escoger uno de los campos de ficha disponibles y revisar los títulos y el valor antes de aplicar. La confirmación está en Cancelar al abrirse. Cada juego mantiene los demás campos. Las consultas posteriores respetan las ediciones intencionales, incluido dejar un campo vacío.

## Datos personales del juego

- F2-17. Los favoritos, la valoración opcional de 1 a 5 y el estado se guardan por perfil y edición de juego. Un juego empieza como Pendiente y se puede marcar Jugando, Completado o Abandonado. La biblioteca filtra por favoritos o estado y mantiene la búsqueda y el filtro por origen.
- El respaldo incluye los datos personales. El formulario se abre desde la ficha compartida por Biblioteca, Cuadrícula, Librero y XMB. El historial de sesiones sigue pendiente.

## Edición de imágenes locales

- F2-12. El editor muestra el recorte antes de guardar. Permite arrastrar el área con el ratón, ajustar los cuatro márgenes por píxel y centrar un recorte 1:1, 16:9 o 2:3. Admite giros de 90°, escala del 10 % al 200 % y ajustes de brillo, contraste y saturación. Guardar y Cancelar permanecen en el pie mientras se desplazan los controles.
- Se conserva la imagen original y se guarda un PNG aparte. Las interfaces que muestran el recurso usan la edición. Se puede editar de nuevo, descartar cambios antes de guardar o recuperar el original. Reemplazar el recurso original elimina su edición anterior. Se deduplican los archivos compartidos y se contabiliza el espacio ocupado por ambos. El respaldo conserva las asociaciones y deja los archivos en el almacenamiento de medios.
- F2-13. Al abrir la división, la aplicación propone dos cortes con el lomo centrado, de aproximadamente el 8 % del ancho. Se pueden ajustar ambos cortes por píxel y cambiar el lado de la portada. Se guardan juntas las tres piezas PNG. Si alguna pieza ya existe, la acción de guardar indica que las reemplazará. La carátula completa se conserva.

## Caché de presentación

- F2-14. Cuando Cuadrícula, Librero o XMB reducen una imagen, se guarda la versión de presentación como PNG en segundo plano. La caché usa el hash del archivo que se presenta y el tamaño de destino. Se reutiliza entre juegos e interfaces compatibles y una edición nueva obtiene su propia entrada. Si falla la lectura de la caché, se vuelve a generar desde el recurso.
- Almacenamiento muestra el espacio de esta caché por separado y permite vaciarla. Al iniciar y cada 24 horas se comprueba si hay derivados sin uso durante 30 días. La limpieza conserva originales, ediciones, asociaciones y descargas parciales.

## Compresión sin pérdida

- F2-15. Las escrituras nuevas habilitan la compresión transparente de Windows en la copia administrada temporal si el volumen admite la operación y el tamaño está entre 64 KiB y 30 GiB. Aplican el mismo proceso a importaciones, descargas y ediciones guardadas. El contenido leído, el tamaño lógico, los perfiles de color y el SHA-256 se conservan.
- Almacenamiento muestra el ahorro que reporta Windows y cuenta una sola vez cada hash dentro de los filtros. [Control de compresión de Windows](https://learn.microsoft.com/en-us/windows/win32/api/winioctl/ni-winioctl-fsctl_set_compression)
- F2-20. **Optimizar recursos guardados** comprime las copias existentes. El programa comprueba el hash, el tamaño lógico y el ahorro antes de sustituir el objeto administrado. Un recurso abierto o que no reduce su tamaño permanece como estaba.
- F2-23. Si el volumen rechaza la compresión nativa, Project Launcher intenta guardar una representación interna Brotli. La opción **Preferir compresión portátil** permite usar ese mismo camino en NTFS. Si no hay ahorro, se conservan los bytes sin comprimir. El archivo administrado sigue identificado por el SHA-256 del contenido original. La lectura de imágenes comprimidas valida su tamaño y hash. El formato portátil se comprobó en NTFS con la preferencia activada. La prueba en una unidad exFAT real queda pendiente. [BrotliStream de .NET](https://learn.microsoft.com/en-us/dotnet/api/system.io.compression.brotlistream)
