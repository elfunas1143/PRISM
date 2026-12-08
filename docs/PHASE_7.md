# Fase 7

XMB. Requisitos de origen: [INTERFACE_XMB.md](INTERFACE_XMB.md), [MODELS_3D.md](MODELS_3D.md) y las decisiones del 2026-12-07 en [DECISIONS.md](DECISIONS.md) (lanzamiento directo e inspección en las tres interfaces; colecciones compartidas con el Librero).

| ID | Criterio | Evidencia prevista |
| --- | --- | --- |
| F7-01 | Navegar circularmente por categorías y juegos (adelantado en F1-13) | Ambos ejes y la ficha con el mando |
| F7-02 | Presentación tras tres segundos, cancelada al cambiar (adelantado en F1-13) | Reinicio del temporizador, fondo local y vuelta a la ficha |
| F7-03 | Fila horizontal de iconos de consola o colección con el nombre debajo | Regresión: icono y nombre en cada categoría; icono propio de colección |
| F7-04 | Colecciones manuales y automáticas como categorías, compartidas con el Librero; crear, editar y eliminar desde la XMB | Pruebas del núcleo; regresión con mando |
| F7-05 | Tras exactamente 3 s: fondo del juego, música opcional (silencio si no hay), entrada animada de la caja o el folleto 3D y rotación lenta hasta la inspección; cambiar de selección lo cancela todo | Regresión: espera real de 3 s, modelo que entra y gira, música, cancelación al moverse |
| F7-06 | Representación global con excepciones por juego | Pruebas del núcleo; regresión de los diálogos global y por juego |
| F7-07 | Ondas animadas al estilo PS3; personalización solo de colores y fondo, sin widgets ni decoraciones | Pruebas de validación; regresión del diálogo de apariencia |
| F7-08 | Lanzamiento directo desde la lista o desde la inspección | Regresión de Confirmar y de la inspección compartida |
| F7-09 | Reducir movimiento afecta a las animaciones sin impedir la navegación | Regresión con movimiento reducido |
| F7-10 | Categorías de música con visualizadores de estilo años 2000 y vídeos integrados o a pantalla completa | Depende de la biblioteca musical (fase 8) y de los vídeos (fase 9); se integran en la XMB en esas fases |

## Estado

- F7-01 y F7-02: verificados en F1-13.
- **Núcleo (esquema 28), cubierto por `XmbTests`:**
  - `XmbStore` guarda por perfil los colores de las ondas y del fondo, una imagen de fondo gestionada en `grid-media`, la representación global y la música opcional.
  - Las excepciones por juego van en `xmb_game_representations`.
  - `Categories` reutiliza las filas del Librero (plataformas y luego colecciones) con los juegos por título, sin depender del orden manual del Librero.
  - `ResourceStore.ReadMusic` lee la música del juego completa, hasta 64 MB.
  - La copia de seguridad incluye las tablas nuevas y Restablecer las vacía.
- **Interfaz (2026-12-07), verificada con `Test.ps1 -Desktop`:**
  - F7-03: cada categoría muestra un icono procedural blanco con su nombre debajo. Hay iconos de disco, cartucho, portátil y ordenador según la familia de la consola, una estrella para las colecciones manuales y un embudo para las automáticas.
  - F7-04: las colecciones del Librero aparecen como categorías tras las plataformas. Opciones permite añadir el juego a una colección, quitarlo, y crear, editar o eliminar colecciones, con los mismos diálogos que el Librero.
  - F7-05: a los tres segundos aparece el fondo del juego, suena su música en bucle con fundido (OGG, MP3 o WAV) y el modelo de la inspección entra desde la derecha girando hacia el espectador. Después gira despacio hasta que se inspecciona con X/F4, con un clic sobre él o desde Opciones. Cualquier cambio de juego o de categoría detiene la música, retira el modelo y reinicia la espera.
  - F7-06: la representación global puede ser la caja o el formato físico asignado, el folleto digital o solo el fondo y la música. Cada juego puede seguirla o tener su propia excepción.
  - F7-07: el sombreador de ondas tiene dos cintas y un brillo sobre un degradado del color de fondo. Se pueden cambiar el color de las ondas, el del fondo y una imagen de fondo propia, y restablecerlos. Con alto contraste, el fondo es negro.
  - F7-08: Confirmar juega directamente desde la lista. La inspección compartida permite sacar el disco o el cartucho y jugar.
  - F7-09: con movimiento reducido, las ondas quedan quietas y el modelo aparece colocado y sin girar. La navegación no cambia.
  - Ventanas compactas: se muestran tres juegos en lugar de cinco y se oculta la pista de controles, que ya explica el tutorial.
- **Regresión de mando** (sin ventana y en escritorio), `CheckXmbPresentation`:
  - Iconos y nombres de las categorías; espera real de 3 s; entrada y giro del modelo; música.
  - Colección manual y automática; cancelación al cambiar.
  - Excepción «solo fondo y música», folleto y vuelta a la opción global.
  - Opción global sin modelo ni música.
  - Apariencia: rechazo de una imagen inexistente, color de ondas y fondo, restablecer y retirada de la imagen sin uso.
  - Inspección con clic (en escritorio) o desde Opciones.
  - Colección creada y eliminada desde la XMB.
  - Movimiento reducido.
- F7-10:
  - La parte de música quedó cerrada en la fase 8 ([PHASE_8.md](PHASE_8.md), F8-12): categorías, reproductor y visualizadores.
  - La parte de vídeo quedó cerrada en la fase 9 ([PHASE_9.md](PHASE_9.md), F9-08): categoría Vídeos, vídeo integrado o a pantalla completa, verificado también con YouTube real.
