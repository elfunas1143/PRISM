# Registro de cambios de PRISM

Cada cambio que se hace entre versiones se anota aquí, en «Sin publicar», en el mismo commit que lo introduce. Al publicar una versión, esa sección se revisa con el usuario y pasa a ser la de la nueva versión (ver AGENTS.md, «Registro de cambios»).

## Sin publicar

### Inspección 3D
- La inspección de vinilos vuelve a funcionar: ocupaba solo un recuadro en el centro de la pantalla y ahora se ve a pantalla completa.
- Los vinilos se inspeccionan igual que los juegos: fondo difuminado, luz de estudio, suelo con reflejo, panel de información plegable y los mismos botones. Al sacar el disco de la funda, el disco va al centro y la funda sale por un lado.
- El botón de vistas dice en qué vista estás (portada, reverso, lomo, interior; en los vinilos, disco). Las vistas se cambian ahora con el botón de inspeccionar (X en el mando, V en el teclado).
- Los hombros (LB / RB; Q / E en el teclado) y los nuevos botones «Anterior» y «Siguiente» pasan al juego o al álbum de al lado sin cerrar la inspección.
- Con el ratón, el objeto sigue girando un poco al soltarlo, la rueda acerca hacia donde está el cursor y un doble clic vuelve a la portada.
- El panel de información de un juego muestra tu tiempo jugado, tu última partida y cuántas partidas llevas.
- En el mueble de vinilos del Librero, «Poner en la tornamesa» cierra la inspección y pone el disco a sonar en la tornamesa.
- La palanca izquierda del mando ya no gira la caja: abajo baja a los botones de debajo y arriba vuelve a la caja. La caja se sigue girando con la cruceta y la palanca derecha.

### Juegos de PC
- Los juegos de PC se muestran por defecto en caja de DVD. Si tenías puesto el folleto digital como opción general, pasa a DVD; si habías elegido la Big Box, se queda.
- En Ajustes › Recursos gráficos › Juegos de PC puedes elegir entre caja de DVD, Big Box de PC o folleto digital.
- En el administrador de imágenes, el antiguo interruptor «Caja 3D» es ahora un selector con las tres opciones para cada juego.

### Administrador de imágenes
- Al buscar imágenes de juegos o de álbumes, las que ya ves no se mueven cuando cargan más: las nuevas se añaden siempre debajo y la imagen en la que estabas sigue en su sitio.
- Las pestañas (portada, contraportada, disco…; en los álbumes, portada, contraportada y arte del vinilo) se cambian también con Q y E en el teclado, además de LB y RB en el mando. Mientras escribes en el buscador, Q y E escriben con normalidad.
- Las pestañas de un juego se agrupan en Caja, Soportes, Pantalla y Más. LB y RB (Q y E) recorren las pestañas y LT y RT (A y D en el teclado) cambian de grupo. A los lados se ven esos botones y la posición, por ejemplo «2 / 14».
- Ya no hay pestaña de capturas de pantalla.
- Un nuevo selector de interfaz (empieza en «Todas las interfaces») muestra solo las categorías que usa la Cuadrícula, el Librero o la XMB. La interfaz en la que estás dice «(En uso)». La Cuadrícula y la XMB incluyen además las partes de la caja 3D (portada, contraportada, lomo, disco…) mientras tengas activadas sus cajas 3D.
- Cada pestaña lleva un punto que dice si ya tiene imagen; en los álbumes dice además si la eligió la búsqueda automática o tú.
- Abajo se ven los botones disponibles: pestaña, grupo, filtros, ver y cerrar.
- Con el mando, Izquierda en la primera pestaña y Derecha en la última dejan el foco en la fila de pestañas en vez de saltar a «Desde un archivo…».
- Al moverte por los resultados, la versión seleccionada aparece a la izquierda, junto a la que está en uso, con su tamaño y su proveedor.
- «Desde un archivo…» sustituye al campo de ruta y a «Usar este archivo»: abre el explorador y pasa directo a la comparación. «Quitar» y «Editar, dividir…» quedan en una fila más discreta.
- Región, tipo, año, edición y resolución están en «Filtros», que dice cuántos hay activos. Fuera quedan el buscador y «Buscar en».
- Cada proveedor es un chip con las imágenes que encontró o el problema que tuvo (por ejemplo, «necesita clave»). Al pulsar uno ves solo sus imágenes.
- Las tarjetas muestran el tamaño real en vez de «Baja resolución»; solo las HD llevan etiqueta.
- La cuadrícula de resultados ocupa todo el ancho, y las tarjetas cuya imagen aún no ha llegado parpadean suavemente.
- En los álbumes, el título de la sección dice la parte (Portada, Contraportada, Arte del vinilo) en vez del nombre del álbum, y los filtros ya no se salen de la pantalla.
- Los textos de ayuda que aparecen al pasar el ratón tienen fondo y ya no se encima el texto.

