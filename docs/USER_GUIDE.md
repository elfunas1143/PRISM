# Guía de usuario de Project Launcher

Project Launcher es un launcher de videojuegos y multimedia para Windows 10 (1809 o posterior) y Windows 11. Se maneja con mando, teclado y ratón, y tiene doce interfaces que comparten la misma biblioteca: **Cuadrícula**, **Librero**, **XMB**, **Panel X**, **Canales**, **Espiral**, **Espectro**, **Torres**, **Cubo**, **Plaza**, **Nave** y **Burbujas**. Está en español e inglés. *English version: [USER_GUIDE.en.md](USER_GUIDE.en.md) (`USER_GUIDE.md` junto al ejecutable).*

## 1. Instalación

- **Instalador** (`ProjectLauncher-Setup-<versión>.exe`): instala para tu usuario, sin permisos de administrador, en `%LOCALAPPDATA%\Programs\Project Launcher`.
  - Crea el acceso del menú Inicio. Si lo eliges, crea también uno en el escritorio y otro que arranca en modo consola.
  - Para actualizar, ejecuta el instalador nuevo: tus datos se conservan.
  - Se desinstala desde *Configuración › Aplicaciones*. Al desinstalar te pregunta si quieres borrar también tus datos; por defecto se conservan.
- **Versión portable:** descomprime la carpeta donde quieras y abre `ProjectLauncher.exe`.
- **Datos:**
  - **Instalador:** desde el rediseño (R2), los datos se guardan en `%LOCALAPPDATA%\Project Launcher\data` y los respaldos en `%LOCALAPPDATA%\Project Launcher\backups`. Así no dependen de la carpeta de instalación y se conservan al actualizar.
  - **Instalación anterior con los datos junto al programa:** se copian allí una sola vez, sin borrar el original.
  - **Versión portable:** guarda los datos en la carpeta `data`, junto al ejecutable, y los respaldos en `backups`.

## 2. Primer inicio

**Arranques siguientes:** el asistente solo aparece la primera vez. Después, el launcher muestra siempre el **selector de perfiles** (también con un solo perfil): cada perfil es un avatar redondo; elige el tuyo (o «Nuevo perfil», que solo pide sus propios datos) y entrarás en tu interfaz de inicio. Para repetir el asistente: **Menú universal › Usuario y configuración › Sistema › Repetir asistente**.

1. El asistente va paso a paso, con una barra de progreso (Atrás vuelve al paso anterior):
   - **Perfil:** el idioma, el nombre y el avatar (uno de los doce incluidos, uno de los **avatares de personajes**, la inicial del nombre o una imagen tuya, que se recorta al centro). «Avatares de personajes» abre una pantalla con una fila por categoría (PlayStation, Xbox, Nintendo, Persona, Hololive, Marvel…): arriba y abajo cambian de categoría, izquierda y derecha recorren la fila, Confirmar lo elige y vuelve, y Atrás vuelve sin cambiarlo. Las imágenes vienen con el launcher y funcionan sin conexión. Aquí también puedes **restaurar un respaldo**.
   - **Interfaces:** una tarjeta por interfaz con su vista previa real; activa las que usarás y elige con cuál arrancar.
   - **Apariencia y contenido:** tamaño del texto, contraste y movimiento, y los tipos de recursos que quieres (carátulas, lomos, manuales, música…) y cuándo descargarlos.
   - **Listo:** el resumen y «Guardar perfil».
   El avatar se cambia después en **Ajustes › Usuarios y perfiles › Ajustes del perfil**.

**Tutoriales:** la primera vez que abres cada interfaz aparece su tutorial sobre la propia interfaz: tras una bienvenida, se oscurece todo menos lo que tienes seleccionado y la explicación sale a su lado. Te pide hacer cada cosa (moverte, inspeccionar, abrir las opciones, buscar y abrir el menú universal), te muestra el botón o la tecla del dispositivo que usas y espera a que lo hagas. Al final repasa los botones y permite repetirlo. Atrás lo omite. Se repite en **Ajustes › Interfaces › Tutorial de …**.

2. Añade tus juegos en **Biblioteca de juegos**: archivos y accesos directos, carpetas de ROM, enlaces, y los juegos instalados de **Steam** y **Epic Games**. Al importar ROM eliges la consola de una lista y el launcher ya sabe qué archivos buscar; **Otra plataforma…** permite escribir cualquier otra.
   - Al iniciar, los juegos locales cuyo archivo haya desaparecido salen de la biblioteca junto con sus imágenes propias. Las partidas y el tiempo jugado siguen en **Estadísticas**. Steam y Epic conservan sus fichas y abren la instalación en su tienda cuando lanzas un juego ausente.
   - **Ocultar juego** se puede revertir desde **Menú › Biblioteca de juegos › Ver juegos ocultos**. Al eliminar un juego puedes excluirlo de futuras detecciones e importaciones. Desde **Lista de exclusión** puedes quitar esa exclusión.
3. Para jugar ROM, añade tus emuladores ya instalados en **Menú universal › Usuario y configuración › Emuladores**.
   - Elige un **perfil** (DuckStation, PCSX2, Dolphin…) y luego su ejecutable: el nombre, los argumentos y las consolas se rellenan solos.
   - `{rom}` en los argumentos es la ruta del juego.
   - Cada plataforma puede tener varios emuladores y uno predeterminado.
   - Cada juego puede usar otro emulador o argumentos propios.

Cada perfil tiene su configuración, su tiempo de juego, sus favoritos y su música. Al cambiar de perfil cambia todo eso.

## 3. Controles

| Acción | Mando (Xbox) | Teclado |
| --- | --- | --- |
| Moverse | Cruceta o stick izquierdo | Flechas |
| Confirmar / jugar | A | Enter |
| Volver | B | Esc (en el nivel principal de una interfaz no hace nada) |
| Inspeccionar | X | I |
| Opciones del juego | Y | O |
| Buscar | Vista (View) | Ctrl+F |
| Menú universal | Menú (Start); también el botón Xbox / PS / Home | Tab |
| Ajustes (alternativo) | Paleta 1 | F1 |
| Menú universal en Cambiar de interfaz (alternativo) | Paleta 2 | F2 |
| Panel de música | R3 | F5 |
| Ir al botón principal, donde se marcan varias cosas (Añadir, Importar…) | Menú (Start) | Ctrl+Enter |

- **Indicaciones:** en la esquina inferior derecha de cada interfaz se muestran los controles disponibles, con los símbolos de tu mando (Xbox, PlayStation, Nintendo o genérico) y tus asignaciones. Puedes pulsarlas con el ratón.
- **Sin barra superior:** desde el rediseño (R1) las interfaces ocupan toda la ventana. La biblioteca, la búsqueda, la música, las opciones de la interfaz y el cambio de interfaz están en el **menú universal**.

- **Las paletas son opcionales:** todo lo que abren F1 y F2 también está en el menú universal.
- **Personalizar:** **Menú universal › Usuario y configuración › Controles** permite:
  - elegir la convención occidental u oriental (confirmar con A o con B) o una propia;
  - elegir los símbolos (Xbox, PlayStation o Nintendo) y si navegar con la cruceta, el stick o ambos;
  - **reasignar cada atajo** a otro botón y otra tecla: pulsa el botón del atajo y después el botón o la tecla nuevos; Esc cancela.
