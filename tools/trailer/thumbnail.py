"""Miniaturas de YouTube del tráiler (1280 x 720) en docs/branding: la marca, la frase y las tres interfaces.

python thumbnail.py   (usa las tomas de scripts/Trailer.ps1 en build/trailer)
"""
import argparse
import os

import cv2

import compose
from compose import W, over, text

WORK = os.path.join(compose.ROOT, "build", "trailer")
LINES = {"es": "Todos tus juegos y tu música en un solo lugar", "en": "All your games and music in one place"}

for language, line in LINES.items():
    s = compose.studio(argparse.Namespace(takes=os.path.join(WORK, f"takes-{language}"), art=os.path.join(compose.ROOT, "build", "grid-gallery-art"),
                                          albums=os.path.join(WORK, "albums"), language=language, tv="5.2", deck=2.5))
    frame = s.backdrop(5)
    # Las interfaces, abajo; la Cuadrícula delante. La esquina inferior derecha queda para la duración del vídeo
    for mark, at, x, y, scale, yaw in (("shelf-living", 0.3, 400, 800, 0.44, 20), ("xmb-presentation", 0.5, 1520, 800, 0.44, -20), ("grid-walk", 1.4, 960, 800, 0.54, 0)):
        s.window(frame, cv2.resize(s.clip(mark, at), (1600, 900), interpolation=cv2.INTER_AREA), x, y, scale * 1.2, yaw=yaw, radius=30)
    frame[:40] = s.backdrop(5)[:40]  # la sombra de las ventanas cortadas por abajo asoma arriba
    emblem = cv2.resize(s.emblem, None, fx=0.62, fy=0.62, interpolation=cv2.INTER_AREA)
    word = text("PRISM", 210, (243, 236, 255), bold=6, tracking=34)
    x = (W - emblem.shape[1] - word.shape[1] + 20) / 2
    over(frame, emblem, x, 40)
    over(frame, word, x + emblem.shape[1] + 20, 173 - word.shape[0] / 2)
    layer = text(line, 78, (255, 255, 255), bold=3, glow=14)
    over(frame, layer, (W - layer.shape[1]) / 2, 385 - layer.shape[0] / 2)
    path = os.path.join(compose.ROOT, "docs", "branding", f"prism-thumbnail-{language}.jpg")
    cv2.imwrite(path, cv2.resize(frame, (1280, 720), interpolation=cv2.INTER_AREA), [cv2.IMWRITE_JPEG_QUALITY, 93])
    print(path, os.path.getsize(path) // 1024, "KB")
