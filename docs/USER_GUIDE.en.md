# Project Launcher user guide

Project Launcher is a game and media launcher for Windows 10 (1809 or later) and Windows 11. It works with a controller, keyboard and mouse, and has twelve interfaces that share one library: **Grid**, **Shelf**, **XMB**, **Dashboard X**, **Channels**, **Spiral**, **Spectrum**, **Towers**, **Cube**, **Plaza**, **Ship** and **Bubbles**. It is available in Spanish and English. *Versión en español: [USER_GUIDE.md](USER_GUIDE.md) (`GUIA_DE_USUARIO.md` next to the executable).*

## 1. Installation

- **Installer** (`ProjectLauncher-Setup-<version>.exe`): installs for your user, without administrator rights, in `%LOCALAPPDATA%\Programs\Project Launcher`.
  - It adds a Start menu shortcut. If you choose, it also adds one on the desktop and another that starts in console mode.
  - To update, run the new installer: your data is kept.
  - Uninstall from *Settings › Apps*. Uninstalling asks whether to delete your data as well; by default it is kept.
- **Portable build:** unzip the folder anywhere and open `ProjectLauncher.exe`.
- **Data:**
  - **Installer:** since the redesign (R2), data lives in `%LOCALAPPDATA%\Project Launcher\data` and backups in `%LOCALAPPDATA%\Project Launcher\backups`. It does not depend on the installation folder and is kept on updates.
  - **Earlier installation with its data next to the program:** the data is copied there once, and the original is left untouched.
  - **Portable version:** data lives in the `data` folder next to the executable, and backups in `backups`.

## 2. First start

**Later starts:** the wizard only appears the first time. After that the launcher always shows the **profile selector** (even with a single profile): each profile is a round avatar; pick yours (or "New profile", which only asks for its own data) and your startup interface opens. To run the wizard again: **Universal menu › User and settings › System › Run setup again**.

1. The wizard goes step by step, with a progress bar (Back returns to the previous step):
   - **Profile:** the language, the name and the avatar (one of the twelve included, one of the **character avatars**, the initial of the name or a picture of yours, cropped to the centre). «Character avatars» opens a screen with one row per category (PlayStation, Xbox, Nintendo, Persona, Hololive, Marvel…): up and down change the category, left and right move along the row, Confirm picks it and goes back, and Back returns without changing it. The pictures ship with the launcher and work offline. You can also **restore a backup** here.
   - **Interfaces:** a card per interface with its real preview; enable the ones you will use and choose which one starts.
   - **Appearance and content:** text size, contrast and motion, and the resource types you want (covers, spines, manuals, music…) and when to download them.
   - **Done:** the summary and "Save profile".
   The avatar can be changed later in **Settings › Users and profiles › Profile settings**.

**Tutorials:** the first time you open each interface its tutorial appears over the interface itself: after a welcome, everything but the selection goes dark and the explanation stands beside it. It asks you to do each thing (move, inspect, open the options, search and open the universal menu), shows the button or key of the device you are using and waits until you do it. At the end it goes over the buttons and can be repeated. Back skips it. Replay it in **Settings › Interfaces › … tutorial**.

2. Add your games in **Game library**: files and shortcuts, ROM folders, links, and the installed **Steam** and **Epic Games** games. When importing ROMs you pick the console from a list and the launcher already knows which files to look for; **Other platform…** lets you type any other.
   - At startup, local games whose files have disappeared are removed from the library along with their own artwork. Sessions and play time remain in **Statistics**. Steam and Epic entries stay in the library and open the store's install action if their game is missing.
   - **Hide game** can be reversed from **Menu › Game library › Show hidden games**. When removing a game you can exclude it from future scans and imports. You can undo that from the **Exclusion list**.
3. To play ROMs, add your installed emulators in **Universal menu › User and settings › Emulators**.
   - Choose a **profile** (DuckStation, PCSX2, Dolphin…) and then its executable: the name, arguments and consoles are filled in for you.
   - `{rom}` in the arguments is the game's path.
   - Each platform can have several emulators and a default one.
   - Each game can use another emulator or its own arguments.

Each profile has its own settings, play time, favourites and music. Switching profiles switches all of these.

## 3. Controls

| Action | Controller (Xbox) | Keyboard |
| --- | --- | --- |
| Move | D-pad or left stick | Arrows |
| Confirm / play | A | Enter |
| Back | B | Esc (does nothing at the top level of an interface) |
| Inspect | X | I |
| Game options | Y | O |
| Search | View | Ctrl+F |
| Universal menu | Menu (Start); also the Xbox / PS / Home button | Tab |
| Settings (alternative) | Paddle 1 | F1 |
| Universal menu at Switch interface (alternative) | Paddle 2 | F2 |
| Music panel | R3 | F5 |
| Go to the main button where several things are marked (Add, Import…) | Menu (Start) | Ctrl+Enter |

- **Hints:** the bottom-right corner of each interface shows the available controls, with the symbols of your controller (Xbox, PlayStation, Nintendo or generic) and your assignments. You can click them.
- **No top bar:** since the redesign (R1) the interfaces fill the whole window. The library, search, music, interface options and interface switch are in the **universal menu**.

