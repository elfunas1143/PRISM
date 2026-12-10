# XMB
Inspiración PS3. Fila horizontal de iconos de consola o colección, nombre debajo; lista vertical de juegos de categoría seleccionada. Imagen principal logo o tarjeta; nombre al seleccionar. Navegación circular. Tras permanecer exactamente 3 segundos en juego: fondo estático del juego, música opcional (silencio si no hay), entrada animada predeterminada de caja o folleto 3D inspeccionable, rotación automática lenta hasta inspección. Cambiar selección cancela presentación anterior y reinicia temporizador. Representación global con excepciones por juego. Ondas animadas predeterminadas estilo PS3; personalización solo colores y fondo, sin widgets/decoraciones. Lanzamiento directo desde lista o inspección. Colecciones manuales y automáticas. Música con categorías separadas y visualizadores estilo años 2000; videos integrados o fullscreen. Reducción de movimiento debe afectar animaciones sin impedir navegación.

| ID | Criterio del incremento dependiente de F1-13 | Evidencia prevista |
| --- | --- | --- |
| F7-01 | Navegar circularmente por plataformas y juegos de la biblioteca | Probar ambos ejes y abrir la ficha del juego con el mando |
| F7-02 | Actualizar la presentación de un juego tras tres segundos y cancelar al cambiar | Comprobar el reinicio del temporizador, el fondo de origen local y la vuelta a la ficha |

La vista abre plataformas y juegos reales de la biblioteca. Confirmar inicia el juego directamente y el botón Ficha de la barra abre su ficha. Se muestra el logo o la tarjeta local al seleccionar y el fondo local después de tres segundos. Moverse limpia el fondo y reinicia el temporizador. El fondo base tiene ondas propias, estáticas al reducir movimiento, y un fondo negro con alto contraste. La vista previa reutiliza la navegación y usa juegos de demostración solo si la biblioteca está vacía.

Arriba desde el primer juego enfoca Interfaces con la cruceta, el stick o el teclado. Izquierda y derecha recorren Interfaces, Biblioteca y Menú con un contorno de foco visible. Abajo devuelve el foco al juego seleccionado. Arriba desde la barra lleva al último juego de la plataforma, y abajo desde el último vuelve al primero. El botón superior y F3 siguen como atajos. Si el botón superior se usa para confirmar o volver, el atajo del mando es L3.

La fase 7 ([PHASE_7.md](PHASE_7.md)) completó el resto:

- Iconos por familia de consola y por tipo de colección.
- Colecciones manuales y automáticas compartidas con el Librero.
- Presentación a los tres segundos con fondo, música y la caja o el folleto 3D que entra y gira hasta la inspección.
- Representación global con excepciones por juego.
- Personalización de colores y fondo.
- Movimiento reducido.

Las categorías de música llegaron con la fase 8. La fase 9 ([PHASE_9.md](PHASE_9.md)) añade la categoría Vídeos: los vídeos de cada juego, con su miniatura, que se reproducen integrados en la zona de presentación o a pantalla completa. Opciones › Vídeos… reproduce los de un juego desde su categoría.

## Rediseño R6 (2026-12-09)

[R6](redesign/R6.md) rehace la XMB para que se parezca a la de PS3:

- **Barra y columna:** la selección queda fija y los elementos se deslizan.
- **Logotipos:** los originales de las plataformas, mostrados en blanco.
- **Ondas:** de seda, con el color del mes.
- **Tipografía:** M PLUS 1p.
- **Pantalla:** reloj arriba a la derecha, menú lateral con Triángulo e icono de descarga en los juegos no instalados.
- **Presentación:** a los tres segundos, con el logotipo, la caja girando y los datos del juego.
- **Sonidos:** los originales que importe el usuario o, sin ellos, sonidos propios.
- **Lanzamiento:** con animación.

Licencias de los recursos de terceros: [redesign/LICENSING.md](redesign/LICENSING.md).