- **Conflictos:** si dos atajos comparten botón o tecla, o usas uno reservado (Confirmar, Volver, cruceta, hombros, flechas, Enter…), el programa lo avisa y no guarda hasta que lo resuelvas. **Restablecer atajos** vuelve a la asignación automática.
- **Mando y ratón:** si mueves el ratón, aparece el cursor; si vuelves al mando, se oculta.
- **Avisos:** al conectar o desconectar un mando aparece un aviso breve.
- **Mientras juegas:** cuando otra ventana tiene el foco (el juego que abriste, por ejemplo), el programa no responde al mando; vuelve a hacerlo al regresar a él.

## 4. Las cuatro interfaces

En las cuatro interfaces, **Confirmar** inicia el juego seleccionado, **Opciones del juego** (Y / O) abre su ficha, recursos y ajustes, **Inspeccionar** (X / I) muestra su caja en 3D y **Buscar** (View / Ctrl+F) abre el buscador sobre la interfaz: juegos, música y aplicaciones con sus imágenes. Con mando, el campo queda seleccionado y Confirmar (o el botón Teclado) abre el teclado en pantalla. En la Cuadrícula, LB y RB cambian entre Todo, Videojuegos, Música y Aplicaciones, y antes de escribir se ven tus últimas búsquedas y los juegos jugados hace poco. Elegir un juego vuelve a la interfaz con ese juego seleccionado; Atrás la deja como estaba.

### Cuadrícula

- **Navegar:** iconos cuadrados con la selección resaltada por un contorno luminoso. Mantén una dirección para avanzar rápido. Arriba se muestra la presentación del juego seleccionado (imagen, logotipo y datos) o, en la cuadrícula completa, su nombre en una píldora.
- **Menú › Editar interfaz.** El panel se abre en la esquina superior derecha de la Cuadrícula. Cambia de categoría con **Q** y **E** o con **LB** y **RB** en el mando. Usa ◀ ▶ para cambiar los valores. Cada cambio se ve al momento. **Guardar** lo conserva y **Descartar** restaura los valores anteriores. Si pulsas Atrás con cambios, te pregunta qué hacer.
  - **Distribución:** presentación arriba o cuadrícula completa (con vista previa); altura de la presentación (solo con presentación); tamaño de los iconos (XS, S, M, L, XL); desplazamiento horizontal, vertical o por páginas.
  - **Fondo:** Tema (elige una muestra), Degradado (dos colores) o Color sólido (uno). Los colores se eligen en una ventana con código HEX, selector y colores sugeridos. **Usar imagen como fondo:** ninguna, una imagen tuya (Explorar…) o la del juego seleccionado; la imagen se tiñe con los colores del fondo. **Trama de puntos:** puntitos suaves sobre el color (no se ven con imagen).
  - **Iconos:** formato Automático (el icono del juego; si tiene transparencia, se ve el fondo de la Cuadrícula), Imagen completa o Logotipo (el logotipo sobre una captura del juego); indicadores y sonidos de navegación.
  - **Carpetas y colecciones:** cómo se abren todas las carpetas (dentro de la cuadrícula, en una ventana o a pantalla completa), Nueva carpeta y Colección.
  - **Estilos:** cuatro estilos listos (Nube, Noche, Neón y Papel) y los que guardes con un nombre; una colección puede tener el suyo. El panel, el editor de widgets y el menú lateral toman los colores que uses.
  - **Diseño y widgets:** Editar diseño, Añadir widget y Restablecer diseño.
- **Icono de un juego:** Opciones del juego › Ajustes del videojuego › Icono en la Cuadrícula elige su formato, y «Fondo del icono» su fondo.
- **Modo edición.** Pulsa **F4** sobre la Cuadrícula, mantén pulsado Start (Tab en el teclado) o elige Editar diseño. Una pulsación corta de Start o Tab abre el menú.
  - Los iconos tiemblan. Confirmar levanta un elemento; al moverlo, los demás se apartan para enseñar dónde quedará. Confirmar lo suelta; sobre una carpeta, el juego entra en ella. Con el ratón se arrastra.
  - Los huecos que dejes se conservan.
  - Opciones del juego (Y / O) abre el menú del modo edición: Añadir widget, Nueva carpeta, Nueva colección, insertar o quitar huecos, editar o quitar un widget, sacar de la carpeta, Restablecer diseño y Terminar edición.
  - Atrás suelta lo que llevas y, otra vez, termina la edición.
  - Puedes pasar de página mientras llevas un elemento. Si llevas un widget grande, el selector salta las posiciones donde no cabe entero. Al entrar o salir de edición sobre un widget, queda seleccionado.
  - El pie de la Cuadrícula muestra **F4** o el botón que debes mantener pulsado al usar el mando.
- **Carpetas:** guardan los juegos que metas; muestran miniaturas o una imagen tuya.
  - En la ventana de una carpeta, pulsa **Sacar de la carpeta** y elige un juego marcado con una cruz roja. Saldrá en la primera casilla de la Cuadrícula. Pulsa **Atrás** para terminar.
- **Colecciones:** la Cuadrícula muestra todos los juegos o una colección (las mismas del Librero y la XMB). Una colección puede tener un filtro y además cualquier juego que añadas: con **Añadir juegos**, desde Opciones del juego › Ajustes del videojuego › Añadir a una colección o, en modo edición, llevando un juego atenuado entre los de la colección. Un juego nunca se repite.
  - Pulsa **Esc** o **Atrás** en el mando para volver a **Todos los juegos** desde la colección.
- **Widgets y accesos directos:** reloj, último juego, juego aleatorio, tiempo jugado, imagen o GIF, una aplicación o música (álbum, canción o lista). El editor muestra una vista previa a la derecha y permite cambiar el tamaño; al confirmar, colocas el widget donde quieras.
  - Puedes elegir PNG, JPEG, WebP, BMP, GIF, SVG y TGA de hasta 20 MB. Si la imagen o el GIF tiene transparencia, se ve entero sobre el fondo de la Cuadrícula.
  - En un widget de música, elige en **Reproducir** si quieres un álbum, una canción o una lista. Después pulsa **Elegir…** y búscalo en su propia ventana. Entre las listas están también **Canciones favoritas** y **Descargadas**.
  - **Juego aleatorio:** pulsa Confirmar sobre el widget para que pase rápidamente por los fondos de tus juegos y se detenga en uno al azar, con confeti. Confirma otra vez para jugarlo. Si te mueves a otra casilla y vuelves, Confirmar elige de nuevo.
  - El acceso a una aplicación muestra su icono original ocupando la casilla, con una marca arriba a la derecha que lo distingue de los juegos.
  - En **Tiempo jugado**, elige un estilo con vista previa y un tamaño de 1 × 1, 2 × 1 o 2 × 2. Puedes ver la biblioteca completa o elegir un juego por nombre aunque no esté instalado. El periodo y el formato se guardan para cada widget. Pulsa Confirmar sobre el widget colocado para abrir Estadísticas.
