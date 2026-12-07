# Fase 8

Biblioteca musical. Requisitos de origen: [MUSIC_LIBRARY.md](MUSIC_LIBRARY.md), [MULTIMEDIA.md](MULTIMEDIA.md), [INTERFACE_SHELF.md](INTERFACE_SHELF.md), [INTERFACE_XMB.md](INTERFACE_XMB.md) y el punto 8 de [ROADMAP.md](ROADMAP.md).

| ID | Criterio | Evidencia prevista |
| --- | --- | --- |
| F8-01 | Biblioteca independiente de los juegos con archivos locales (MP3, OGG, Opus, FLAC, WAV, M4A, AAC, WMA, AIFF, APE, WavPack) | Pruebas del núcleo: escaneo, agrupación por álbum y disco, arte de carpeta y embebido |
| F8-02 | Separación obligatoria de bandas sonoras (juegos, películas, series, anime, otros medios) y álbumes (álbum, single, EP, recopilación, concierto) en la interfaz y las estadísticas | Pruebas del núcleo; regresión: pestañas separadas |
| F8-03 | Clasificación obligatoria al importar con sugerencia corregible; reclasificar mueve las estadísticas | Pruebas del núcleo; regresión del diálogo de clasificación y de la edición |
| F8-04 | Listas personalizadas que mezclan categorías; cada canción cuenta en su categoría original | Pruebas del núcleo; regresión de listas |
| F8-05 | Favoritos de álbumes y canciones; estadísticas por canción, álbum y artista, por perfil | Pruebas del núcleo; regresión de favoritos y estadísticas tras una escucha real |
| F8-06 | Metadatos automáticos desde las etiquetas, editables; sin letras | Prueba de LibVLC; regresión del editor |
| F8-07 | Reproducción en segundo plano al navegar, con prioridad sobre la música de los juegos; pausa al lanzar un juego y reanudación al volver (propuesta, desactivable) | Regresión: la música sigue entre pantallas, cede la XMB y se pausa al jugar |
| F8-08 | Acceso por la sección Música y por un menú rápido | Regresión: botón Música de las tres interfaces y atajo F5 o botón del mando |
| F8-09 | Cuadrícula: app moderna con las dos secciones, controles, cola, búsqueda, aleatorio y repetición | Regresión con mando |
| F8-10 | Funda y vinilo 3D inspeccionables en todas las interfaces; arte de portada, reverso y vinilo; arte de CD solo para portada y reverso; diseño generado con los colores de la portada; un vinilo por álbum | Regresión de la inspección |
| F8-11 | Librero: mueble de vinilos con dos compartimentos, materiales personalizables y tornamesa; animación de extraer el vinilo y colocarlo; giro, brazo y controles flotantes; inspeccionar otros álbumes durante la reproducción | Regresión con mando |
| F8-12 | XMB: dos categorías de música, reproductor de estilo PS3 y visualizadores (ondas, espectro, túnel, partículas, geometría, espacio) con cambio manual o automático, reactivos al audio | Regresión con mando |
| F8-13 | YouTube: importar listas, embed oculto y descargas por álbum o pista | Bloqueado: ver [TECHNICAL_PENDING.md](TECHNICAL_PENDING.md) |

## Estado

- **Núcleo (commit 90d667c, esquema 29):** `MusicStore`, `MusicQueue` y el motor LibVLC (`ProjectLauncher.Media.Windows`), cubiertos por `MusicTests`.
- **Sección Música y reproductor global (commit 65f16b0):** F8-01 a F8-10 implementados y verificados con `Test.ps1` (sin ventana).
- **En desarrollo:** F8-11 (Librero) y F8-12 (XMB).
