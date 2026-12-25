# Licencias de recursos gráficos y de audio

Registro de origen y condiciones de los recursos de terceros de la XMB y la Cuadrícula. **Revisar este documento antes de cualquier publicación o distribución** del programa (P-PLAN-03, D-PLAN-02).

## Ilustraciones locales de Biboo Clock y Pebble Clock

El launcher de desarrollo lee los recortes PNG de `build/personal-clock-art`. El empaquetado personal copia los cinco archivos a `personal-clock-art` junto al ejecutable del portable. El instalador conserva esa carpeta. Los recortes quedan fuera de Git y las imágenes conservan la autoría de sus respectivos creadores.

- `biboo-chibi.png` procede de la imagen pública de [TheCatrizable en DeviantArt](https://www.deviantart.com/thecatrizable/art/Chibi-Hololive-Advent-Koseki-bijou-1122346773).
- `pebble-party-a.png` y `pebble-party-b.png` proceden de la [ilustración alegre indicada en Safebooru](https://safebooru.org/images/4619/ca4dcf04964b0e47151e50df12890f14c900781a.jpg).
- `pebble-official.png` procede de la [imagen de producto de GeekJack](https://shop.geekjack.net/cdn/shop/files/COk7lQ94vaS84byt.jpg?v=1713135045).
- `pebble-simple.png` procede de la [ilustración simplificada indicada en Safebooru](https://safebooru.org/images/4397/3a215efd18d6618f67fb53be6b2119096153e4cd.jpg).

## 1. Logotipos originales de las plataformas

- **Autorización:** el usuario autoriza expresamente los logotipos originales de las plataformas para su **instalación personal** y no quiere que se sustituyan por símbolos genéricos (R6, especificación 14).
- **Origen de los logotipos de XMB y Librero:** Wikimedia Commons.
- **Incluidos en el programa (2026-12-17):** por instrucción del usuario, el programa trae los PNG de Commons (500–640 px) en `src/ProjectLauncher/PlatformLogos/`, incrustados en el ensamblado. La XMB y las placas del Librero los usan desde el primer arranque; la XMB ya no los descarga. Un logotipo propio (`shelf_logos`) los sustituye. `scripts/PlatformLogoAssets.ps1` los vuelve a descargar desde la misma tabla. **Esto sí redistribuye los archivos:** antes de publicar, revisar las marcas y la atribución CC BY-SA 4.0 de Xbox Series X/S.
- **Reloj PlayStation de la Cuadrícula:** incluye el pictograma monocromático de [Simple Icons 5.0.0](https://app.unpkg.com/simple-icons%405.0.0/files/icons/playstation.js) para la instalación personal. PlayStation es una marca de Sony Interactive Entertainment.
- **Formato:** Commons dibuja el SVG original como PNG de 640 px (miniatura oficial; algunos a 500 px). La XMB lo muestra en blanco, como los iconos de PS3, sin alterar su forma.
- **Tabla:** `src/ProjectLauncher.Core/PlatformLogos.cs` (archivo de Commons, licencia indicada por Commons y alias de plataforma). `scripts/PlatformLogoAssets.ps1` descarga desde ella los PNG incluidos.

| Plataformas | Archivo de Commons | Licencia según Commons |
| --- | --- | --- |
| PlayStation | File:PlayStation logo.svg | Dominio público |
| PlayStation 2 | File:PlayStation 2 logo.svg | Dominio público |
| PlayStation 3 | File:PlayStation 3 logo (2009).svg | Dominio público |
| PlayStation 4 | File:PlayStation 4 logo and wordmark.svg | Dominio público |
| PlayStation 5 | File:PlayStation 5 logo and wordmark.svg | Dominio público |
| PSP | File:PSP Logo.svg | Dominio público |
| PlayStation Vita | File:PlayStation Vita logo.svg | Dominio público |
| NES | File:NES logo.svg | Dominio público |
| Super Nintendo | File:SNES logo.svg | Dominio público |
| Nintendo 64 | File:Nintendo 64 wordmark.svg | Dominio público |
| GameCube | File:Nintendo GameCube Official Logo.svg | Dominio público |
| Wii | File:Wii.svg | Dominio público |
| Wii U | File:WiiU.svg | Dominio público |
| Nintendo Switch | File:Nintendo Switch Logo.svg | Dominio público |
| Nintendo Switch 2 | File:Nintendo Switch 2 logo.svg | Dominio público |
| Game Boy | File:Nintendo Game Boy Logo.svg | Dominio público |
| Game Boy Color | File:Game Boy Color logo.svg | Dominio público |
| Game Boy Advance | File:Game Boy Advance logo.svg | Dominio público |
| Nintendo DS | File:Nintendo DS Logo.svg | Dominio público |
| Nintendo 3DS | File:Nintendo 3DS logo.svg | Dominio público |
| Master System | File:Master System Logo.svg | Dominio público |
| Genesis | File:Sega genesis logo.svg | Dominio público |
| Mega Drive | File:MegaDriveJPLogo.svg | Dominio público |
| Saturn | File:Sega Saturn USA logo.svg | Dominio público |
| Dreamcast | File:Dreamcast logo.svg | Dominio público |
| Game Gear | File:Game gear us-jp logo.svg | Dominio público |
| Xbox | File:Xbox Logo 2001.svg | Dominio público |
| Xbox 360 | File:Xbox 360 wordmark.svg | Dominio público |
| Xbox One | File:Xbox One logo wordmark.svg | Dominio público |
| Xbox Series X/S | File:Xbox Series X Logo.svg | CC BY-SA 4.0 |
| Atari 2600 | File:Atari 2600 logo.svg | Dominio público |
| Neo Geo | File:Neo Geo logo.svg | Dominio público |
| Windows | File:Windows logo - 2021.svg | Dominio público |
| Steam | File:Steam icon logo.svg | Dominio público |
| Epic Games | File:Epic Games logo.svg | Dominio público |

Licencias consultadas en la API de Commons el 2026-12-09.

- **Consideraciones antes de publicar:**
  - «Dominio público» en Commons (PD-textlogo) se refiere al derecho de autor. Todos son **marcas registradas** de sus propietarios (Sony, Nintendo, Sega, Microsoft, Atari, SNK, Valve, Epic Games): su uso en un producto distribuido puede sugerir respaldo o afiliación y requiere revisión legal.
  - Xbox Series X/S (CC BY-SA 4.0) exige atribución y compartir igual si se redistribuye la imagen.
  - Las capturas de `docs/archive/redesign/screenshots/R6/` muestran logotipos descargados así; no publicar esas capturas sin la misma revisión.

## 2. Sonidos originales de PS3

- **Autorización:** el usuario quiere los sonidos originales de PS3 en su instalación personal, con la misma autorización que los logotipos (D-PLAN-02).
- Los efectos de Sony Interactive Entertainment proceden de [MaXMB, Original Sounds](https://github.com/MaxiBono/MaXMB/tree/abf0b81ccff022c2dea10a86e3ab32f9ebc8ec8f/content/Sound%20Effects/Original%20Sounds). Se usan cursor.ogg, enter.ogg (como confirm.ogg) y back.ogg. La atribución procede del repositorio y no se ha contrastado con el firmware.
- Solo para uso personal. Los audios quedan fuera de Git en build/personal-xmb. Package.ps1 los copia junto al ejecutable cuando existe esa carpeta. El launcher no los descarga. Mantiene las importaciones anteriores de sounds/xmb y usa tonos propios si faltan los recursos.
- Antes de distribuir, excluir personal-xmb de la compilación y revisar permisos. No se ha acreditado licencia de redistribución.

## 2 bis. Sonidos originales de la primera Xbox (Panel X)

- **Autorización:** el usuario los quiere incluidos en su instalación personal, como los de PS3 (2026-12-24).
- Procedencia: 60 archivos de `Data/Audio` de [MrMilenko/Theseus](https://github.com/MrMilenko/Theseus/tree/9f2a46aed3983837cdc6dc8264bc18dfc77001ef/Data/Audio) (commit 9f2a46a), descargados con permiso del usuario el 2026-12-24 y convertidos con ffmpeg de ADPCM de Xbox a WAV PCM (los cortos) y OGG (los largos), sin otro cambio. No se ha contrastado con una consola.
- Son efectos y ambientes de Microsoft. Quedan fuera de Git, en `build/personal-panel`, con el nombre original de cada archivo; `Package.ps1` copia la carpeta junto al ejecutable cuando existe. El launcher no los descarga y usa sonidos propios si faltan.
- Antes de distribuir, excluir `personal-panel` y reevaluar el emblema de la equis: se parece a una marca de Microsoft. Prisma es la alternativa propia. Los dibujos del Panel X son propios, hechos a semejanza del original.

## 2 ter. Sonidos originales de la Wii (interfaz Canales)

- **Autorización:** el usuario los quiere incluidos en su instalación personal, como los del Panel X (2026-12-24).
- Procedencia: 22 MP3 de `audio/` y `assets/channels/<canal>/audio.mp3` de [WiiDesk/WiiDesk](https://github.com/WiiDesk/WiiDesk/tree/d5beb9050103982f0219eb74df074ede6136ed88) (commit d5beb90, repositorio AGPL-3.0), descargados el 2026-12-24 y convertidos con ffmpeg a WAV (los cortos) y OGG (los largos). No se han contrastado con una consola.
- Son efectos y música de Nintendo: la licencia del repositorio no acredita permiso sobre ellos. Quedan fuera de Git, en `build/personal-wii`; `Package.ps1` copia la carpeta junto al ejecutable cuando existe. El launcher no los descarga y usa sonidos propios si faltan.
- Antes de distribuir, excluir `personal-wii` y reevaluar el nombre «Wii» y la forma del menú. Los dibujos son propios, hechos a semejanza del original.

## 2 quater. Sonidos originales de la Dreamcast (interfaz Espiral)

- **Autorización:** el usuario los quiere incluidos en su instalación personal, como los de Canales (2026-12-25).
- Procedencia: ocho WAV de `app/src/themes/dreamcast-bios/assets/sounds/` de [josegonzalez/cfw-ui-mockups](https://github.com/josegonzalez/cfw-ui-mockups/tree/b80bb43ac5b2542d8bb8b23ec597e6cfd0da17e8/app/src/themes/dreamcast-bios/assets/sounds) (commit b80bb43), descargados el 2026-12-25 sin cambios. El repositorio dice que salen de la BIOS 1.01d; no se han contrastado con una consola.
- Son efectos de Sega: el repositorio no acredita permiso sobre ellos. Quedan fuera de Git, en `build/personal-spiral`; `Package.ps1` copia la carpeta junto al ejecutable cuando existe. El launcher no los descarga y usa tonos propios si faltan.
- Antes de distribuir, excluir `personal-spiral` y reevaluar el parecido del menú y de la tarjeta. Los dibujos son propios, hechos a semejanza del original, sin el logotipo de la consola.

## 2 quinquies. Sonidos originales de las seis interfaces de consola

- **Autorización:** el usuario los quiere incluidos en su instalación personal, como los de Espiral (2026-12-25).
- Procedencia, descargados el 2026-12-25. Ninguno se ha contrastado con una consola:
  - Espectro (`personal-spectrum`): archive.org `scph-1001-00000`. Los efectos del menú se han preparado a partir de las tres muestras de la consola.
  - Torres (`personal-towers`): archive.org `scph-10000-00010`. Qué efecto suena en cada acción se decidió analizando los archivos, sin escucharlos en la consola.
  - Cubo (`personal-cube`): GitHub `VortexisTV/GameCube-SFX` y `VortexisTV/GameCube-Menu-Music`.
  - Plaza (`personal-plaza`): archive.org `wiiumusic` y `console-boot-sounds`. Solo arranque, inicio de juego y música.
  - Nave (`personal-ship`): archive.org `Boot_Sounds_Compilation`. Solo arranque.
  - Burbujas (`personal-bubbles`): archive.org `ps-vita-system-audio-soundtrack`. Solo la música del menú.
- Animaciones de inicio (2026-12-25): cada `boot.wav` suena con la suya. Los de `personal-xmb` y `personal-wii` salen de archive.org `console-boot-sounds`, y el de `personal-panel`, de archive.org `Boot_Sounds_Compilation`. En los de Panel X, Canales y Torres se ajustaron los silencios.
- Las animaciones son dibujos propios hechos a semejanza de los originales, con el texto PRISM. **Antes de distribuir, retirar o rehacer `IntroScenes*.cs` y `IntroKit.cs` (`IntroLetters`):** los símbolos de la P y la S, de la equis, del cubo y de la espiral se parecen a marcas de Sony, Microsoft, Nintendo y Sega.
- Donde falta un efecto original suenan tonos propios de PRISM (`ConsoleSounds`).
- Son de Sony, Nintendo y Sega: ninguna de esas páginas acredita permiso. Quedan fuera de Git, en `build/personal-*`; `Package.ps1` copia las carpetas junto al ejecutable. El launcher no los descarga.
- Antes de distribuir, excluir las seis carpetas y reevaluar el parecido de los menús. Los dibujos de los menús son propios, sin logotipos de las consolas; las animaciones de inicio sí se parecen a ellos.

## 3. Tipografía

Archivo (Espectro), Jost (Torres), M PLUS Rounded 1c y Doto (Cubo y Plaza), Saira Extra Condensed (Nave) y Open Sans (Burbujas) son SIL OFL 1.1 y se incluyen; sus licencias están en `licenses/`.

Share, la letra del Panel X, también es SIL OFL 1.1 y se incluye (`licenses/OFL-1.1-Share.txt`).

M PLUS 1p (SIL Open Font License 1.1) sí se incluye en el programa. Licencia en `licenses/OFL-1.1-MPLUS1p.txt`; registrada en `THIRD_PARTY_NOTICES.md` y `docs/DEPENDENCIES.md`. La OFL permite incluirla y redistribuirla con el programa; no permite venderla por separado.

## Imágenes de los proveedores de recursos (R7, 2026-12-10)

- El programa no incluye ninguna imagen de proveedores: el usuario las busca y descarga para su instalación personal desde el administrador de recursos.
- **Wikimedia Commons:** solo se ofrecen imágenes CC0, con su página de origen.
- **Cover Art Archive (MusicBrainz):** las portadas pertenecen a sus titulares; el archivo las sirve para identificar publicaciones. Los datos de MusicBrainz son CC0.
- **SteamGridDB y Discogs:** imágenes subidas por sus comunidades, con los derechos de sus titulares; se usan con la clave personal del usuario y según las condiciones de cada API.
- **Arte musical (2026-12-13): iTunes, Deezer y TheAudioDB.** Portadas con los derechos de sus titulares, obtenidas con las API públicas de cada servicio (TheAudioDB con su clave gratuita pública). Se descargan para la instalación personal del usuario; Apple y Deezer orientan sus API a promocionar o enlazar su propio catálogo, así que antes de distribuir capturas o bibliotecas con estas imágenes hay que revisar sus condiciones. Fanart.tv se retiró el 2026-12-18 por instrucción del usuario.
- **LaunchBox Games Database:** la base (`Metadata.zip`) y las imágenes de `images.launchbox-app.com` pertenecen a LaunchBox y a quienes las subieron. El programa no incluye la base: el usuario la descarga a su caché (`cache/launchbox/`, fuera de las copias).
- **Búsqueda de vinilos (2026-12-18):** usa Discogs, Cover Art Archive y, si el usuario lo activa, Bing. Brave Search y las búsquedas en tiendas se retiraron el mismo día por instrucción del usuario.
  - De Discogs y de la web solo se guarda el disco recortado que el usuario aplica, con su URL de origen; la foto original solo se conserva si viene de Cover Art Archive.
  - Las imágenes conservan los derechos de sus titulares y son para la instalación personal del usuario.
- **Bing Imágenes:** los resultados son imágenes de terceros con sus propios derechos. Leer Bing va contra sus condiciones: es una excepción personal del usuario (D-R7-07) que no autoriza a distribuir.
- Antes de distribuir una biblioteca o unas capturas con estas imágenes, hay que revisar sus derechos. Las capturas de R7 usan solo el arte de prueba de la galería (las etiquetas «LaunchBox» y «Bing» de las capturas son simuladas).