- **Vídeos:** el botón Vídeos, o Opciones del juego › Tráilers, abre los del juego, en fila bajo su imagen, y los de otros juegos de tu biblioteca. Confirmar reproduce a pantalla completa, Opciones (Y / O) inicia el juego y **Gestionar vídeos** los añade, descarga, renombra o quita.
- **Colecciones:** en el botón de colecciones eliges Todos, Recientes, Favoritos, Pendientes o una de las tuyas. LB / RB (Q / E) pasan de una a otra.
- **Indicadores:** favorito, progreso y «no instalado» (icono atenuado con una flecha de descarga).

### Librero

- **La habitación:** los juegos se colocan en estantes, con la caja de su formato físico y sus medidas reales.
- **Navegar:**
  - arriba y abajo cambian de estante; abajo desde el último estante baja a la base del librero, para ver de cerca sus decoraciones (izquierda y derecha pasan de una a otra);
  - izquierda y derecha recorren la fila;
  - la cámara se desliza a cada selección.
- **Modo edición:** mantén pulsado Start (Tab en el teclado) o pulsa **F4**; una pulsación corta abre el menú. También se entra con Opciones del juego › Mover juego, con el juego ya levantado.
  - **Confirmar** levanta el juego; izquierda y derecha lo mueven por su propio estante y Confirmar lo suelta. Atrás con el juego levantado lo devuelve a su sitio.
  - En la base, **Confirmar** coloca la decoración elegida (mover con la cruceta, girar con los hombros, escalar con los gatillos); Atrás vuelve al modo edición.
  - **Opciones** (Y / O) abre el menú del modo edición: Editar decoraciones, Cambiar imagen, acabado y tamaño (en la base), Añadir decoración y Terminar edición. Mientras colocas una decoración, **Opciones** también abre su editor.
  - Atrás sin nada levantado termina el modo edición.
- **Zoom:** con los hombros, + y - o Ctrl + rueda.
- **Menú › Editar interfaz:** un panel a la izquierda, con aspecto de madera y latón, deja la habitación a la vista. Cambia de categoría con **Q** y **E** o con **LB** y **RB**, y usa ◀ ▶ para los valores. La cámara va a lo que editas (baja al suelo con el suelo y la alfombra, y va a la tornamesa al elegir su modelo) y cada cambio se ve al momento. **Guardar** lo conserva y **Descartar** lo deshace; Atrás con cambios pregunta qué hacer. Mover estante, decorar y las ventanas de colecciones y decoraciones vuelven al panel al terminar o al pulsar Atrás. Categorías:
  - **Estantes:** orden de los juegos (título, año, jugado recientemente o a mano), orden de los estantes, zoom, Mover estante y colecciones;
  - **Sala:** habitación prediseñada y, para el librero, las paredes, el suelo, la alfombra y el zócalo, su color, material y textura propia;
  - **Luz:** intensidad, temperatura de color, luz natural (tarde, día o noche) y sombras;
  - **Vinilos:** color, material y textura del mueble, y la tornamesa;
  - **Televisor:** modelo, relación de aspecto, mueble y efectos; el panel pasa a la derecha para que se vea el televisor;
  - **Decorar:** decorar la base, añadir stickers y widgets a la base del librero, o quitarlos. El editor de decoraciones se abre a la izquierda y muestra la decoración en la base mientras la cambias: una imagen o un GIF de un archivo, o el logotipo, la carátula o el icono de un juego; el lugar (base del librero o pared), el acabado (sticker troquelado, lámina enmarcada o sin borde) y el tamaño (pequeño, mediano o grande). Los pósteres de la pared solo pueden ir donde se ven enteros desde el televisor, el librero, los vinilos o la tornamesa con el zoom más lejano, sin quedar detrás de los muebles. Los relojes tienen modelo: despertador, reloj de cartas, pantalla (con cualquier estilo digital de la Cuadrícula) o reloj de mesa (con cualquier esfera analógica), que van encima del librero, o reloj de pared, que va en la pared. También eliges el formato de hora, los segundos y la fecha. «Último juego» puede ser una placa de latón en la base o un expositor encima del librero con la caja real del último juego (o de los tres últimos). «Tiempo jugado» puede ser una placa de latón, un contador mecánico, un marcador LED, una pantalla con cualquier estilo de la Cuadrícula o un periódico enmarcado en la pared, con el periodo, el formato y uno o todos los juegos. Desde el estante superior, pulsa arriba para ir a lo que hay encima del librero: Confirmar juega el último juego o abre las estadísticas, e Inspeccionar abre la caja. Ninguna decoración se sale de su sitio: si no cabe, se coloca en el hueco más cercano o se hace más pequeña. Al soltarla, la decoración se pega a la base. Los GIF solo se animan mientras se ven.
- **Placas:** cada estante de plataforma muestra su logotipo original, incluido con el programa. Las colecciones muestran solo su nombre.
- **Mueble de vinilos y tornamesa:** al final de los estantes está el mueble de vinilos, con las bandas sonoras arriba y los álbumes abajo. Se llega con LB / RB (Q / E), que pasan por el televisor, los juegos y los vinilos.
  - El vinilo elegido sale de su compartimento y flota delante del mueble.
  - **Confirmar** lo reproduce: la vista sube a la tornamesa, el disco se coloca en el plato y la canción se oye cuando baja la aguja. Al lado aparece la lista de canciones. Abajo vuelve al mueble. Confirmar sobre el álbum que ya suena no lo empieza de nuevo: solo sube a la tornamesa.
  - Bajo la tarjeta del álbum están la línea de tiempo, **Aleatorio**, Anterior, Reproducir/Pausar, Siguiente, **Repetir el álbum**, **Repetir la canción** y el volumen. Con teclado o mando, **derecha** desde las canciones va a esos controles: izquierda y derecha los recorren, Confirmar pulsa, arriba y abajo cambian el volumen y Atrás vuelve a las canciones.
  - **Inspeccionar** muestra la funda y el disco como la caja de un juego: gíralos libremente, cambia de vista con X (V) y pasa al vinilo de al lado con los hombros (Q / E). Confirmar saca el disco; con el disco fuera, **Poner en la tornamesa** cierra la inspección y lo pone a sonar.
  - En **Opciones del vinilo › Imágenes del vinilo** puedes buscar la portada, la contraportada y el arte impreso en el disco de vinilo. La ventana muestra los resultados a medida que responden los proveedores, primero las ediciones en vinilo, luego CD, otros formatos y digital. Cada resultado dice su formato, año, país, edición y proveedor; «revisar» marca las imágenes que el proveedor no asegura (compruébalas antes de usarlas). Filtra por proveedor, formato, país, año, edición o resolución desde **Filtros**. Las imágenes pequeñas (menos de 500 px de lado) se descartan solas. La pestaña Contraportada muestra también las portadas, al final y marcadas «portada», por si quieres usar una. Cambia entre Portada, Contraportada y Arte del vinilo con LB/RB o Q/E.
  - **Elegir automáticamente** busca la imagen de la pestaña y la aplica; **Completar el álbum** busca las tres que falten. Las imágenes que eliges tú (de los resultados o de un archivo) nunca se reemplazan solas: «Elegir automáticamente» es la forma de devolver esa imagen a la búsqueda automática.
  - Todos los álbumes se muestran como vinilo: si el álbum solo salió en CD o digital, la funda usa su portada y contraportada, y el disco conserva su diseño predeterminado. La imagen del propio CD nunca se usa.
  - En **Editar interfaz › Vinilos** eliges el material del mueble y la tornamesa: clásica de madera, DJ metálica o retro de maleta.
