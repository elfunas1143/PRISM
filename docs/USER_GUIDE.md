# Guía de usuario de Project Launcher

Project Launcher es un launcher de videojuegos y multimedia para Windows 10 (1809 o posterior) y Windows 11. Se maneja con mando, teclado y ratón, y tiene tres interfaces que comparten la misma biblioteca: **Cuadrícula**, **Librero** y **XMB**. Está en español e inglés. *English version: [USER_GUIDE.en.md](USER_GUIDE.en.md).*

## 1. Instalación

- **Instalador** (`ProjectLauncher-Setup-<versión>.exe`): instala para tu usuario, sin permisos de administrador, en `%LOCALAPPDATA%\Programs\Project Launcher`.
  - Crea el acceso del menú Inicio. Si lo eliges, crea también uno en el escritorio y otro que arranca en modo consola.
  - Para actualizar, ejecuta el instalador nuevo: tus datos se conservan.
  - Se desinstala desde *Configuración › Aplicaciones*. Al desinstalar te pregunta si quieres borrar también tus datos; por defecto se conservan.
- **Versión portable:** descomprime la carpeta donde quieras y abre `ProjectLauncher.exe`.
- **Datos:** en ambos casos se guardan en la carpeta `data`, junto al ejecutable, y los respaldos en `backups`.

## 2. Primer inicio

1. El asistente crea tu perfil y te deja elegir:
   - el idioma;
   - las interfaces que usarás y con cuál arrancar;
   - los tipos de recursos que quieres (carátulas, lomos, manuales, música…) y cuándo descargarlos.
   Las tres interfaces tienen vista previa.
2. Añade tus juegos en **Biblioteca de juegos**: archivos y accesos directos, carpetas de ROM, enlaces, y los juegos instalados de **Steam** y **Epic Games**.
3. Para jugar ROM, añade tus emuladores ya instalados en **Perfiles locales › Emuladores**.
   - `{rom}` en los argumentos es la ruta del juego.
   - Cada plataforma puede tener varios emuladores y uno predeterminado.
   - Cada juego puede usar otro emulador o argumentos propios.

Cada perfil tiene su configuración, su tiempo de juego, sus favoritos y su música. Al cambiar de perfil cambia todo eso.

## 3. Controles

| Acción | Mando (Xbox) | Teclado |
| --- | --- | --- |
| Moverse | Cruceta o stick izquierdo | Flechas |
| Confirmar / jugar | A | Enter |
| Volver | B | Esc |
| Menú | Menú (Start) | F1 |
| Cambiar de interfaz | Vista (Select) | F2 |
| Barra superior y opciones | Y | F3 |
| Inspeccionar caja | X | F4 |
| Menú rápido de música | R3 | F5 |
| Menú universal | Botón Xbox / PS / Home | F6 |

- **Personalizar:** **Perfiles locales › Controles** permite:
  - elegir la convención occidental u oriental (confirmar con A o con B) o una propia;
  - elegir los símbolos (Xbox, PlayStation o Nintendo) y si navegar con la cruceta, el stick o ambos;
  - **reasignar cada atajo** a otro botón y otra tecla: pulsa el botón del atajo y después el botón o la tecla nuevos; Esc cancela.
- **Conflictos:** si dos atajos comparten botón o tecla, o usas uno reservado (Confirmar, Volver, cruceta, hombros, flechas, Enter…), el programa lo avisa y no guarda hasta que lo resuelvas. **Restablecer atajos** vuelve a la asignación automática.
- **Mando y ratón:** si mueves el ratón, aparece el cursor; si vuelves al mando, se oculta.
- **Avisos:** al conectar o desconectar un mando aparece un aviso breve.

## 4. Las tres interfaces

En las tres interfaces, **Confirmar** inicia el juego seleccionado, el botón **Ficha** abre sus datos y **Inspeccionar** muestra su caja en 3D.

### Cuadrícula

- **Navegar:** recorre los juegos por páginas o con desplazamiento continuo.
- **Opciones › Vista de cuadrícula:** elige páginas, desplazamiento horizontal o vertical, y el tamaño (8 × 4, 6 × 3 o 4 × 2).
- **Opciones › Editar diseño:**
  - coloca los juegos donde quieras y deja huecos;
  - Confirmar toma un juego y lo suelta en otra celda;
  - con el ratón se arrastra.
- **Carpetas:** pueden ser manuales o automáticas por filtro.
- **Widgets:** reloj, último juego, tiempo jugado, imagen o GIF, y los widgets del contenido comunitario.

### Librero

- **La habitación:** los juegos se colocan en estantes, con la caja de su formato físico y sus medidas reales.
- **Navegar:**
  - arriba y abajo cambian de estante;
  - izquierda y derecha recorren la fila;
  - la cámara se desliza a cada selección.
- **Zoom:** con los hombros, + y - o Ctrl + rueda.
- **Opciones:**
  - ordena por título, año, jugado recientemente o a mano;
  - crea colecciones;
  - personaliza la habitación (materiales, colores, texturas e iluminación con ciclo de día y noche);
  - decora la base con pósteres, stickers y widgets.
