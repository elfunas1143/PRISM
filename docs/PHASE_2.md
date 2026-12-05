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

## Primer incremento

- F2-01 a F2-04. La migración SQLite conserva los perfiles. Todos los perfiles usan una sola biblioteca. Se añaden EXE, accesos directos LNK, ROM e imágenes de disco, carpetas de ROM filtradas por extensión y enlaces HTTP/S. Se puede buscar y editar el título. Reimportar conserva el título editado. Las ediciones identificadas por separado y las distintas rutas conservan sus propios registros.
- La interfaz informa si falta un archivo y conserva el registro para recuperar la disponibilidad cuando el archivo vuelva. Los enlaces quedan guardados sin consultarlos. El lanzamiento se implementa en la fase 3.
- F2-05 a F2-07 siguen en curso. Se detectó Steam y sus manifiestos locales en el equipo. La importación de instalados requiere validar la detección en varias rutas y distinguir juegos de componentes auxiliares. Para el catálogo poseído, Valve exige clave de API, identificador Steam y visibilidad de los datos. [Steamworks GetOwnedGames](https://partner.steamgames.com/doc/webapi/IPlayerService#GetOwnedGames)
- IGDB documenta autenticación Twitch mediante Client ID y Client Secret, y uso no comercial bajo los términos correspondientes. Las integraciones que requieran cuenta y API se verificarán con credenciales autorizadas. [Documentación de IGDB](https://api-docs.igdb.com/)