- **Televisor:** reproduce los vídeos del juego. Al elegir uno, la cámara se acerca al televisor, que se enciende, y vuelve al librero cuando lo cierras.
  - En **Editar interfaz › Televisor** (o con Opciones delante del televisor) eliges el modelo (CRT panorámico 16:9, CRT 4:3, CRT con mueble de madera, LCD u OLED), el mueble (color, material y textura), la relación de aspecto y los efectos: curvatura, líneas de barrido, máscara de fósforo y esquinas oscuras en los de tubo; nitidez y reflejo en los modernos.

### Panel X

- **Navegar:** el menú principal lleva a **Juegos**, **Música**, **Vídeos** y **Ajustes**. Los botones dibujados en cada pantalla dicen qué hace cada tecla; Atrás vuelve a la anterior.
- **Juegos:** elige todos, los recientes, los favoritos, las colecciones o las aplicaciones. En la biblioteca, cada plataforma es un grupo y cada juego, un círculo.
- **Abrir un juego:** muestra sus opciones, con **Jugar** la primera, y su tráiler, música, ficha y ajustes.
- **Buscar:** Select (Ctrl + F en el teclado), como en las demás interfaces. LB / RB (Q / E) cambian entre todo, videojuegos, música y aplicaciones.
- **Música:** el reproductor tiene ocho visualizadores. Pulsa **Visualizador** o Y (O en el teclado) y cambia de uno a otro con izquierda y derecha.
- **Personalizar** (Ajustes › Personalizar, o **Editar interfaz** en el menú universal): color, emblema del orbe (la equis o el prisma de PRISM), movimiento del fondo y sonidos. Cada cambio se ve al momento; **Guardar** lo conserva y Atrás lo deshace.
- **Sonidos:** el Panel X suena de serie, con un ambiente de fondo. En Personalizar puedes dejar solo los de los botones o quitarlos todos. El volumen del ambiente es el de la música ambiental, en Ajustes.

### Canales

- **Navegar:** cada cuadro es un canal. LB / RB (Q / E) o la rueda cambian de página. Confirmar abre un canal y **Comenzar** inicia el juego.
- **Mover canales:** arrástralos con el ratón, o mantén Confirmar, muévelos con la cruceta y confirma otra vez.
- **Qué muestran los canales:** en los ajustes de la interfaz, **El icono muestra** y **La presentación muestra** eligen entre fondo, portada, logo e icono para todos los juegos.
- **Cambiar un juego:** en sus opciones (Y / O), entra en **Editar canal**. Para el **Icono** y la **Presentación** eliges qué muestran, qué parte del fondo se ve y el tamaño; en **Logo animado**, cómo aparece el logo, cuándo y dónde.
- **Canal Música:** cada disco y cada playlist es un canal; lo que suena se ve en el televisor. Se maneja como dice «Reproductores de música de las interfaces».
- **Personalizar** (botón Wii › Ajustes de la interfaz, o **Editar interfaz** en el menú universal): **Guardar** conserva los cambios y Atrás los deshace.

### Espiral

- **Jugar:** Confirmar sobre un juego lo inicia. LB / RB (Q / E) cambian de grupo: todos, recientes, favoritos, colecciones y plataformas. Y / O abre las opciones del juego.
- **Archivo:** elige qué hace la tarjeta: reloj, partida (las horas de un juego), mascota, minijuego o música. Es lo que hará en la esquina de todas las ventanas. En **Partida**, izquierda y derecha cambian de juego.
- **Ver la tarjeta en grande:** selecciónala, o pulsa L3 / F6, en cualquier ventana menos la de tráileres. Confirmar es su botón A: salta en el minijuego, saluda o pone y pausa la música.
- **Música:** tus discos giran en un anillo. Se maneja como dice «Reproductores de música de las interfaces».
- **Tráileres:** el último botón, o pulsar el vídeo, lo pone a pantalla completa. Atrás vuelve a la ventana.
- **Ajustes:** cambian el color y el fondo, el icono elegido, la tarjeta, el reloj y los sonidos. **Guardar** conserva los cambios y Atrás los deshace.

### Animaciones de inicio

Al entrar en la XMB, Panel X, Canales, Espiral, Espectro, Torres, Cubo, Plaza, Nave o Burbujas se ve el arranque de su consola, con el nombre PRISM. Cualquier botón la salta. Para quitarlas todas: **Ajustes › Interfaces › Animación de inicio de las consolas**. Con «Reducir movimiento» tampoco salen, y son mudas mientras suena tu música.

### Espectro, Torres, Cubo, Plaza, Nave y Burbujas

- **En todas:** LB / RB (Q / E) cambian de grupo o de página, Y / O abre las opciones del juego y L3 / F6 abre su pantalla propia.
- **Música:** cada una tiene su reproductor, y todos se manejan como dice «Reproductores de música de las interfaces».
- **Tráileres:** el botón de pantalla completa, o pulsar el vídeo. Atrás vuelve a la ventana.
- **Ajustes:** el color, el fondo, el movimiento, el reloj y los sonidos de cada una. **Guardar** conserva los cambios y Atrás los deshace.
- **Espectro:** el **Visor de sonido** tiene cinco efectos que siguen la música. Un botón cambia entre el menú azul y el gris.
- **Torres:** en la **Ciudad de horas** hay una torre por juego, más alta cuantas más horas has jugado.
- **Cubo:** cada dirección elige una cara: arriba, juegos; derecha, calendario; abajo, música; izquierda, vídeos. En el **Calendario**, LB / RB cambian de mes.
- **Plaza:** confirmar inicia el juego. Abajo están el grupo, la música, los vídeos, **La plaza**, el buscador y los ajustes; **Inicio rápido** reúne los últimos diez juegos.
- **Nave:** **Viaje** recorre tus juegos como planetas; **Aterrizar** inicia el elegido. **Memoria del sistema** los muestra en lista.
- **Burbujas:** confirmar abre la ventana del juego e **Iniciar** lo pone en marcha. Atrás, o la esquina doblada, la despega. **Bloquear** muestra la hora, la última partida y la música.

### Reproductores de música de las interfaces

Canales, Espiral, Espectro, Torres, Cubo, Plaza, Nave y Burbujas tienen cada una un reproductor distinto, pero todos se manejan igual:

- **Secciones:** LB / RB (Q / E) cambian entre **Sonando**, **Bandas sonoras**, **Álbumes**, **Playlists** y **Cola**.
- **Elegir:** la cruceta se mueve por los discos o las canciones. Confirmar abre un disco o pone una canción, y Atrás sube un paso.
- **Poner y pausar:** X (I), en cualquier sección.
- **Opciones:** Y (O) abre las del disco o la canción elegida: reproducir después, añadir a la cola o a una playlist, favorita y ordenar, entre otras.
- **Volumen:** LT / RT, o las teclas − y +.
- **Panel de música:** R3 (F5).

### XMB

- **Navegar:**
  - izquierda y derecha cambian de categoría (plataformas, colecciones y música);
  - arriba y abajo recorren sus elementos.
