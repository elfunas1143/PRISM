"""Copia a una carpeta de trabajo el arte de unos juegos de PlayStation 2 de la biblioteca del usuario, que solo se lee.

python console_art.py user-data destino
Solo los juegos cuyas imágenes se han revisado a mano.
"""
import os
import shutil
import sqlite3
import sys

KINDS = {2: "logo", 4: "background", 7: "front", 8: "back", 9: "spine", 12: "disc"}
GAMES = {  # título guardado: (título oficial, año, estudio, género, género en inglés)
    "Crash Twinsanity": ("Crash Twinsanity", 2004, "Traveller's Tales", "Plataformas", "Platformer"),
    "Crash Nitro Kart": ("Crash Nitro Kart", 2003, "Vicarious Visions", "Carreras", "Racing"),
    "God of War II": ("God of War II", 2007, "Santa Monica Studio", "Aventura", "Adventure"),
    "Fatal Frame": ("Fatal Frame", 2001, "Tecmo", "Terror", "Horror"),
    "Silent Hill 2": ("Silent Hill 2", 2001, "Konami", "Terror", "Horror"),
    "Silent Hill 3": ("Silent Hill 3", 2003, "Konami", "Terror", "Horror"),
    "Silent Hill Origins": ("Silent Hill: Origins", 2007, "Climax Studios", "Terror", "Horror"),
    "SH Shattered Memories": ("Silent Hill: Shattered Memories", 2009, "Climax Studios", "Terror", "Horror"),
}

# El disco guardado de Silent Hill 3 es el de su banda sonora; estos dos logotipos son los japoneses, distintos de su portada.
SKIP = {("Silent Hill 3", "disc"), ("Crash Twinsanity", "logo"), ("Fatal Frame", "logo")}

data, target = sys.argv[1:3]
base = sqlite3.connect(f"file:{os.path.abspath(data).replace(os.sep, '/')}/launcher.sqlite?mode=ro", uri=True)
for stored, facts in GAMES.items():
    row = base.execute("SELECT id FROM games WHERE title=? AND platform='PlayStation 2'", (stored,)).fetchone()
    if row is None:
        continue
    folder = os.path.join(target, stored.replace(" ", "-").lower())
    os.makedirs(folder, exist_ok=True)
    with open(os.path.join(folder, "facts.txt"), "w", encoding="utf8") as f:
        f.write("\n".join(map(str, facts)))
    for kind, name in KINDS.items():
        if (stored, name) in SKIP:
            continue
        found = base.execute("SELECT coalesce(e.hash, m.hash) FROM game_media m LEFT JOIN game_media_edits e USING(game_id, kind, slot) "
                             "WHERE m.game_id=? AND m.kind=? ORDER BY m.slot", (row[0], kind)).fetchone()
        if not found:
            continue
        source = os.path.join(data, "media", "objects", found[0])
        with open(source, "rb") as f:
            head = f.read(12)
        kindof = ".png" if head[1:4] == b"PNG" else ".webp" if head[8:] == b"WEBP" else ".jpg"
        shutil.copyfile(source, os.path.join(folder, name + kindof))
