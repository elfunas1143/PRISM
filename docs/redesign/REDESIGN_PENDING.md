# Pendientes del rediseño

Problemas, bloqueos, dependencias y decisiones pendientes de la etapa de rediseño. Los pendientes de las fases originales siguen en [TECHNICAL_PENDING.md](../TECHNICAL_PENDING.md); aquí solo se repiten los que afectan al rediseño.

## Decisiones que necesitan al usuario

| ID | Decisión | Contexto | Bloquea |
| --- | --- | --- | --- |
| P-R0-01 | Especificaciones detalladas y autorización de R1 | La etapa avanza fase a fase con especificaciones del usuario | R1 |
| P-R0-02 | Dónde viven los datos reales | El portable que usa el usuario está en `build/portable-90c015fc` y sus datos en `build/portable-90c015fc/data`. `build/` es una carpeta de compilación de 21 GB fuera de Git. Opciones: mover ese portable a otra carpeta, o instalar con el instalador (datos en `%LOCALAPPDATA%\Programs\Project Launcher\data`). Hasta decidirlo, no se limpia `build/`. | Limpieza de `build/` |
| P-R0-03 | Contenido comunitario y monitorización de rendimiento | Suspendidos (D-R0-01, D-R0-02). Reactivarlos requiere una decisión expresa. | — |

## Problemas abiertos

| ID | Problema | Evidencia | Estado |
| --- | --- | --- | --- |
| P-R0-04 | Al cerrar la cola de música («MusicQueue») y la inspección de vinilo («VinylView») el foco intenta volver a un contenedor no enfocable y Godot avisa «This control can't grab focus». Con mando, el foco no vuelve al botón que abrió la ventana. | Preexistente (fase 8): aparece igual en `pre-redesign-r0`. `ShowMusicQueue(row)` en `ProfilesScreen.Music.cs` y `Close` en `ProfilesScreen.Vinyl.cs`. No hace fallar las pruebas si `Test.ps1` se ejecuta sin redirigir su salida dentro de PowerShell (ver R0.md, «Lección»). | Abierto; corregir en R2 (ventanas flotantes) o R8/R9 |
| P-R0-05 | Godot termina con 0xC0000409 en `amdxx64.dll` al cerrar, después de pasar las pruebas | Preexistente desde el 2026-12-07 (TECHNICAL_PENDING). `Test.ps1` y `Package.ps1` lo advierten. | Abierto, externo (controlador AMD) |
| P-R0-06 | Restauración de respaldo intermitente en el portable | Un fallo con `SqliteException` en la fase 11, no reproducido | Abierto; revisar en R14 |

## Dependencias externas que siguen bloqueadas

- Credenciales o claves (no se piden hasta que el usuario lo indique): RetroAchievements, IGDB, ScreenScraper, TheGamesDB, RAWG, MobyGames, SteamGridDB, catálogos poseídos de Steam y Epic.
- Instalaciones de prueba de GOG, Xbox, Ubisoft, EA, Battle.net, Amazon e itch.io.
- Publicación: licencia, firma, canal de actualizaciones, revisión legal de YouTube y de los plugins GPL de LibVLC.

## Validaciones que siguen pendientes

- Revisión visual del usuario: XMB, TV, vinilos y tornamesa, visualizadores (el rediseño las sustituirá en R6, R9, R10 y R11).
- Windows 10 y Windows 10 1809 (PDF), otras GPU y gráficos integrados, unidad exFAT, volumen por aplicación en Windows estable, Narrador o NVDA con una persona, pregunta interactiva al desinstalar.
- Emuladores reales instalados; instalación de un juego no instalado (URI de Epic).
- Interfaz de bandas sonoras pulsada contra YouTube real.

## Trabajo técnico programado para fases posteriores

Detalle en [REDESIGN_AUDIT.md](REDESIGN_AUDIT.md), «Refactorización necesaria y su programación», y en [REDESIGN_ROADMAP.md](REDESIGN_ROADMAP.md).

- R1: raíz a pantalla completa, navegación común sin barra superior, base de temas.
- R2: componentes universales (ventana flotante, confirmación, lista, teclado).
- R3, R5, R6: extracción de cada interfaz a su propio nodo o clase.
- R13: buscador global.
- R16: notificaciones y sonidos por interfaz.
- R17: carátulas asíncronas del Librero, apertura con 5000 juegos, cambio de página de la Cuadrícula.
- Unificar «GridWidgetAdd» y «ShelfDecorationAdd» cuando se rediseñen R3 y R5.