- **Presentación:** tras unos segundos en un juego aparece su presentación 3D, con su música si la tiene.
- **Opciones (Triángulo / Y; O en el teclado):** abre una banda a la derecha que empieza por **Jugar**. **Opciones del juego…** y **Ajustes del videojuego…** se abren en la misma banda, y los valores se despliegan bajo su línea. Atrás vuelve al nivel anterior y, desde el primero, cierra la banda.
- **Inspeccionar:** X (I) muestra la caja en 3D.
- **Editar interfaz** (menú universal o última entrada del menú de opciones): una banda translúcida a la derecha, como el menú de PS3, con las ondas a la vista. Cambia de categoría con **Q** y **E** o con **LB** y **RB** y usa ◀ ▶ para los valores. Cada cambio se ve al momento; **Guardar** lo conserva y **Descartar** lo deshace.
  - **Tema:** «Color del mes» (predeterminado, como en PS3), «Clásico azul», «Oscuro» o «Personalizado», con el color de las ondas y del fondo.
  - **Fondo:** brillo y una imagen propia.
  - **Juegos:** qué aparece tras tres segundos en un juego y si suena su música.
  - **Logotipos:** las plataformas ya muestran su logotipo original, incluido con el programa. Aquí puedes elegir una imagen propia para la categoría seleccionada o quitarla para volver al original; también se usa en las placas del Librero.
  - **Colecciones:** crear, editar o eliminar.
- El portable personal usa los sonidos de navegación de PS3 de forma predeterminada. Ajusta el volumen en la configuración general de audio de la interfaz.
- **Jugar:** el icono crece y la pantalla se oscurece mientras el juego se inicia. Al volver, sigue seleccionado el mismo juego.
- **Icono de descarga:** marca los juegos de tienda que no están instalados.
- **Música:** una categoría con tres carpetas: Bandas sonoras, Álbumes y Playlists (primero «Canciones favoritas» y «Descargadas»). Confirmar entra en una carpeta, en un álbum o en una playlist; Atrás sube un nivel. Tras unos segundos en un álbum aparecen su funda y su vinilo en 3D. X (I) reproduce la carpeta en orden aleatorio o, en un álbum, inspecciona su vinilo.
- **Reproductor:** al elegir una canción, el menú se aparta y queda el reproductor sobre el visualizador. También se abre desde Opciones › **Reproductor de música** o tras 10 segundos sin tocar nada en Música mientras suena algo.
  - Confirmar pausa o reanuda; izquierda y derecha cambian de canción; LB / RB (o Q / E) cambian de visualizador.
  - X abre la **cola**: Confirmar salta a una canción e Y la quita. Y muestra los ocho visualizadores con su vista previa y el cambio automático.
  - Tras unos segundos sin tocar nada queda solo el visualizador; cualquier botón devuelve el reproductor.
  - Atrás, arriba o abajo devuelven el menú, y la música sigue sonando. Con el ratón, usa los botones del reproductor.
- **Visualizadores:** ocho, solo en la XMB: Ondas, Espectro, Túnel, Partículas, Geometría, Espacio, Remolino y Magnetosfera. En Opciones › **Preferencias de música…** eliges el predeterminado y si cambian solos en cada canción.

## 5. La ficha, la inspección y el manual

- **Ficha:** la caja del juego a la izquierda y cinco pestañas: **General** (descripción, tus datos y partidas), **Datos** (con búsqueda en Wikidata o en tu propia biblioteca), **Recursos** (miniaturas, también de lo que falta), **Emulador** (elegir un perfil o configurar uno) y **Vídeos, música y manual**.
- **Inspección 3D:**
  - gira la caja con las palancas (la izquierda, por pasos; la derecha, libremente) y recorre las vistas y los botones con la cruceta; con el ratón, arrástrala y suéltala para que siga girando un poco;
  - acerca con los gatillos o la rueda (la rueda acerca hacia donde está el cursor); doble clic vuelve a la vista inicial;
  - Inspeccionar (X / V) pasa por las vistas: portada, reverso, lomo e interior (en un vinilo, el disco); también se eligen en los botones de vista;
  - los hombros (LB / RB; Q / E en el teclado) pasan al juego o álbum anterior o siguiente sin cerrar la inspección;
  - el panel de información muestra también tu tiempo jugado, tu última partida y cuántas partidas llevas;
  - Confirmar abre la caja, saca el disco o el cartucho y juega.
- **Formato físico:** el formato y sus medidas se pueden cambiar por juego.
- **Imágenes y modelo 3D** (opciones del juego, en las tres interfaces): abre el administrador de recursos a pantalla completa.
  - Las pestañas muestran la imagen actual de cada recurso y siguen el formato físico del juego. Se agrupan en **Caja** (conjuntos, portada, contraportada, lomo), **Soportes** (discos, cartucho, manual), **Pantalla** (icono, logotipo, tarjeta, fondo) y **Más** (música, banda sonora, formato y estante). Cambia de pestaña con LB/RB, Q/E o RePág/AvPág, y de grupo con LT/RT o A/D. Un punto en cada pestaña dice si ya tiene imagen.
  - **Todas las interfaces** deja solo las categorías que usa la interfaz que elijas; la interfaz en la que estás dice «(En uso)». Todas muestran la portada, la contraportada, el lomo, el interior y el disco. Además, la Cuadrícula muestra el icono, el logo y el fondo; el Librero, el manual; la XMB, el logo, la tarjeta, el fondo y la música; el Panel X y Espiral, el icono; Canales, el icono, el logo, el fondo y la música; y Espectro, Torres, Cubo, Plaza, Nave y Burbujas, el icono y el fondo.
  - A la izquierda, **En tu estante**: la imagen que usa ahora el juego, de dónde viene y los lomos de sus vecinos. Al moverte por los resultados, debajo aparece la versión seleccionada con su tamaño y su proveedor.
  - A la derecha, las versiones encontradas (la búsqueda empieza sola), la mejor coincidencia primero, con región, tipo, proveedor y tamaño. Cada proveedor es un chip con lo que encontró o el problema que tuvo; pulsa uno para ver solo sus imágenes. **Filtros** (F o el botón de opciones de vista) abre región y tipo; **Buscar en** elige el proveedor. Elige una versión para verla ampliada junto a la actual y pulsa **Usar esta**; Atrás vuelve a las versiones. Si ya había una imagen, se pide confirmación. Portada y contraportada también ofrecen las carátulas completas encontradas; al usar una se recorta su lado. Si guardaste antes una carátula completa, aplicar portada, lomo o contraportada la elimina, y se avisa antes. Los botones de la vista previa siempre quedan a la vista. El folleto digital de los juegos de PC usa la portada.
  - **Conjuntos**: aplica de una vez la portada, contraportada, lomo y discos de una misma edición de LaunchBox.
  - **Presentación** (solo juegos de PC): elige si el juego se muestra como caja de DVD, Big Box de PC o folleto digital. Vale solo para ese juego, sea cual sea el ajuste general.
  - **Desde un archivo…** abre el explorador para usar una imagen de tu equipo y la compara antes de aplicarla. También puedes quitar la imagen. Un disco sin etiqueta propia usa la del disco 1.