### Cajas
- Las portadas de SteamGridDB de 600 × 900 ya no se recortan en la caja de DVD: la caja se estrecha un poco para que la portada quepa entera.

### Arte del vinilo
- La pestaña «Arte del vinilo» busca fotos del disco en muchas más fuentes:
  - Más ediciones de Discogs (antes solo tres).
  - Todas las fotos de MusicBrainz y Cover Art Archive, no solo las marcadas como disco.
- Ya no hace falta que la foto muestre el disco solo: PRISM encuentra el vinilo en fotos de producto o promocionales, aunque esté junto a la funda, sobre una mesa o inclinado. Lo recorta, lo endereza y le quita el fondo.
- Si una foto tiene varios discos, cada uno aparece por separado.
- Los CD, DVD, Blu-ray y las etiquetas sueltas ya no aparecen como vinilos.
- Cada disco muestra su confianza, el proveedor, la edición y la resolución. Puedes compararlo con la foto original, abrir la página de donde viene o volver a procesarlo antes de usarlo.
- Los resultados aparecen conforme se encuentran y la búsqueda se puede cancelar. «Búsqueda ampliada» y «Búsqueda profunda» buscan en más ediciones.
- «Completar el álbum» solo pone un disco cuando está muy seguro de que es un vinilo del álbum, y nunca cambia uno que hayas elegido tú.
- Bing Imágenes empieza desactivado en la búsqueda de vinilos: lee la página de resultados de Bing, algo que sus condiciones no permiten. Puedes activarlo en Ajustes › Proveedores de imágenes › Vinilo; en el resto de imágenes no cambia nada.

### Ajustes
- «Proveedores de imágenes» se abre ahora a pantalla completa, con el mismo diseño que Ajustes. Los proveedores están separados en dos:
  - **Juegos:** un solo orden para todas las imágenes de los juegos, y la base de LaunchBox.
  - **Álbumes:** Portada, Contraportada y Vinilo, cada una con su propio orden. En Vinilo están también las opciones de la búsqueda del disco: el nivel con el que empieza, si se amplía sola y si muestra los discos de formato incierto.
- Confirmar activa o desactiva un proveedor y las flechas lo suben o bajan; en Vinilo también se puede arrastrar. Cada orden se puede restablecer.
- La tarjeta de la derecha muestra qué ofrece el proveedor y su estado, el botón «Comprobar la conexión» y tu clave.
- Los cambios se guardan al momento, como en el resto de Ajustes; ya no hay botón «Guardar». Atrás vuelve a Ajustes.
- Fanart.tv deja de ser un proveedor de portadas de álbumes. Si habías guardado su clave, sigue cifrada en tu equipo pero ya no se usa.
- Se quita la lista de servicios que no se pudieron integrar.

### Música
- Las portadas de los álbumes en el mueble de vinilos del Librero y en la inspección de vinilos se ven nítidas: antes se mostraba una copia reducida y pixelada.

### Mando
- Se quitan los botones «Teclado en pantalla» de todo el programa. Con el mando, sitúate sobre cualquier cuadro de texto y pulsa Confirmar para abrir el teclado.
- Al mantener la palanca izquierda, la selección avanza a un ritmo fijo en lugar de acelerarse, para que sea fácil pararse en el juego que buscas. La cruceta sigue acelerando como antes.

## 1.0.0 — 2026-12-17

- Primera versión publicada con el nombre PRISM: pantalla de arranque, icono nuevo y actualizaciones automáticas firmadas.
