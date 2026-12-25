"""Reúne los discos del tráiler: bandas sonoras de videojuegos y álbumes de Daft Punk, con su portada y sus canciones reales.

python albums.py DESTINO
Usa el catálogo público de iTunes. Cada carpeta lleva cover.jpg y facts.txt: título, artista, año, género, tipo
(Album, Game o Movie), juego y, desde la séptima línea, «duración en ms, tabulador, título» de cada canción.
"""
import json
import os
import re
import sys
import urllib.request
from concurrent.futures import ThreadPoolExecutor

ALBUMS = [  # identificador de iTunes, tipo, juego al que pertenece
    (696884422, "Album", ""), (697194953, "Album", ""), (693748807, "Album", ""), (617154241, "Album", ""), (1440617583, "Movie", ""),
    (1263341718, "Game", "Hollow Knight"), (1544899658, "Game", "Celeste"), (1531339044, "Game", "Hades"), (1158129204, "Game", "Stardew Valley"),
    (1305353572, "Game", "Cuphead"), (164069102, "Game", "Silent Hill 2"), (1333501415, "Game", "The Witcher 3: Wild Hunt"),
    (1370190783, "Game", "God of War"), (1467259296, "Game", "Outer Wilds"),
]


def get(url):
    with urllib.request.urlopen(url, timeout=30) as answer:
        return answer.read()


def fetch(item):
    number, kind, game = item
    found = json.loads(get(f"https://itunes.apple.com/lookup?id={number}&entity=song&limit=200&country=US"))["results"]
    album = next(x for x in found if x["wrapperType"] == "collection")
    songs = sorted((x for x in found if x["wrapperType"] == "track"), key=lambda x: (x["discNumber"], x["trackNumber"]))
    folder = os.path.join(sys.argv[1], str(number))
    os.makedirs(folder, exist_ok=True)
    with open(os.path.join(folder, "cover.jpg"), "wb") as f:
        f.write(get(re.sub(r"/\d+x\d+bb\.", "/1000x1000bb.", album["artworkUrl100"])))
    title = re.sub(r"\s*\((Original|PlayStation|Soundtrack)[^)]*\)|: Original Soundtrack$", "", album["collectionName"])
    head = [title, album["artistName"].replace("\xa0", " "), album["releaseDate"][:4], album["primaryGenreName"], kind, game]
    with open(os.path.join(folder, "facts.txt"), "w", encoding="utf8") as f:
        f.write("\n".join(head + [f"{x.get('trackTimeMillis', 0)}\t{x['trackName']}" for x in songs]))
    return f"{title} | {head[1]} | {head[2]} | {kind} | {len(songs)} de {album['trackCount']} canciones"


if __name__ == "__main__":
    with ThreadPoolExecutor(3) as pool:
        for line in pool.map(fetch, ALBUMS):
            print(line)