- **Juegos de PC** (menú universal › Ajustes › Recursos gráficos): elige si los juegos de PC sin formato propio se muestran como caja de DVD (por defecto), Big Box de PC o folleto digital; cada pulsación pasa a la siguiente. Si los datos del juego indican su edición (big box, DVD, caja jewel), se usa esa.
- **Proveedores de imágenes** (menú universal › Ajustes › Recursos gráficos) se abre a pantalla completa, con dos grupos a la izquierda:
  - **Juegos**: LaunchBox, SteamGridDB, Wikimedia Commons, Bing Imágenes e Internet Archive (manuales), en un solo orden para todas las imágenes de los juegos. Debajo, «Descargar la base» de LaunchBox (unos 110 MB) para buscar sus portadas, lomos, discos y conjuntos en tu equipo.
  - **Álbumes › Portada** y **Álbumes › Contraportada**: MusicBrainz/Cover Art Archive, Discogs, iTunes, TheAudioDB, Deezer y Bing, cada imagen con su propio orden. El formato de la edición cuenta antes que el proveedor (vinilo, CD, otros, digital).
  - **Álbumes › Vinilo**: Discogs, MusicBrainz/Cover Art Archive y Bing (desactivado al principio), con su orden e interruptores propios, y las opciones de la búsqueda del disco: nivel inicial, ampliar sola y mostrar inciertos.
  - Confirmar activa o desactiva un proveedor y las flechas lo suben o bajan. El interruptor de Juegos, Portada y Contraportada vale para todas las imágenes que ofrece el proveedor; el de Vinilo, solo para el disco. Cada orden se puede restablecer.
  - La tarjeta de la derecha dice qué ofrece el proveedor y su estado; **Comprobar la conexión** hace una búsqueda real.
  - SteamGridDB y Discogs solo funcionan si introduces tu propia clave gratuita; se guarda cifrada en tu usuario de Windows y no entra en las copias de seguridad.
    - **Discogs:** inicia sesión en discogs.com › Settings › Developers › «Generate new token» y pega el token.
    - iTunes, Deezer, TheAudioDB y MusicBrainz/Cover Art Archive no necesitan clave.
  - **Completar la biblioteca** (en las tres páginas de Álbumes) busca las portadas, contraportadas y vinilos que falten en todos los álbumes, sin tocar los que elegiste tú.
  - **Formato y estante**: formato, región, edición, número de discos y en qué estante se muestra el juego (por ejemplo, un juego de PC entre los de PlayStation 2). El juego se sigue ejecutando igual.
- **Leer manual:** abre el PDF, CBZ o imagen del juego y recuerda la página por perfil.

**Biblioteca de juegos** (menú universal › Biblioteca de juegos › Administrar biblioteca) ocupa la pantalla: busca por título y filtra por origen, plataforma, colección, favoritos y estado, e instalación; **Ver como cuadrícula / lista** cambia la vista. Confirmar un juego abre su ficha: la caja 3D a la izquierda y las pestañas General, Metadatos, Recursos, Emulación, Vídeos y Soundtracks.

## 6. Música

- **Abrir:** el menú universal (**Música**) o, fuera de las interfaces, el menú rápido (R3 / F5) abre la biblioteca **Música**. Arriba están las secciones Todo, Álbumes, Bandas sonoras y Playlists, el buscador, el orden y los filtros.
- **Álbumes:** el seleccionado ocupa la parte de arriba, con el vinilo fuera de la funda y sus canciones; debajo están todas las portadas. Al confirmar se abre con la portada grande y sus canciones; B / Esc vuelve a las portadas.
- **Reproducir:** la barra de abajo muestra la canción, los controles, el progreso y el volumen. El botón de pantalla completa abre el reproductor grande, con los colores de la portada. La música sigue sonando al volver a los juegos, y cada canción nueva se anuncia unos segundos arriba a la derecha.
- **Opciones de una canción:** Y / O (o el botón derecho) sobre ella: añadir a la cola o a una lista, favorita, editar o descargar.
- **Quitar un texto de los títulos:** en «Más…» del álbum, escribe por ejemplo «OST» y se borra de todos los títulos que lo tengan. Antes de aplicarlo ves cómo quedan.
- **Playlists:** «Canciones favoritas» y «Descargadas» se crean y se actualizan solas. Tus playlists pueden llevar una imagen propia; si no, se genera un mosaico con sus portadas.
- **Sin conexión:** ✓ indica que una canción está en tu equipo y la nube que se escucha en línea. **Quitar descarga** borra el archivo descargado y la canción vuelve a escucharse en línea.
- **Importar:**
  - desde carpetas locales;
  - **desde YouTube**, con dos opciones (necesita yt-dlp, que el propio programa descarga y verifica):
    - **Bandas sonoras:** elige un juego de tu biblioteca o escribe el nombre de otro juego; las sugerencias aparecen mientras escribes, una por consola, porque a veces cada consola tiene su propia banda sonora. La búsqueda tiene en cuenta el nombre y la consola y muestra listas oficiales y no oficiales; elige una, revisa sus canciones e impórtala. Se guarda en Bandas sonoras.
    - **Música:** busca por canción, álbum o artista e importa los álbumes o listas que quieras. Se guarda en Álbumes.
    - También puedes **pegar un enlace** de vídeo, lista o álbum.
- **Varias versiones de un juego:** si importas la banda sonora de un juego en dos consolas (por ejemplo, PlayStation 2 y Game Boy), aparecen juntas en una sola tarjeta de Bandas sonoras; al abrirla, los botones de versión pasan de una a otra.
- **YouTube:**
  - las canciones se escuchan en streaming, o descargadas en la máxima calidad disponible para escucharlas sin conexión;
  - el streaming y la descarga de YouTube son para uso personal; revisa sus condiciones.
- **Bandas sonoras de un juego:** en la ficha, **Bandas sonoras…** busca la del juego por su nombre y te deja escuchar antes de importar. Cada juego puede tener varias asociadas.

## 7. Vídeos

En la ficha, **Vídeos del juego** reúne los tráileres, anuncios, entrevistas y documentales:

- **Añadir:** desde archivos, enlaces de YouTube o una búsqueda.
- **Descargar:** los vídeos de YouTube se pueden descargar para verlos sin conexión.
- **Cómo se abren:** desde las opciones del juego (Y / O) › **Vídeos**, con la miniatura, el título y la duración de cada uno. Nunca se reproducen solos.
- **Dónde se ven:**
  - Cuadrícula: dentro de la presentación de arriba o, con la cuadrícula completa, en una ventana.
  - Librero: en el televisor, con los controles en un panel a su lado.
  - XMB: en la categoría **Vídeos**, el tráiler elegido se ve de fondo sin sonido a los tres segundos (con movimiento reducido no empieza solo) y Confirmar lo abre a pantalla completa. Izquierda y derecha saltan diez segundos, e Y abre el panel con subtítulos, volumen, tamaño, repetir e ir al juego. Al terminar propone el siguiente.
- **Durante el vídeo:** la música se pausa. Sobre el televisor, la XMB o la pantalla completa, los controles se ocultan a los 3 segundos y vuelven al tocar cualquier botón.
- **Al terminar:** el reproductor se queda en el último fotograma y la música sigue. Confirmar lo vuelve a ver; Atrás lo cierra.