- **Mueble de vinilos y tornamesa:** al final de los estantes están el mueble de vinilos y la tornamesa, que reproduce la música.
- **Televisor:** reproduce los vídeos del juego.

### XMB

- **Navegar:**
  - izquierda y derecha cambian de categoría (plataformas, colecciones y música);
  - arriba y abajo recorren sus elementos.
- **Presentación:** tras unos segundos en un juego aparece su presentación 3D, con su música si la tiene.
- **Apariencia:** las ondas, el color y la imagen de fondo se cambian en **Apariencia**.

## 5. La ficha, la inspección y el manual

- **Ficha:** datos (con búsqueda en Wikidata o en tu propia biblioteca), tus datos personales (favorito, valoración, estado), recursos, bandas sonoras, vídeos, emulador e historial de partidas.
- **Inspección 3D:**
  - gira la caja con la cruceta o el stick derecho;
  - acerca con los gatillos o la rueda;
  - Confirmar abre la caja, saca el disco o el cartucho y juega.
- **Formato físico:** el formato y sus medidas se pueden cambiar por juego.
- **Leer manual:** abre el PDF, CBZ o imagen del juego y recuerda la página por perfil.

## 6. Música

- **Abrir:** el botón **♪** de la barra o el menú rápido (R3 / F5) abre la sección **Música**. Tiene bandas sonoras, álbumes, listas, favoritos y estadísticas.
- **Importar:**
  - desde carpetas locales;
  - desde YouTube y YouTube Music, con enlace de vídeo, lista o álbum. Necesita yt-dlp, que el propio programa descarga y verifica.
- **YouTube:**
  - las canciones se escuchan en streaming, o descargadas en la máxima calidad disponible para escucharlas sin conexión;
  - el streaming y la descarga de YouTube son para uso personal; revisa sus condiciones.
- **Bandas sonoras de un juego:** en la ficha, **Bandas sonoras…** busca la del juego por su nombre y te deja escuchar antes de importar. Cada juego puede tener varias asociadas.

## 7. Vídeos

En la ficha, **Vídeos del juego** reúne los tráileres, anuncios, entrevistas y documentales:

- **Añadir:** desde archivos, enlaces de YouTube o una búsqueda.
- **Descargar:** los vídeos de YouTube se pueden descargar para verlos sin conexión.
- **Dónde se ven:** a pantalla completa en Cuadrícula y XMB, y en el televisor de la habitación en el Librero.

## 8. Windows

- **Menú universal (botón Guía / F6):**
  - cambiar de interfaz;
  - usuario y ajustes;
  - aplicaciones externas;
  - audio y volumen;
  - planes de energía y rendimiento;
  - monitor;
  - ajustes de Windows;
  - contenido comunitario;
  - ir al escritorio;
  - salir y energía.
- **Modo consola** (en los ajustes o con el acceso «modo consola»):
  - abre el launcher a pantalla completa y oculta la barra de tareas;
  - al cerrar el launcher, la barra vuelve, aunque el programa haya fallado o Explorer se haya reiniciado.
- **Inicio con Windows:** el launcher puede arrancar al iniciar sesión.

## 9. Contenido comunitario

- **Paquetes `.plpack`:** añaden modelos 3D de cajas, televisores y tornamesas, plantillas, materiales, decoraciones y widgets.
- **Al instalar:** el launcher valida cada paquete y muestra su licencia y su atribución. Si lo rechaza, explica el motivo y no instala nada.
- **Editor de widgets:** crea widgets propios con el mando y los exporta como paquete.
- **Paquete oficial:** viene incluido y es de dominio público (CC0).

## 10. Accesibilidad y apariencia

- **Apariencia:**
  - **Tamaño del texto** (100 a 145 %);
  - **Alto contraste**;
  - **Reducir movimiento**: la cámara y los modelos dejan de animarse;
  - **Límite de FPS**;
  - preajustes **Estándar**, **Lectura** y **Bajo consumo**.
- **Lectores de pantalla:** todos los controles tienen un nombre accesible. El Librero y la XMB anuncian el juego seleccionado.
- **Teclado en pantalla:** todos los textos se pueden escribir con el mando con el **Teclado en pantalla**.

## 11. Datos, respaldos y almacenamiento

- **Respaldo y restablecimiento:** exporta e importa una copia de tus datos, que incluye los perfiles, la biblioteca, la música, los paquetes y los ajustes.
- **Almacenamiento:** muestra el espacio usado, vacía la caché y comprime los recursos.
- **Descargas de recursos:** gestiona la cola de descargas.

## 12. Acerca de y licencias

**Perfiles locales › Acerca de** muestra:

- la versión;
- los créditos;
- los avisos de terceros;
- las licencias del motor Godot.

Los textos completos de las licencias están en la carpeta `licenses`, junto al ejecutable.

## 13. Problemas frecuentes

- **Un juego no arranca:** el motivo aparece en pantalla y el detalle en `data/logs/launch.log`.
- **YouTube deja de funcionar:** actualiza yt-dlp desde **Música › Importar… › Desde YouTube…**.
- **El mando no responde al botón Guía:** Windows puede reservarlo para la Game Bar. Usa F6 o el botón ☰ de la barra.
