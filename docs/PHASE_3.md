# Fase 3

Lanzamiento de juegos EXE, tiendas, emuladores y enlaces cloud, seguimiento de sesiones, estados, suspensión del renderizado y retorno. Requisitos de origen: [LIBRARY.md](LIBRARY.md), sección Emuladores y lanzamiento.

| ID | Criterio | Evidencia prevista |
| --- | --- | --- |
| F3-01 | Lanzar EXE y accesos directos LNK desde la ficha del juego | Plan de lanzamiento con carpeta de trabajo, proceso real iniciado, archivo ausente rechazado y mensaje básico con registro técnico |
| F3-02 | Abrir enlaces cloud en el navegador predeterminado | Solo HTTP/HTTPS guardados en la biblioteca, sin credenciales en la URL |
| F3-03 | Lanzar juegos instalados de Steam y Epic e instalar o abrir la tienda si no lo están | URI de cada cliente, comprobación con una instalación real y caso no instalado |
| F3-04 | Configurar emuladores instalados con varios por plataforma y uno predeterminado | Alta manual con ruta y plantilla de argumentos, persistencia, respaldo y rechazo de rutas inválidas |
| F3-05 | Lanzar ROM e imágenes con el emulador elegido y argumentos por juego | Argumentos resueltos sin interpretación de shell, emulador ausente y juego sin emulador |
| F3-06 | Registrar sesiones solo con la duración realmente observada | Proceso directo, procesos de la carpeta de instalación, cierre del launcher durante el juego y lanzamiento sin observación |
| F3-07 | Suspender el renderizado durante el juego y volver al mismo juego seleccionado | Estado de renderizado, recuperación del foco y retorno a la selección desde Cuadrícula, Librero y XMB |
| F3-08 | Lanzar directamente desde Cuadrícula, Librero y XMB | Recorrido con mando simulado en las tres interfaces |
| F3-09 | Mostrar tiempo jugado, última sesión, historial y estadísticas por plataforma | Totales por perfil, sesiones sin duración separadas y conservación en respaldos |
| F3-10 | Logros y progreso de RetroAchievements cuando el emulador sea compatible | Bloqueado: requiere cuenta y clave de API del usuario |

## Estado

- F3-01, F3-02 y F3-06: verificados con pruebas automáticas y regresión de mando.
- F3-03 y F3-07: el usuario confirmó el 2026-12-06 que lanzar juegos reales de Steam y Epic, la suspensión durante la partida y el retorno funcionan correctamente. El URI de instalación de Epic sigue sin prueba con un juego no instalado.
- F3-08: verificado con la regresión de mando en las tres interfaces.
- F3-04 y F3-05: verificados con pruebas automáticas, una ejecución real con una ROM en una ruta con espacios y símbolos, y la regresión de mando. Falta probarlos con un emulador real del usuario.
- F3-09: verificado con pruebas automáticas y regresión de mando.
- F3-10: bloqueado por credenciales de RetroAchievements.
- La fase 3 queda implementada. Quedan abiertos F3-10 (bloqueado), la prueba con un emulador real del usuario y la instalación de un juego de Epic no instalado.

## Decisiones de diseño

- Los emuladores se añaden manualmente con un .exe de Windows, una plantilla de argumentos y sus plataformas. Cada plataforma tiene exactamente un predeterminado mientras haya emuladores para ella; al eliminar el predeterminado se promueve otro. Cada juego puede elegir otro emulador y guardar argumentos propios para cada emulador. La plantilla admite `{rom}`, `{romdir}` y `{romname}` y se divide en argumentos independientes, sin intérprete de comandos, de modo que la ruta del juego nunca se interpreta. El directorio de trabajo es la carpeta del emulador. La configuración interna (BIOS, gráficos, partidas guardadas) se hace en el propio emulador, como establecen los requisitos.

- La duración se calcula desde la primera vez que se observa el juego en ejecución hasta la última. Si el launcher se cierra durante la partida, se conserva lo observado hasta ese momento. Un lanzamiento sin proceso observable se registra sin duración. Requisito: no inventar duración.
- Un juego en ejecución se identifica por el proceso iniciado o, en tiendas y ejecutables con lanzador intermedio, por procesos cuya imagen está dentro de la carpeta de instalación. No se observan carpetas raíz ni carpetas del sistema.
- Steam usa `steam://rungameid/<AppID>` y `steam://install/<AppID>`. Epic usa el URI del cliente con el espacio de nombres, el ID de catálogo y el nombre de la aplicación guardados al importar.
- Decisión del usuario: Confirmar lanza el juego en las tres interfaces. La ficha se abre con el botón **Ficha** de la barra superior y, en Cuadrícula, también desde Opciones.