## 8. Windows

- **Menú universal (Menú / Tab, o botón Guía):**
  - **Forma:** un panel a la derecha de la pantalla, sobre la interfaz oscurecida. La música sigue sonando.
  - **Navegación:** cada sección se abre en el mismo panel; B / Esc o ← vuelven a la sección anterior con la misma opción seleccionada, y Menú / Tab lo cierra.
  - **Secciones, por orden:**
    1. Biblioteca de juegos: administrar, importar, metadatos en lote y estadísticas.
    2. Música: abre directamente la biblioteca de música.
    3. Aplicaciones.
    4. Buscar.
    5. Cambiar de interfaz.
    6. Editar interfaz: las opciones de la interfaz activa. Abre el panel por categorías de cada interfaz, con su propio aspecto.
    7. Ajustes rápidos, bajo el perfil: el volumen se cambia con izquierda y derecha (o arrastrando la barra), y X (□ en PlayStation, Y en Nintendo, tecla X) silencia o cambia la calidad, la pantalla o el modo Escritorio / Consola sin abrir nada. Confirmar abre la ventana completa: audio, rendimiento (calidad gráfica, límite de fotogramas, reducir movimiento y bajo consumo, que se guardan al momento), monitor y ajustes de Windows.
    8. Descargas.
    9. Usuario y configuración: abre **Ajustes** a pantalla completa (ver abajo).
    10. Mostrar escritorio.
    11. Salir y energía (siempre con confirmación).
- **Panel de música:** R3 (F5 en el teclado) lo abre a la derecha en todas las interfaces, con el aspecto de cada una. **Sonando** muestra la canción, los controles, el volumen y lo que viene; **Cola**, las canciones siguientes; **Tu música**, tus listas y álbumes recientes. LB / RB (Q / E) cambian de pestaña, LT / RT el volumen e Y / O abre la biblioteca de música. B / Esc vuelve al juego seleccionado.
- **Ajustes** (Usuario y configuración, o F1):
  - **Forma:** una pantalla completa con las categorías a la izquierda y, a la derecha, las opciones de la elegida, cada una con su valor actual y una descripción.
  - **Categorías:** Usuarios y perfiles (incluido el idioma), Interfaces (interfaz de inicio, interfaces activas y opciones de la interfaz), Pantalla y accesibilidad, Sonido, música y vídeo, Controles, Emuladores, Biblioteca y metadatos, Recursos gráficos, Almacenamiento y descargas, Windows y energía, y Sistema (respaldo, repetir asistente, acerca de).
  - **Navegación:** arriba y abajo recorren las categorías; → o Confirmar entra en sus opciones; ← o Atrás vuelve a la categoría, y Atrás otra vez sale al menú (o a la interfaz si entraste con F1).
  - **Valores simples** (tamaño del texto, contraste, movimiento, fotogramas, idioma, interfaz de inicio): Confirmar pasa al siguiente valor y se guarda al momento.
  - **Calidad gráfica** (en Pantalla y accesibilidad y en los ajustes rápidos): bajo, medio, alto o ultra, o cada opción por separado (sombras, suavizado de bordes, reflejos, oclusión ambiental, filtrado anisotrópico y resolución de las texturas). Se aplica al momento y vale para todo el equipo. «Alto» es el predeterminado; «bajo» quita sombras y efectos pero no cambia la composición. El **tamaño máximo de la caché** de imágenes está en Almacenamiento y descargas.
  - **Sonido, música y vídeo:** el volumen de cada categoría (sonidos de la interfaz, música ambiental, música, música de los juegos y tráilers), la música ambiental de cada interfaz y el juego de sonidos (diseñado, suave o personalizado). Para el personalizado, pon en la carpeta de sonidos archivos `move`, `confirm`, `back`, `error`, `open` o `launch` (.wav, .ogg o .mp3), o en sus subcarpetas `grid`, `shelf` o `xmb` para una sola interfaz. La música ambiental calla cuando suena otra música, un tráiler o un juego. Los sonidos de la interfaz se activan en **Controles**.
- **Notificaciones:** tarjetas pequeñas arriba a la derecha durante 5 segundos (canción nueva, descarga completada, mando conectado…). No suenan, no se guardan y no aparecen mientras juegas.
  - **El resto** abre su ventana o su pantalla de siempre; al cerrarla vuelves a la misma opción de Ajustes.
- **Buscar (View / Ctrl+F):** juegos, música y aplicaciones, con filtros (LB / RB o Q / E), tus últimas búsquedas y los juegos que jugaste hace poco. Tiene el aspecto de la interfaz en la que estás.
- **Opciones del juego (Y / O):** muestran el juego (imagen, plataforma, tienda, estado) y sus acciones: jugar, inspeccionar, ficha, imágenes y modelo 3D, tráilers, banda sonora, favoritos, organizar, ajustes del juego y eliminar de la biblioteca. **Eliminar de la biblioteca** pide confirmación y no desinstala el juego ni toca sus archivos.
- **Modo consola** (en los ajustes o con el acceso «modo consola»):
  - abre el launcher a pantalla completa y oculta la barra de tareas;
  - al cerrar el launcher, la barra vuelve, aunque el programa haya fallado o Explorer se haya reiniciado.
- **Inicio con Windows:** el launcher puede arrancar al iniciar sesión.

## 9. Contenido comunitario (suspendido)

- **Suspendido desde diciembre de 2026:** el menú universal ya no lo muestra y el launcher no instala ni usa paquetes. Los paquetes ya instalados se conservan en la carpeta `data/packages` y pueden volver si la función se reactiva. Lo que sigue describe la función conservada.
- **Paquetes `.plpack`:** añaden modelos 3D de cajas, televisores y tornamesas, plantillas, materiales, decoraciones y widgets.
- **Al instalar:** el launcher valida cada paquete y muestra su licencia y su atribución. Si lo rechaza, explica el motivo y no instala nada.
- **Editor de widgets:** crea widgets propios con el mando y los exporta como paquete.
- **Paquete oficial:** viene incluido y es de dominio público (CC0).

## 10. Accesibilidad y apariencia

- **Apariencia** (en **Ajustes › Pantalla y accesibilidad**, o en los ajustes del perfil):
  - **Tamaño del texto** (100 a 145 %);
  - **Alto contraste**;
  - **Reducir movimiento**: la cámara y los modelos dejan de animarse;
  - **Límite de FPS**;
  - preajustes **Estándar**, **Lectura** y **Bajo consumo**.
- **Lectores de pantalla:** todos los controles tienen un nombre accesible. El Librero y la XMB anuncian el juego seleccionado.
- **Teclado en pantalla:** todos los textos se pueden escribir con el mando: sitúate sobre un cuadro de texto y pulsa Confirmar (Seleccionar) para abrir el teclado de estilo PS5 (QWERTY con ñ, símbolos y acentos, sugerencias). □ borra, △ pone un espacio, L1/R1 mueven el cursor, L2 pone mayúscula, R2 o Start confirman y ○ cancela; también acepta el teclado físico y el ratón. En los buscadores aparece solo al llegar con el mando.

## 11. Datos, respaldos y almacenamiento