- **Paddles are optional:** everything F1 and F2 open is also in the universal menu.
- **Customise:** in **Universal menu › User and settings › Controls** you can:
  - pick the western or eastern convention (confirm with A or with B), or your own;
  - pick the button symbols (Xbox, PlayStation or Nintendo) and whether to move with the D-pad, the stick or both;
  - **reassign every shortcut** to another button and key: press the shortcut's button, then the new button or key; Esc cancels.
- **Conflicts:** if two shortcuts share a button or key, or one uses a reserved input (confirm, back, D-pad, shoulders, arrows, Enter…), the screen says so and does not save until you fix it. **Reset shortcuts** brings back the automatic assignment.
- **Controller and mouse:** moving the mouse shows the cursor; going back to the controller hides it.
- **Notices:** connecting or disconnecting a controller shows a short notice.
- **While you play:** when another window has the focus (the game you started, for example), the program ignores the controller; it listens again once you are back.

## 4. The six interfaces

In all six interfaces, **Confirm** starts the selected game, **Game options** (Y / O) opens its details, resources and settings, **Inspect** (X / I) shows its box in 3D and **Search** (View / Ctrl+F) opens the search over the interface: games, music and applications with their pictures. Choosing a game returns to the interface with that game selected; Back leaves it as it was.

### Grid

- **Browsing:** square icons, with the selection shown by a glowing outline. Hold a direction to move fast. The top shows the selected game (picture, logo and details) or, on the full grid, its name in a pill.
- **Menu › Edit interface.** The panel opens in the top-right corner of the Grid. Switch categories with **Q** and **E** or the controller's **LB** and **RB**. Use ◀ ▶ to change values. Changes appear immediately. **Save** keeps them and **Discard** restores the previous values. Pressing Back with changes asks what to do.
  - **Layout:** presentation on top or full grid (with previews); presentation height (only with the presentation); icon size (XS, S, M, L, XL); horizontal, vertical or page scrolling.
  - **Background:** Theme (pick a swatch), Gradient (two colours) or Solid colour (one). Colours are chosen in a window with a HEX code, a picker and suggested colours. **Use an image as background:** none, your own picture (Browse…) or the selected game's; the picture is tinted with the background colours. **Dot pattern:** soft dots over the colour (not shown with a picture).
  - **Icons:** Automatic format (the game's icon; with transparency, the Grid's background shows through), Full image or Logo (the logo over a screenshot of the game); indicators and navigation sounds.
  - **Folders and collections:** how every folder opens (inside the grid, in a window or full screen), New folder and Collection.
  - **Styles:** four ready styles (Cloud, Night, Neon and Paper) and the ones you save with a name; a collection can have its own. The panel, the widget editor and the side menu take the colours you use.
  - **Layout and widgets:** Edit layout, Add widget and Reset layout.
- **A game's icon:** Game options › Organise › Icon in the Grid… sets its format.
- **Edit mode.** Press **F4** in the Grid, hold Start (Tab on the keyboard), or choose Edit layout. A short press of Start or Tab opens the menu.
  - Icons wiggle. Confirm lifts an item; as you move it, the others make room to show where it will go. Confirm drops it; over a folder, the game goes in. With the mouse, drag it.
  - Gaps you leave are kept.
  - Game options (Y / O) opens the edit-mode menu: Add widget, New folder, New collection, insert or remove gaps, edit or remove a widget, take out of the folder, Reset layout and Finish editing.
  - Back drops what you carry and, again, ends editing.
  - You can turn pages while carrying an item. When carrying a large widget, the selection skips positions where the whole widget will not fit. Entering or leaving edit mode on a widget keeps it selected.
  - The Grid footer shows **F4** or the button to hold when using a controller.
- **Folders:** hold the games you put in them; they show thumbnails or your own picture.
  - In a folder window, press **Take out of the folder** and choose a game marked with a red cross. It goes to the first slot in the Grid. Press **Back** when done.
- **Collections:** the Grid shows every game or one collection (the same as the Shelf and the XMB). A collection can have a filter and also any game you add: with **Add games**, from Game options › Organise › Add to a collection…, or in edit mode by bringing a faded game among the collection's. A game is never repeated.
  - Press **Esc** or **Back** on the controller to return to **All games** from a collection.
- **Widgets and shortcuts:** clock, last game, random game, play time, picture or GIF, an application or music (album, song or playlist). The editor shows a preview on the right and lets you change the size; once confirmed, you place the widget wherever you like.
  - You can choose PNG, JPEG, WebP, BMP, GIF, SVG, and TGA files up to 20 MB. A transparent picture or GIF fits inside the widget and shows the Grid background through it.
  - In a music widget, choose under **Play** whether you want an album, a song or a playlist. Then press **Choose…** and search for it in its own window. The playlists include **Favourite songs** and **Downloaded**.
  - **Random game:** press Confirm on the widget and it flicks through your games' artwork until it stops on one at random, with confetti. Confirm again to play it. Move to another tile and come back to pick again.
  - An application shortcut shows its original icon filling the tile, with a badge at the top right that sets it apart from games.
  - In **Time played**, preview a style and choose a size of 1 × 1, 2 × 1 or 2 × 2. Show the whole library or search for one game, including games that are not installed. Each widget remembers its period and time format. Press Confirm on the placed widget to open Statistics.
