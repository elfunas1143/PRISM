# Recursos multimedia

La revisión del 2026-12-05 confirma el embed oculto para música de fondo y toma Bookshelf como referencia. La integración sigue pendiente de la fase 8. [Registro de decisiones](DECISIONS.md)
Tipos: icono cuadrado, logo, tarjeta, fondo estático, capturas, música, portada/contraportada/lomo, disco/cartucho, manual, interior, carátula completa, folleto. Proveedores candidatos SteamGridDB, ScreenScraper, LaunchBox Games Database, The Cover Project, IGDB, Steam, archivos locales; verificar derechos y API. Prioridad independiente por tipo. Selección automática reemplazable, descarga automática/manual, solo necesarios para interfaces activadas. Separar carátula completa en tres partes automáticamente; permitir corregir recortes. Editor recortar/escalar/rotar/ajustar. Preferencia regional global con excepciones. Un recurso por tipo (salvo colecciones inherentemente múltiples como capturas, discos y videos según requisitos; confirmar ambigüedad si afecta producto). Manual PDF, imágenes, CBZ. Plantillas y modelos oficiales/comunitarios. Música de fondo por juego: búsqueda automática/importación manual, una canción. Deseo explícito: YouTube seleccionado previamente, streaming sin descarga y sin embed visible; bloqueado hasta método autorizado. No sustituir silenciosamente. Archivos locales y fuentes permitidas independientes. Biblioteca musical tiene prioridad sobre música de juego; videos pausan toda música. Ver TECHNICAL_PENDING.

## Edición local

El editor de recursos admite imágenes estáticas PNG, JPEG, WebP y BMP de hasta 16 MiB. La edición se guarda como PNG de hasta 8192 píxeles por lado y 16 MiB. El original se conserva y la interfaz puede recuperarlo. Cada sesión parte de la imagen actualmente visible. Los ajustes se aplican al guardar.

**Dividir carátula** propone un lomo centrado y muestra las tres piezas. La posición inicial se calcula por proporción. Ajusta los cortes si el lomo está desplazado o el ancho cambia según la edición. Se admite la portada en cualquiera de los dos lados. Cada pieza se guarda como PNG de hasta 16 MiB y se puede editar por separado. Se conserva la carátula completa.

Los derivados de presentación se guardan en `cache/presentation-v1`. Se generan al reducir una imagen estática para su presentación, hasta 192 píxeles por lado para iconos y 1920 para los demás tipos mostrados. PNG conserva los píxeles de ese derivado.

Los archivos administrados pueden ocupar menos espacio mediante la compresión transparente del volumen o la compresión interna Brotli. Los nuevos se procesan al importarlos y los existentes desde Almacenamiento. Los recursos conservan sus bytes originales, incluidos los metadatos, y mantienen el mismo hash. Para mover una biblioteca que usa compresión interna, lleva la carpeta de datos junto a una compilación compatible con el esquema 17. Los recursos animados siguen pendientes.

El arte local de Steam se consulta y copia por App ID en juegos ya importados. Los originales de Steam se conservan. La copia queda en el almacenamiento de recursos y admite las mismas herramientas de edición que otros archivos locales.

La región preferida para Steam se puede fijar globalmente y ajustar por juego. Las variantes detectadas por nombre admiten América Latina, España, Brasil, Japón y Corea del Sur. El arte sin etiqueta regional sirve de alternativa. Las variantes de otras regiones siguen disponibles en el selector manual. [Localización de Steamworks](https://partner.steamgames.com/doc/store/localization/languages)

La búsqueda de Commons conecta con su catálogo público. La primera integración admite originales raster con licencia CC0 confirmada por sus metadatos. Se puede revisar el original en Commons antes de ponerlo en la cola. Los recursos guardados conservan un enlace a esa ficha. Las demás licencias y la prioridad regional en Commons siguen pendientes. [Reutilización de imágenes de Commons](https://commons.wikimedia.org/wiki/Commons:Reusing_content_outside_Wikimedia)