- **Dónde están tus datos:** el instalador y el portable guardan los datos en la carpeta `data`, junto al ejecutable. Las compilaciones de desarrollo del repositorio usan la carpeta común `user-data` de su raíz.

- **Respaldo y restablecimiento:** exporta e importa una copia de tus datos, que incluye los perfiles, la biblioteca, la música, los paquetes y los ajustes.
- **Elegir archivos y carpetas:** el botón «Explorar…» de los respaldos, de la biblioteca (ejecutables, ROM y carpetas) y de la imagen del avatar abre el explorador del launcher, que se usa igual con mando, teclado y ratón. Confirmar entra en una carpeta o elige el archivo; Atrás sube un nivel y, desde las unidades, cierra. Solo se muestran los archivos del tipo pedido. Al guardar un respaldo escribes el nombre (con el mando, Confirmar sobre el nombre abre el teclado en pantalla) y, si ya existe, se pide pulsar otra vez para reemplazarlo.
- **Almacenamiento:** una barra muestra lo que ocupa cada tipo de contenido (carátulas, discos y manuales, imágenes, música, vídeos y cachés) y una lista los recursos que más ocupan; Confirmar abre ese juego en su pestaña Recursos. También vacía la caché y comprime los recursos.
- **Descargas:** tarjetas agrupadas en En curso, Pendientes, Con error y Completadas, con progreso, velocidad y tiempo restante. Desde ahí se descarga ahora, se reintenta, se cancela (también la música y los vídeos de YouTube) y se quitan las completadas.

## 12. Acerca de y licencias

**Menú universal › Usuario y configuración › Sistema › Acerca de** muestra:

- la versión;
- los créditos;
- los avisos de terceros;
- las licencias del motor Godot.

Los textos completos de las licencias están en la carpeta `licenses`, junto al ejecutable.

## 13. Problemas frecuentes

- **Un juego no arranca:** el motivo aparece en pantalla y el detalle en `data/logs/launch.log`.
- **YouTube deja de funcionar:** actualiza yt-dlp desde **Música › Importar… › Desde YouTube…**.
- **El mando no responde al botón Guía:** Windows puede reservarlo para la Game Bar. Usa el botón Menú (Start) o Tab.

## 14. Más detalles

En **Recursos del juego → Editar imagen** puedes recortar, girar, escalar y ajustar el brillo, el contraste y la saturación. Arrastra en la vista previa o ajusta los márgenes por píxel. Con el mando usa arriba y abajo para cambiar de control, e izquierda y derecha para ajustar un deslizador. **Restaurar original** recupera la imagen asociada antes de editarla.

Selecciona una **Carátula completa** y elige **Dividir carátula** para obtener portada, lomo y contraportada. Revisa la propuesta, ajusta ambos cortes si hace falta y guarda las tres piezas. La carátula completa se conserva.

En **Recursos y descargas** del asistente puedes elegir qué tipos necesita el perfil, cuándo descargar y cuánto queda por descargar de los enlaces en cola que ya informaron su tamaño. Para guardar un recurso desde un enlace directo, entra en **Recursos del juego → Añadir enlace HTTPS**. La cola se consulta en **Menú universal › Descargas**.

En **Menú universal › Usuario y configuración › Almacenamiento**, la caché de presentación muestra su tamaño por separado. Puedes vaciarla para recuperar espacio. La aplicación vuelve a generar las vistas cuando las necesita.

En unidades compatibles con la compresión de Windows, los recursos administrados nuevos se comprimen automáticamente sin cambiar su contenido. **Almacenamiento** indica el ahorro cuando Windows lo reporta.

**Usuario y configuración → Almacenamiento → Optimizar recursos guardados** reduce copias existentes cuando hay ahorro. **Preferir compresión portátil** usa la compresión interna de Project Launcher incluso en NTFS. La aplicación también recurre a ella si Windows rechaza la compresión nativa.

Para un juego importado desde Steam, abre **Recursos del juego → Buscar arte local de Steam**. Puedes revisar imágenes de la caché y elegir cuáles copiar a los tipos habilitados que todavía están vacíos.

**Menú universal › Usuario y configuración › Recursos gráficos › Región del arte** establece la preferencia global para el arte de Steam. Desde **Recursos del juego → Región del arte de este juego** puedes elegir una excepción o volver a heredar el ajuste global.

Las imágenes de Wikimedia Commons aparecen en el administrador de recursos junto a las de los demás proveedores; elige Commons en **Buscar en** para ver solo las suyas.

En **Fuentes de metadatos** puedes activar Biblioteca local o Wikidata, ordenar las sugerencias y decidir cuándo buscar. Biblioteca local aprovecha fichas de otras ediciones guardadas y funciona sin conexión. Abre **Ficha y metadatos** de un juego para revisar y confirmar sugerencias o editar los campos manualmente.

**Editar campos** reparte los campos en cuatro grupos, con Guardar y Cancelar en el pie. La ficha admite fecha completa, franquicia, jugadores, modos, idiomas, clasificación de edad, región, formato, discos y datos técnicos, entre otros campos.

En **Ficha y metadatos → Mis datos del juego** puedes marcar un favorito, darle una valoración de 1 a 5 y elegir su estado. La biblioteca permite filtrar por favoritos o por estado del perfil activo.

Las coincidencias de Wikidata pueden incluir **Valoraciones externas** e identificadores de catálogo. Se guardan al confirmar la coincidencia y se pueden corregir en **Editar campos**.

En Biblioteca de juegos, **Revisar metadatos en lote** permite marcar una coincidencia por juego y aplicarlas juntas. **Editar metadatos en lote** permite elegir los juegos y cambiar un campo común. El diálogo muestra el valor y los juegos incluidos antes de guardar.

En Cuadrícula, Librero y XMB, **Confirmar** inicia el juego seleccionado. **Opciones del juego** (Y / O) → **Ficha, recursos y ajustes del juego** abre la ficha del juego, donde **Jugar** es la primera acción. Los EXE y accesos directos se ejecutan directamente, los enlaces cloud se abren en el navegador y los juegos de Steam o Epic se inician con su cliente; si no están instalados, el botón ofrece instalarlos. La ficha muestra el tiempo jugado que el programa pudo observar. Al terminar el juego, el launcher vuelve al frente con el mismo juego seleccionado. Los errores se resumen en pantalla y se detallan en `data/logs/launch.log`.

**Menú universal › Biblioteca de juegos › Estadísticas** muestra en gráficas el tiempo observado del perfil activo por plataforma, por mes (últimos 12 meses) y los juegos más jugados; las pestañas **Álbumes** y **Soundtracks** muestran las escuchas por artista, álbum y canción. La lista **Detalle** tiene todas las cifras en texto. En la ficha, **Historial de partidas** lista las sesiones de ese juego. Las partidas sin duración medible se cuentan aparte.

Para jugar ROM e imágenes de disco, añade tus emuladores ya instalados en **Menú universal › Usuario y configuración › Emuladores**: nombre, ejecutable, argumentos (`{rom}` es la ruta del juego) y plataformas. Cada plataforma puede tener varios emuladores y uno predeterminado. En la ficha de una ROM, **Emulador del juego** permite elegir otro emulador y argumentos propios para ese juego.