- **Videos:** the Videos button, or Game options › Trailers, opens those of the game, in a row under its artwork, and those of other games of your library. Confirm plays them full screen, Options (Y / O) starts the game and **Manage videos** adds, downloads, renames or removes them.
- **Collections:** the collections button offers All, Recent, Favourites, Pending and your own. LB / RB (Q / E) go from one to the next.
- **Indicators:** favourite, progress and "not installed" (a dimmed icon with a download arrow).

### Shelf

- **The room:** games stand on shelves in their real physical box format and size.
- **Browsing:**
  - up and down change shelves; down from the last shelf goes to the bookcase's base, to see its decorations up close (left and right go from one to the next);
  - left and right move along the row;
  - the camera glides to each selection.
- **Edit mode:** hold Start (Tab on the keyboard) or press **F4**; a short press opens the menu. Game options › Move game also enters it, with the game already lifted.
  - **Confirm** lifts the game; left and right move it along its own shelf and Confirm drops it. Back with the game lifted returns it to its place.
  - At the base, **Confirm** places the chosen decoration (move with the D-pad, rotate with the shoulders, scale with the triggers); Back returns to edit mode.
  - **Options** (Y / O) opens the edit mode's menu: Edit decorations, Change image, finish and size (at the base), Add decoration and Finish editing. While you place a decoration, **Options** also opens its editor.
  - Back with nothing lifted ends edit mode.
- **Zoom:** use the shoulders, + and -, or Ctrl + wheel.
- **Menu › Edit interface:** a panel on the left, in wood and brass, keeps the room in view. Switch categories with **Q** and **E** or **LB** and **RB**, and use ◀ ▶ for values. The camera goes to what you edit (down to the floor for the floor and the rug, and to the turntable when choosing its model) and every change shows at once. **Save** keeps it and **Discard** undoes it; Back with changes asks what to do. Move shelf, decorating and the collection and decoration windows return to the panel when they finish or when you press Back. Categories:
  - **Shelves:** game order (title, year, recently played or by hand), shelf order, zoom, Move shelf and collections;
  - **Room:** ready-made room and, for the bookcase, walls, floor, rug and trim, their colour, material and own texture;
  - **Light:** intensity, colour temperature, natural light (afternoon, day or night) and shadows;
  - **Records:** the cabinet's colour, material and texture, and the turntable;
  - **Television:** model, aspect ratio, unit and effects; the panel moves to the right so the television stays in view;
  - **Decor:** decorate the base, add stickers and widgets to the bookcase's base, or remove them. The decoration editor opens on the left and shows the decoration on the base as you change it: an image or GIF from a file, or a game's logo, cover or icon; the place (bookcase base or wall), the finish (die-cut sticker, framed print or no border) and the size (small, medium or large). Posters on the wall can only go where they show whole from the television, the bookcase, the records or the turntable at the farthest zoom, never behind the furniture. Clocks have a model: alarm clock, card clock, screen (with any digital style of the Grid) or desk clock (with any analogue dial), which stand on top of the bookcase, or wall clock, which hangs on the wall. You also choose the time format, the seconds and the date. «Last game» can be a brass plaque on the base or a stand on top of the bookcase with the real case of the last game (or of the last three). «Time played» can be a brass plaque, a mechanical counter, an LED scoreboard, a screen with any style of the Grid or a framed newspaper on the wall, with the period, the format and one game or all. From the top shelf, press up to reach what stands on the bookcase: Confirm plays the last game or opens the statistics, and Inspect opens the case. No decoration leaves its place: if it does not fit, it goes to the nearest free spot or becomes smaller. When you put it down, it presses onto the base. GIFs only animate while they are in view.
- **Plaques:** each platform shelf shows its original logo, included with the program. Collections show only their name.
- **Record cabinet and turntable:** at the end of the shelves is the record cabinet, with soundtracks above and albums below.
  - The chosen record comes out of its compartment and floats in front of the cabinet.
  - **Confirm** plays it: the view rises to the turntable, the record goes onto the platter and the song is heard when the needle drops. The song list appears beside it. Down goes back to the cabinet. Confirm on the album already playing does not start it again: it only goes up to the turntable.
  - Under the album's card are the timeline, **Shuffle**, Previous, Play/Pause, Next, **Repeat the album**, **Repeat the song** and the volume. With the keyboard or a controller, **Right** from the songs goes to those controls: Left and Right go through them, Confirm presses, Up and Down set the volume and Back returns to the songs.
  - **Inspect** shows the sleeve and the record as a game's case: turn them freely, change the view with X (V) and go to the next record with the shoulders (Q / E). Confirm takes the record out; with it out, **Put on the turntable** closes the inspection and plays it.
  - In **Record options › Record images**, you can search for the front cover, back cover and artwork printed on the vinyl record. Results appear as providers respond, vinyl editions first, then CD, other formats and digital. Each result shows its format, year, country, edition and provider; «review» marks images the provider does not vouch for (check them before using them). Filter by provider, format, country, year, edition or resolution from **Filters**. Small images (under 500 px on a side) are left out by themselves. The Back cover tab also shows the front covers, at the end and marked «front cover», in case you want to use one. Switch between Front cover, Back cover and Vinyl art with LB/RB or Q/E.
  - **Choose automatically** searches the tab's image and applies it; **Complete the album** searches the missing three. Images you choose yourself (from the results or a file) are never replaced by themselves: «Choose automatically» is how you give that image back to the automatic search.
  - Every album is shown as a record: if it only came out on CD or digitally, the sleeve uses its front and back, and the record keeps its default design. The picture of the CD itself is never used.
  - In **Edit interface › Records** you choose the cabinet's material and the turntable: classic wooden, metal DJ or retro suitcase.
