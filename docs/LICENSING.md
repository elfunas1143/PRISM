# Licencias de los recursos de la XMB (R6)

Registro de origen y condiciones de los recursos de terceros que usa la XMB. **Revisar este documento antes de cualquier publicación o distribución** del programa (P-PLAN-03, D-PLAN-02).

## 1. Logotipos originales de las plataformas

- **Autorización:** el usuario autoriza expresamente los logotipos originales de las plataformas para su **instalación personal** y no quiere que se sustituyan por símbolos genéricos (R6, especificación 14).
- **Origen:** Wikimedia Commons. El programa no incluye ningún logotipo. Se descargan solo cuando el usuario lo pide desde la XMB (Triángulo → «Logotipos de las categorías…» → «Descargar logotipos originales»), a sus datos (`shelf_logos`, almacén compartido con las placas del Librero).
- **Formato:** Commons dibuja el SVG original como PNG de 640 px (miniatura oficial). La XMB lo muestra en blanco, como los iconos de PS3, sin alterar su forma.
- **Tabla:** `src/ProjectLauncher.Core/PlatformLogos.cs` (archivo de Commons, licencia indicada por Commons y alias de plataforma). Cada descarga registra en el registro técnico la página de origen.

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
  - Mientras la descarga sea a petición del usuario y para su propia instalación, el programa no redistribuye los archivos.
  - Las capturas de `docs/archive/redesign/screenshots/R6/` muestran logotipos descargados así; no publicar esas capturas sin la misma revisión.

## 2. Sonidos originales de PS3

- **Autorización:** el usuario quiere los sonidos originales de PS3 en su instalación personal, con la misma autorización que los logotipos (D-PLAN-02).
- **Origen:** el programa **no descarga ni incluye** los sonidos originales. Son de Sony Interactive Entertainment y forman parte del firmware de PS3 (`system_plugin.rco`); no hay una fuente pública con licencia de la que obtenerlos. El usuario importa sus propias copias desde una carpeta (Triángulo → «Sonidos de la XMB…» → «Importar sonidos originales»). Se copian a `sounds/xmb` dentro de sus datos, nunca a Git ni al paquete.
- **Reconocimiento:** por el nombre del archivo (`snd_cursor`, `snd_decide`, `snd_cancel`, `snd_option`, `snd_system_ok`, `snd_system_ng`, `snd_category…`, o nombres simples como `move`, `confirm`, `back`), en WAV, OGG o MP3 de hasta 10 MB (`XmbSoundFiles`).
- **Sin ellos:** la XMB usa sonidos propios sintetizados al arrancar (`XmbSounds`), originales del proyecto.
- **Consideraciones antes de publicar:** los sonidos originales son obras protegidas de Sony. No pueden incluirse en un paquete público ni ofrecerse para descarga; la función de importación solo debe usarse con copias que el usuario tenga derecho a usar.

## 3. Tipografía

M PLUS 1p (SIL Open Font License 1.1) sí se incluye en el programa. Licencia en `licenses/OFL-1.1-MPLUS1p.txt`; registrada en `THIRD_PARTY_NOTICES.md` y `docs/DEPENDENCIES.md`. La OFL permite incluirla y redistribuirla con el programa; no permite venderla por separado.

## Imágenes de los proveedores de recursos (R7, 2026-12-10)

- El programa no incluye ninguna imagen de proveedores: el usuario las busca y descarga para su instalación personal desde el administrador de recursos.
- **Wikimedia Commons:** solo se ofrecen imágenes CC0, con su página de origen.
- **Cover Art Archive (MusicBrainz):** las portadas pertenecen a sus titulares; el archivo las sirve para identificar publicaciones. Los datos de MusicBrainz son CC0.
- **SteamGridDB y Discogs:** imágenes subidas por sus comunidades, con los derechos de sus titulares; se usan con la clave personal del usuario y según las condiciones de cada API.
- **Arte musical (2026-12-13): iTunes, Deezer, TheAudioDB y Fanart.tv.** Portadas con los derechos de sus titulares, obtenidas con las API públicas de cada servicio (Fanart.tv con la clave personal del usuario; TheAudioDB con su clave gratuita pública). Se descargan para la instalación personal del usuario; Apple y Deezer orientan sus API a promocionar o enlazar su propio catálogo, así que antes de distribuir capturas o bibliotecas con estas imágenes hay que revisar sus condiciones. Spotify no se integra porque su política solo permite mostrar las portadas junto a su contenido y sin modificarlas; VGMdb y Bandcamp no se integran porque no ofrecen una vía automática permitida.
- **LaunchBox Games Database:** la base (`Metadata.zip`) y las imágenes de `images.launchbox-app.com` pertenecen a LaunchBox y a quienes las subieron. El programa no incluye la base: el usuario la descarga a su caché (`cache/launchbox/`, fuera de las copias).
- **Bing Imágenes:** los resultados son imágenes de terceros con sus propios derechos. Leer Bing va contra sus condiciones: es una excepción personal del usuario (D-R7-07) que no autoriza a distribuir.
- Antes de distribuir una biblioteca o unas capturas con estas imágenes, hay que revisar sus derechos. Las capturas de R7 usan solo el arte de prueba de la galería (las etiquetas «LaunchBox» y «Bing» de las capturas son simuladas).
