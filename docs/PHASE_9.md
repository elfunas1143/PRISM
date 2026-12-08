# Fase 9

Vídeos de los juegos: locales y de YouTube, búsqueda, reproductores y TV. Requisitos de origen: [VIDEO_PLAYER.md](VIDEO_PLAYER.md), [MULTIMEDIA.md](MULTIMEDIA.md), [INTERFACE_GRID.md](INTERFACE_GRID.md), [INTERFACE_XMB.md](INTERFACE_XMB.md) (F7-10), [INTERFACE_SHELF.md](INTERFACE_SHELF.md) y el punto 9 de [ROADMAP.md](ROADMAP.md).

| ID | Criterio | Evidencia prevista |
| --- | --- | --- |
| F9-01 | Varios vídeos por juego: tráileres, anuncios, entrevistas, documentales y diarios de desarrollo; gestión por juego (tipo, título, quitar uno a uno) desde la ficha en las tres interfaces | Pruebas del núcleo (`VideoTests`); regresión con mando |
| F9-02 | Búsqueda automática en YouTube en el idioma del programa, con términos editables y búsquedas sugeridas por tipo; resultados con miniatura, canal, duración y tipo; vista previa; selección múltiple con confirmación; sin duplicados; cancelación y errores explicados | Pruebas del núcleo; regresión con mando; búsqueda real en `YouTubeLive.ps1` |
| F9-03 | Gameplays excluidos, también en la búsqueda automática (partidas, guías, let's plays, longplays, speedruns, directos, episodios numerados, vídeos de más de una hora que no sean documentales ni entrevistas); un enlace manual que parece gameplay pide confirmación | Pruebas del clasificador; exclusión real en `YouTubeLive.ps1` |
| F9-04 | Adición manual: enlace de YouTube o archivo local (MP4, M4V, MKV, WebM, AVI, MOV, WMV, MPEG, TS, FLV, OGV), referido sin copiarlo | Pruebas del núcleo; regresión |
| F9-05 | Reproducir solo al pedirlo; calidad automática según la conexión medida (360p a 1080p) o fija | Pruebas de `VideoQuality`; medida real en `YouTubeLive.ps1` |
| F9-06 | Copia sin conexión para uso personal: imagen y sonido tal como los sirve YouTube, sin recodificar; recursos compartidos entre juegos; quitar la copia o el vídeo borra solo lo descargado | Pruebas del núcleo; regresión; descarga y reproducción sin conexión reales |
| F9-07 | Cuadrícula: ventana superpuesta o pantalla completa, recordada | Regresión con mando |
| F9-08 | XMB: categoría Vídeos, vídeo integrado en la presentación o a pantalla completa, recordado (cierra F7-10) | Regresión con mando; streaming real en la XMB |
| F9-09 | Librero: TV 3D en su posición, audio normal, cámara frente al TV durante la reproducción, pantalla completa alternable, controles básicos y vuelta al juego seleccionado al terminar | Regresión con mando; streaming real en el TV |
| F9-10 | Propuestas del TV: estilos moderno, LCD, CRT y madera; curvatura, scanlines, fósforo y aspecto activables; animación de encendido y apagado | Regresión del diálogo Televisor; validación visual del usuario |
| F9-11 | Pausar toda la música durante el vídeo y reanudarla al terminar | Regresión y `YouTubeLive.ps1` |
| F9-12 | Controles básicos: pausa, ±10 s, posición con el ratón, detener (Atrás), pantalla completa (botón o doble clic), con mando, teclado y ratón | Regresión con mando |

## Estado

Fase cerrada el 2026-12-07 (Claude Code). Todos los criterios están implementados y verificados en Windows 11:
- Pruebas automáticas y regresión con mando, sin red y con YouTube simulado.
- Verificación real contra YouTube con `scripts/YouTubeLive.ps1`.
- F9-10 (estilos y efectos del TV) es una propuesta visual que funciona y está probada, pero falta la validación visual del usuario en pantalla completa.

### Commits

- **a637c5f:** núcleo, motor de vídeo y búsqueda (esquema 31).
- **96d59c4:** reproductor en las tres interfaces y televisor del Librero.
- **40cb8e1:** verificación real y más cobertura del reproductor.
- **Commit de cierre:** documentación.

### Evidencia simulada (sin red)

- **`VideoTests`, 35 pruebas:**
  - Clasificador de tipos y de gameplays, y consultas por idioma y título (base, original y CJK).
  - Lectura y mezcla de resultados, errores, resultados vacíos y cancelación.
  - Calidad por ancho de banda.
  - Almacén: duplicados, descargas compartidas entre juegos, borrado solo de lo descargado y persistencia.
  - Preferencias, descarga simulada y servidor local por rangos.
  - LibVLC decodifica un AVI con un WAV aparte: imagen, orientación, pico del tono y duración. Pausa, reanudación y salto.
- **Regresión con mando (`CheckVideos` en `ProfilesScreen.Smoke.cs`), sin ventana y en escritorio:**
  - Recorre la Cuadrícula, la XMB y el Librero con mando, teclado y ratón, sobre un yt-dlp simulado que sirve los AVI y WAV sintéticos.
  - Gestión: búsqueda con exclusión de gameplay, vista previa, selección múltiple y confirmación, enlace manual con segunda confirmación, archivo local, tipo, título, descarga y quitar.
  - Reproductor: ventana y pantalla completa recordadas, controles, ±10 s, posición con el ratón y doble clic.
  - XMB: categoría Vídeos e integrado o a pantalla completa.
  - Librero: el TV y su diálogo de estilos.
  - Música: pausa y reanudación.

### Evidencia real contra YouTube (`scripts/YouTubeLive.ps1`, 2026-12-07)

Contenido: el tráiler de «Sintel», de Blender Foundation (CC BY 3.0 según durian.blender.org), y la película completa para el error sin conexión. De juegos comerciales solo se buscó; no se reprodujo ni descargó nada. Resultados:
- **Búsqueda:** 15 resultados, con el tráiler encontrado y clasificado (canal Blender, 53 s). La búsqueda «Chrono Trigger gameplay walkthrough» excluyó sus 15 resultados y no conservó ninguno. Se descargó la miniatura, y volver a añadir el vídeo no lo duplica.
- **Streaming en la Cuadrícula:**
  - Imagen de 1280 × 560 (546p para los 720p pedidos), con 124 a 131 fotogramas en unos 5 s.
  - El sonido llega al bus Video (pico de -9,4 dB) y la música se pausa.
  - Pausa, reanudación y salto a 41 s funcionan.
  - Al terminar, el reproductor se cierra solo y la música continúa.
  - Velocidad medida entre 218 y 341 Mbit/s, guardada para la calidad automática (→ 1080p).
- **XMB:** Confirmar sobre la categoría Vídeos reproduce el tráiler integrado en la zona de presentación.
- **Librero:** el tráiler se ve en la pantalla del TV.
- **Descarga desde la pantalla de gestión:**
  - Se guardan `….video.mp4` (10,7 MB, 1080p) y `….audio.m4a` (827 KB) por separado, sin unir ni recodificar, y el estado lo indica.
  - Sin conexión, la copia se reproduce a 1920 × 832.
  - Un vídeo por streaming sin conexión muestra el error de yt-dlp.
  - Quitar el vídeo borra su copia.
- **Ejecuciones:** la verificación completa (fases 8 y 9) pasa sin ventana con el proyecto (`YouTubeLive.ps1`) y con el portable `build/portable-be1fae28` (`-Portable`). La variante en escritorio (`-Windowed`) no se repitió en la fase 9.

### Portable

`Package.ps1` generó `build/portable-be1fae28/ProjectLauncher.exe` (318 MB, incluido LibVLC), con las comprobaciones de motor, arranque y mando correctas, y pasa la verificación real completa de YouTube.

### Diseño

- **Núcleo (`GameVideos.cs`, esquema 31):** `game_videos` (vídeos por juego, únicos por juego y fuente) y `video_preferences` (por perfil). `GameVideoStore`, `VideoClassifier`, `VideoQueries`, `VideoSearch` (yt-dlp `ytsearchN:`, sin clave de API) y `VideoQuality`.
- **yt-dlp:** `ResolveVideoAsync` pide H.264 con AAC hasta la altura elegida (`bv[height<=H][vcodec^=avc1]+ba[ext=m4a]/…`). `DownloadVideoAsync` guarda la imagen (`.video.ext`) y, si YouTube la sirve aparte, el sonido (`.audio.ext`), sin unirlos: no hace falta FFmpeg y nada se recodifica.
- **Motor (`ProjectLauncher.Media.Windows`):**
  - `VlcVideoEngine` es una instancia de LibVLC propia, separada de la de música (`--no-video`).
  - `VlcVideoDecoder` entrega fotogramas RGBA (hasta 1920 × 1080) y sonido PCM estéreo a Godot. El sonido separado entra con `:input-slave`.
  - `LocalStreamProxy` sirve los enlaces de YouTube a LibVLC desde 127.0.0.1 por rangos acotados con reintentos (`RangedHttpStream`), y mide la velocidad para la calidad automática.
- **Godot:**
  - `LauncherVideo` es el reproductor global: textura, bus de audio «Video», y pausa y reanudación de la música.
  - `ProfilesScreen.Videos.cs` contiene la gestión, la búsqueda y el reproductor, que se dibuja en una `CanvasLayer` con cuatro superficies: ventana, pantalla completa, integrada (XMB) y televisor (Librero).
  - `ProfilesScreen.ShelfTelevision.cs` contiene el televisor y su shader de pantalla.
- **Pruebas sin red:** `SyntheticVideo` escribe AVI sin comprimir con una barra móvil y WAV con un tono, para las pruebas del núcleo y la regresión.