- **Television:** it plays the game's videos. When you choose one, the camera moves up to the television, which switches on, and goes back to the shelf when you close it.
  - In **Edit interface › Television** (or Options in front of the television) you pick the model (widescreen 16:9 CRT, 4:3 CRT, CRT in a wooden cabinet, LCD or OLED), its unit (colour, material and texture), the aspect ratio and the effects: curvature, scanlines, phosphor mask and darker corners on tube sets; sharpness and reflection on modern ones.

### Dashboard X

- **Browsing:** the main menu leads to **Games**, **Music**, **Videos** and **Settings**. The buttons drawn on each screen say what each key does; Back returns to the previous one.
- **Games:** choose all, recent, favourites, collections or applications. In the library, each platform is a group and each game a circle.
- **Opening a game:** shows its options, with **Play** first, and its trailer, music, details and settings.
- **Search:** Select (Ctrl + F on the keyboard), as in the other interfaces. LB / RB (Q / E) switch between everything, video games, music and applications.
- **Music:** the player has eight visualizers. Press **Visualizer** or Y (O on the keyboard) and change between them with left and right.
- **Customise** (Settings › Customise, or **Edit interface** in the universal menu): colour, the emblem on the orb (the X or PRISM's prism), the movement of the background and the sounds. Every change shows at once; **Save** keeps it and Back undoes it.
- **Sounds:** the Dashboard X has sound by default, with an ambience in the background. In Customise you can keep only the buttons' or remove them all. The ambience's volume is the ambient music's, in Settings.

### Channels

- **Getting around:** each square is a channel. LB / RB (Q / E) or the wheel change the page. Confirm opens a channel and **Start** launches the game.
- **Moving channels:** drag them with the mouse, or hold Confirm, move them with the D-pad and confirm again.
- **What the channels show:** in the interface settings, **The icon shows** and **The presentation shows** choose between background, cover, logo and icon for every game.
- **Changing one game:** in its options (Y / O), open **Edit channel**. For the **Icon** and the **Presentation** you choose what they show, the part of the background that is seen and the size; in **Animated logo**, how the logo comes in, when and where.
- **Music Channel:** each record and each playlist is a channel, and what is playing is shown on the television. It is used as «Music players of the interfaces» says.
- **Customise** (Wii button › Interface settings, or **Edit interface** in the universal menu): **Save** keeps the changes and Back undoes them.

### Spiral

- **Play:** Confirm on a game starts it. LB / RB (Q / E) change the group: all, recent, favourites, collections and platforms. Y / O opens the options of the game.
- **File:** choose what the card does: clock, game (the hours of a game), pet, minigame or music. That is what it will do in the corner of every window. In **Game**, left and right change the game.
- **Seeing the card large:** select it, or press L3 / F6, in any window except the trailers. Confirm is its A button: it jumps in the minigame, says hello, or plays and pauses the music.
- **Music:** your records turn in a ring. It is used as «Music players of the interfaces» says.
- **Trailers:** the last button, or pressing the video, fills the screen with it. Back returns to the window.
- **Settings:** the colour and the background, the chosen icon, the card, the clock and the sounds. **Save** keeps the changes and Back undoes them.

### Start animations

Entering the XMB, Panel X, Channels, Spiral, Spectrum, Towers, Cube, Plaza, Ship or Bubbles shows the start-up of its console, with the name PRISM. Any button skips it. To turn them all off: **Settings › Interfaces › Console start animations**. They are not shown with "Reduce motion", and they are silent while your music plays.

### Spectrum, Towers, Cube, Plaza, Ship and Bubbles

- **In all of them:** LB / RB (Q / E) change the group or the page, Y / O opens the options of the game and L3 / F6 opens their own special screen.
- **Music:** each one has its own player, and all of them are used as «Music players of the interfaces» says.
- **Trailers:** use the full screen button, or press the video. Back returns to the window.
- **Settings:** the colour, the background, the motion, the clock and the sounds of each one. **Save** keeps the changes and Back undoes them.
- **Spectrum:** the **Sound viewer** has five effects that follow the music. A button switches between the blue menu and the grey one.
- **Towers:** the **City of hours** has a tower for each game, taller the more you have played it.
- **Cube:** each direction chooses a face: up, games; right, calendar; down, music; left, videos. In the **Calendar**, LB / RB change the month.
- **Plaza:** Confirm starts the game. At the bottom are the group, music, videos, **The square**, search and settings; **Quick start** gathers the last ten games.
- **Ship:** **Journey** goes through your games as planets; **Land** starts the chosen one. **System memory** shows them as a list.
- **Bubbles:** Confirm opens the window of the game and **Start** launches it. Back, or the folded corner, peels it off. **Lock** shows the time, the last session and the music.

### Music players of the interfaces

Channels, Spiral, Spectrum, Towers, Cube, Plaza, Ship and Bubbles each have a different player, but all of them are used in the same way:

- **Sections:** LB / RB (Q / E) switch between **Now playing**, **Soundtracks**, **Albums**, **Playlists** and **Queue**.
- **Choosing:** the D-pad moves through the records or the songs. Confirm opens a record or plays a song, and Back goes up one step.
- **Play and pause:** X (I), in any section.
- **Options:** Y (O) opens those of the chosen record or song: play next, add to the queue or to a playlist, favourite and sorting, among others.
- **Volume:** LT / RT, or the − and + keys.
- **Music panel:** R3 (F5).

### XMB

- **Browsing:**
  - left and right change category (platforms, collections and music);
  - up and down browse its items.
- **Presentation:** after a few seconds on a game, its 3D presentation appears, with its music if it has any.
- **Options (Triangle / Y; O on the keyboard):** opens a band on the right that starts on **Play**. **Game options…** and **Game settings…** open in the same band, and values unfold under their line. Back returns to the previous level and, from the first one, closes the band.
- **Inspect:** X (I) shows the case in 3D.
- **Edit interface** (universal menu or the last entry of the options menu): a translucent band on the right, as the PS3 menu, with the waves in view. Switch categories with **Q** and **E** or **LB** and **RB** and use ◀ ▶ for values. Every change shows at once; **Save** keeps it and **Discard** undoes it.
  - **Theme:** "Colour of the month" (default, as on PS3), "Classic blue", "Dark" or "Custom", with the wave and background colours.
  - **Background:** brightness and your own image.
  - **Games:** what appears after three seconds on a game and whether its music plays.
  - **Logos:** platforms already show their original logo, included with the program. Here you can pick your own image for the selected category, or remove it to go back to the original; it is also used on the Shelf's plaques.
  - **Collections:** create, edit or delete.
- The personal portable build uses PS3 navigation sounds by default. Adjust their volume in the general interface audio settings.
- **Play:** the icon grows and the screen darkens while the game starts. When you come back, the same game is still selected.
- **Download icon:** marks store games that are not installed.
- **Music:** one category with three folders: Soundtracks, Albums and Playlists ("Favourite songs" and "Downloaded" first). Confirm opens a folder, an album or a playlist; Back goes up a level. After a few seconds on an album, its sleeve and record appear in 3D. X (I) shuffles the folder or, on an album, inspects its record.
- **Player:** when you choose a song, the menu steps aside and the player stays over the visualizer. It also opens from Options › **Music player**, or after 10 seconds without input in Music while something plays.
  - Confirm pauses or resumes; left and right change the song; LB / RB (or Q / E) change the visualizer.
  - X opens the **queue**: Confirm jumps to a song and Y removes it. Y shows the eight visualizers with a preview and the automatic change.
  - After a few seconds without input only the visualizer remains; any button brings the player back.
  - Back, up or down bring the menu back, and the music keeps playing. With the mouse, use the player's buttons.
- **Visualizers:** eight, only in the XMB: Waves, Spectrum, Tunnel, Particles, Geometry, Space, Swirl and Magnetosphere. In Options › **Music preferences…** you pick the default and whether they change by themselves at every song.

## 5. Details, inspection and manual

- **Details:** the game's box on the left and five tabs: **General** (description, your data and sessions), **Data** (with lookup in Wikidata or in your own library), **Resources** (thumbnails, including what is missing), **Emulator** (pick a profile or set one up) and **Videos, music and manual**.
- **3D inspection:**
  - rotate the box with the sticks (the left one by steps, the right one freely) and go along the views and buttons with the D-pad; with the mouse, drag it and let go so it keeps turning a little;
  - zoom with the triggers or the wheel (the wheel zooms towards the cursor); a double click goes back to the first view;
  - Inspect (X / V) goes through the views: front, back, spine and inside (on a record, the record); the button says which one you are on;
  - the shoulders (LB / RB; Q / E on the keyboard) go to the previous or next game or album without closing the inspection;
  - the information panel also shows your time played, your last session and how many sessions you have played;
  - Confirm opens the box, takes out the disc or cartridge, and plays.
- **Physical format:** the format and its size can be changed per game.
- **Images and 3D model** (game options, in the three interfaces): opens the full-screen resource manager.
  - The tabs show each resource's current image and follow the game's physical format. They are grouped in **Box** (sets, front, back, spine), **Media** (discs, cartridge, manual), **Screen** (icon, logo, card, background) and **More** (music, soundtrack, format and shelf). Switch tabs with LB/RB, Q/E or Page Up/Page Down, and groups with LT/RT or A/D. A dot on each tab says whether it has an image yet.
  - **All interfaces** keeps only the categories used by the interface you choose; the one you are in says «(In use)». All of them show the front cover, the back cover, the spine, the inside and the disc. Besides, the Grid shows the icon, the logo and the background; the Shelf, the manual; the XMB, the logo, the card, the background and the music; Dashboard X and Spiral, the icon; Channels, the icon, the logo, the background and the music; and Spectrum, Towers, Cube, Plaza, Ship and Bubbles, the icon and the background.
  - On the left, **On your shelf**: the image the game uses now, where it came from and its neighbours' spines. As you move through the results, the selected version appears below with its size and provider.
  - On the right, the versions found (the search starts by itself), best match first, with region, type, provider and size. Each provider is a chip with what it found or the problem it had; press one to see only its images. **Filters** (F or the view options button) opens region and type; **Search in** chooses the provider. Choose a version to see it enlarged next to the current one and press **Use this one**; Back returns to the versions. If there was already an image, it asks first. The front and back also offer the full covers found; using one cuts out its side. If you saved a full cover before, applying a front, spine or back removes it, and it warns first. The preview buttons always stay in view. The digital booklet of PC games uses the front cover.
  - **Sets**: applies the front, back, spine and discs of one LaunchBox edition at once.
  - **Presentation** (PC games only): choose whether the game shows as a DVD case, a PC big box or a digital booklet. It applies only to that game, whatever the general setting.
  - **From a file…** opens the file browser to use a picture from your computer and compares it before applying it. You can also remove the image. A disc without its own label uses disc 1's.
- **PC games** (universal menu › Settings › Artwork): choose whether PC games without a format of their own show as a DVD case (the default), a PC big box or a digital booklet; each press goes to the next. When the game's data names its edition (big box, DVD, jewel case), that one is used.
- **Image providers** (universal menu › Settings › Artwork) opens as a full screen with two groups on the left:
  - **Games**: LaunchBox, SteamGridDB, Wikimedia Commons, Bing Images and Internet Archive (manuals), in one order for every game image. Below, "Download the database" of LaunchBox (about 110 MB) to search its fronts, spines, discs and sets on your computer.
  - **Albums › Front cover** and **Albums › Back cover**: MusicBrainz/Cover Art Archive, Discogs, iTunes, TheAudioDB, Deezer and Bing, each image with its own order. The edition's format counts before the provider (vinyl, CD, others, digital).
  - **Albums › Record**: Discogs, MusicBrainz/Cover Art Archive and Bing (off at first), with their own order and switches, and the options of the record search: starting level, widen by itself and show uncertain.
  - Confirm turns a provider on or off and the arrows move it up or down. The switch in Games, Front cover and Back cover applies to every image the provider offers; the one in Record, only to the record. Each order can be restored.
  - The card on the right says what the provider offers and its state; **Check the connection** runs a real search.
  - SteamGridDB and Discogs only work with your own free key; it is stored encrypted for your Windows user and is never included in backups.
    - **Discogs:** sign in at discogs.com › Settings › Developers › «Generate new token» and paste the token.
    - iTunes, Deezer, TheAudioDB and MusicBrainz/Cover Art Archive need no key.
  - **Complete the library** (on the three Albums pages) searches the missing fronts, backs and records of every album, without touching the ones you chose.
  - **Format and shelf**: format, region, edition, number of discs and which shelf shows the game (for example, a PC game among the PlayStation 2 ones). The game still runs the same way.
- **Read manual:** opens the game's PDF, CBZ or image and remembers the page per profile.

**Game library** (universal menu › Game library › Manage library) fills the screen: search by title and filter by source, platform, collection, favourites and status, and installation; **Show as grid / list** changes the view. Confirming a game opens its details: the 3D box on the left and the General, Metadata, Resources, Emulation, Videos and Soundtracks tabs.

## 6. Music

- **Opening it:** the universal menu (**Music**) or, outside the interfaces, the quick menu (R3 / F5) opens the **Music** library. At the top are the sections All, Albums, Soundtracks and Playlists, the search, the order and the filters.
- **Albums:** the selected one fills the top, with the record out of its sleeve and its songs; every cover is below. Confirm opens it with a large cover and its songs; B / Esc returns to the covers.
- **Playing:** the bar at the bottom shows the song, the controls, the progress and the volume. The full-screen button opens the large player, in the colours of the cover. The music keeps playing when you go back to the games, and each new song is announced for a few seconds at the top right.
- **Options of a song:** Y / O (or right click) on it: add to the queue or to a playlist, favourite, edit or download.
- **Remove a text from the titles:** in the album's "More…", type for instance "OST" and it goes from every title that has it. You see the result before applying it.
- **Playlists:** «Favourite songs» and «Downloaded» are created and kept up to date by themselves. Your playlists can have an image of their own; otherwise a mosaic of their covers is made.
- **Offline:** ✓ means a song is on your computer and the cloud that it plays online. **Remove download** deletes the downloaded file, and the song plays online again.
- **Importing:**
  - from local folders;
  - **from YouTube**, with two options (this needs yt-dlp, which the program downloads and verifies itself):
    - **Soundtracks:** choose a game in your library or type the name of another game; suggestions appear as you type, one per console, because each console sometimes has its own soundtrack. The search takes the name and the console into account and shows official and unofficial lists; pick one, check its songs and import it. It goes to Soundtracks.
    - **Music:** search by song, album or artist and import the albums or playlists you want. It goes to Albums.
    - You can also **paste a link** to a video, playlist or album.
- **Several versions of a game:** if you import a game's soundtrack on two consoles (for example PlayStation 2 and Game Boy), they share one card in Soundtracks; inside, the version buttons move between them.
- **YouTube:**
  - songs play by streaming, or download in the best quality available to play offline;
  - YouTube streaming and downloading are for personal use; review its terms.
- **A game's soundtracks:** in the game's details, **Soundtracks…** searches for the game's soundtrack by its name and lets you listen before importing. A game can have several linked soundtracks.

## 7. Videos

**Game videos** in the details gathers trailers, advertisements, interviews and documentaries:

- **Adding:** from files, YouTube links or a search.
- **Downloading:** YouTube videos can be downloaded to watch offline.
- **Opening them:** from the game's options (Y / O) › **Videos**, with each one's thumbnail, title and duration. They never play by themselves.
- **Where they play:**
  - Grid: inside the presentation on top or, on the full grid, in a window.
  - Shelf: on the television, with the controls in a panel beside it.
  - XMB: in the **Videos** category the chosen trailer plays in the background without sound after three seconds (never by itself with reduced motion), and Confirm opens it full screen. Left and right skip ten seconds, and Y opens the panel with subtitles, volume, size, repeat and going to the game. At the end it offers the next one.
- **While a video plays:** the music pauses. Over the television, the XMB or full screen, the controls hide after 3 seconds and come back when you press anything.
- **At the end:** the player stays on the last frame and the music continues. Confirm watches it again; Back closes it.

## 8. Windows

- **Universal menu (Menu / Tab, or the Guide button):**
  - **Layout:** a panel on the right of the screen, over the dimmed interface. The music keeps playing.
  - **Navigation:** each section opens in the same panel; B / Esc or ← go back to the previous section with the same option selected, and Menu / Tab closes it.
  - **Sections, in order:**
    1. Game library: manage, import, batch metadata and statistics.
    2. Music: opens the music library directly.
    3. Applications.
    4. Search.
    5. Switch interface.
    6. Edit interface: the active interface's options. It opens each interface's panel by categories, in its own look.
    7. Quick settings, under the profile: left and right change the volume (or drag the bar), and X (□ on PlayStation, Y on Nintendo, the X key) mutes or changes the quality, the screen or the Desktop / Console mode without opening anything. Confirm opens the full window: audio, performance (graphics quality, frame rate limit, reduce motion and low power, saved at once), monitor and Windows settings.
    8. Downloads.
    9. User and settings: opens **Settings** full screen (see below).
    10. Show desktop.
    11. Exit and power (always confirmed).
- **Music panel:** R3 (F5 on the keyboard) opens it on the right in every interface, with the look of each one. **Now playing** shows the song, the controls, the volume and what comes next; **Queue**, the following songs; **Your music**, your playlists and recent albums. LB / RB (Q / E) change tab, LT / RT the volume and Y / O opens the music library. B / Esc returns to the selected game.
- **Settings** (User and settings, or F1):
  - **Layout:** a full screen with the categories on the left and, on the right, the options of the chosen one, each with its current value and a description.
  - **Categories:** Users and profiles (including the language), Interfaces (startup interface, enabled interfaces and the interface's options), Display and accessibility, Sound, music and video, Controls, Emulators, Library and metadata, Artwork, Storage and downloads, Windows and power, and System (backup, run setup again, about).
  - **Navigation:** up and down go through the categories; → or Confirm enters their options; ← or Back returns to the category, and Back again leaves for the menu (or the interface if you came in with F1).
  - **Simple values** (text size, contrast, motion, frame rate, language, startup interface): Confirm moves to the next value and saves it at once.
  - **Graphics quality** (in Display and accessibility and in the quick settings): low, medium, high or ultra, or each option on its own (shadows, edge smoothing, reflections, ambient occlusion, anisotropic filtering and texture resolution). It applies at once and is the same for the whole computer. «High» is the default; «low» removes shadows and effects but does not change the layout. The **largest image cache size** is in Storage and downloads.
  - **Sound, music and video:** the volume of each category (interface sounds, ambient music, music, game music and trailers), each interface's ambient music and the sound set (designed, soft or custom). For the custom one, put files named `move`, `confirm`, `back`, `error`, `open` or `launch` (.wav, .ogg or .mp3) in the sounds folder, or in its `grid`, `shelf` or `xmb` subfolders for one interface. The ambient music goes quiet while other music, a trailer or a game plays. Interface sounds are switched on in **Controls**.
- **Notifications:** small cards at the top right for 5 seconds (a new song, a finished download, a controller connected…). They make no sound, are not kept and do not appear while you play.
  - **Everything else** opens its usual window or screen; closing it takes you back to the same option of Settings.
- **Search (View / Ctrl+F):** games, music and applications, with filters (LB / RB or Q / E), your latest searches and the games you played lately. It takes the look of the interface you are in.
- **Game options (Y / O):** show the game (image, platform, store, state) and its actions: play, inspect, details, images and 3D model, trailers, soundtrack, favourites, organise, game settings and remove from library. **Remove from library** asks first and does not uninstall the game or touch its files.
- **Console mode** (in the settings, or with the console-mode shortcut):
  - opens the launcher full screen and hides the taskbar;
  - when the launcher closes, the taskbar comes back, even if the program crashed or Explorer restarted.
- **Start with Windows:** the launcher can start when you sign in.

## 9. Community content (suspended)

- **Suspended since December 2026:** the universal menu no longer shows it and the launcher neither installs nor uses packages. Packages already installed are kept in the `data/packages` folder and can come back if the feature is enabled again. The rest of this section describes the preserved feature.
- **`.plpack` packages:** they add 3D models of boxes, televisions and turntables, templates, materials, decorations and widgets.
- **When installing:** the launcher validates each package and shows its license and attribution. If it refuses one, it explains why and installs nothing.
- **Widget editor:** creates your own widgets with the controller and exports them as a package.
- **Official package:** it is included and in the public domain (CC0).

## 10. Accessibility and appearance

- **Appearance** (in **Settings › Display and accessibility**, or in the profile settings):
  - **Text size** (100 to 145 %);
  - **High contrast**;
  - **Reduce motion**: the camera and models stop animating;
  - **FPS limit**;
  - the **Standard**, **Reading** and **Low power** presets.
- **Screen readers:** every control has an accessible name. Shelf and XMB announce the selected game.
- **On-screen keyboard:** any text can be typed with the controller: go to a text field and press Confirm (Select) to open the PS5-style keyboard (QWERTY with ñ, symbols and accents, suggestions). □ deletes, △ adds a space, L1/R1 move the cursor, L2 shifts, R2 or Start confirm and ○ cancels; the physical keyboard and the mouse work too. In the searches it appears as soon as the controller reaches the field.

## 11. Data, backups and storage

- **Where your data lives:** the installer and the portable keep data in the `data` folder next to the program. Development builds from the repository use the shared `user-data` folder at its root.

- **Backup and reset:** exports and imports a copy of your data, including profiles, library, music, packages and settings.
- **Choosing files and folders:** the «Browse…» button of backups, of the library (programs, ROMs and folders) and of the avatar picture opens the launcher's file browser, used the same way with a controller, keyboard and mouse. Confirm enters a folder or chooses the file; Back goes up one level and, from the drives, closes. Only files of the requested type are listed. When saving a backup you type the name (with the controller, Confirm on the name opens the on-screen keyboard) and, if it already exists, you press again to replace it.
- **Storage:** a bar shows what each content type takes (covers, discs and manuals, images, music, videos and caches) and a list shows the largest resources; Confirm opens that game on its Resources tab. It also clears the cache and compresses resources.
- **Downloads:** cards grouped as In progress, Pending, Failed and Finished, with progress, speed and time left. Download now, retry, cancel (YouTube music and videos too) and clear the finished ones there.

## 12. About and licenses

**Universal menu › User and settings › System › About** shows:

- the version;
- the credits;
- the third-party notices;
- the Godot Engine licenses.

The full license texts are in the `licenses` folder next to the executable.

## 13. Troubleshooting

- **A game does not start:** the reason appears on screen, and the details in `data/logs/launch.log`.
- **YouTube stops working:** update yt-dlp from **Music › Import… › From YouTube…**.
- **The controller's Guide button does nothing:** Windows may keep it for the Game Bar. Use the Menu (Start) button or Tab.

## 14. More details

- **Image editor** (*Game resources › Edit image*): crop, rotate, scale, and adjust brightness, contrast and saturation. **Restore original** brings back the image as it was before editing.
- **Split cover:** turns a full wrap-around cover into front cover, spine and back cover, with both cuts adjustable. The full cover is kept.
- **Resources from links:** *Game resources › Add HTTPS link* queues a direct link; the queue is in *Universal menu › Downloads*.
- **Wikimedia Commons:** its images appear in the resource manager with those of the other providers; choose Commons in *Search in* to see only them.
- **Steam art:** *Game resources › Find local Steam art* copies images from Steam's cache. *Universal menu › User and settings › Artwork › Artwork region* sets the preferred region, with an exception per game.
- **Metadata sources:** pick Local library or Wikidata, their order, and when to search. Use *Review metadata in bulk* and *Edit metadata in bulk* in the Game library.
- **Personal data:** favourite, rating from 1 to 5, and status. The library filters by them.
- **Storage:** new managed resources are compressed with Windows compression where the drive supports it. *Optimize saved resources* shrinks existing ones, and *Prefer portable compression* uses the launcher's own compression.
- **Statistics:** *Universal menu › Game library › Statistics* charts the observed play time by platform, by month (last 12 months) and the most played games; the *Albums* and *Soundtracks* tabs chart plays by artist, album and song. The *Details* list has every figure as text. *Play history* in the details lists one game's sessions.
