"""Dibuja las cabeceras de PRISM para YouTube y X en docs/branding, en español y en inglés.

python make_banners.py
YouTube: 2560 x 1440; en móvil solo se ve el centro (1546 x 423) y en ordenador la franja central a todo lo ancho.
X: 1500 x 500; la foto de perfil tapa la esquina inferior izquierda y puede recortarse algo arriba y abajo.
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
FONT = os.path.join(ROOT, "src/ProjectLauncher/Fonts/MPLUS1p-%s.ttf")
BACK, GLOW = (19, 17, 30), (58, 38, 100)
SLOGAN = {"es": "UNA COLECCIÓN. MUCHOS MUNDOS.", "en": "ONE COLLECTION. MANY WORLDS."}


def spaced(text, size, weight, colour, gap, bold=0):
    """Texto con las letras separadas, recortado a su tinta."""
    font = ImageFont.truetype(FONT % weight, size)
    layer = Image.new("RGBA", (int(sum(font.getlength(c) + gap for c in text)) + size, size * 2), (*colour, 0))
    draw, x = ImageDraw.Draw(layer), size // 4
    for c in text:
        draw.text((x, size // 4), c, font=font, fill=colour, stroke_width=bold, stroke_fill=colour)
        x += font.getlength(c) + gap
    return layer.crop(layer.getbbox())


def banner(width, height, unit, centre, language, path):
    """unit es la altura del emblema; centre, el punto donde se centra el conjunto."""
    cx, cy = centre
    yy, xx = np.mgrid[0:height, 0:width].astype(np.float32)
    light = np.clip(1 - np.hypot((xx - cx) / (unit * 4.6), (yy - cy) / (unit * 2.2)), 0, 1)[..., None] ** 1.5
    noise = np.random.default_rng(3).uniform(-0.6, 0.6, (height, width, 1))  # evita bandas en el degradado
    image = Image.fromarray((np.array(BACK) + light * np.array(GLOW) + noise).clip(0, 255).astype(np.uint8)).convert("RGBA")

    # Aristas del prisma que rodean la marca sin cruzarla y se abren hacia los lados, dibujadas al doble y reducidas
    lines = Image.new("L", (width * 2, height * 2), 0)
    draw = ImageDraw.Draw(lines)
    for n in range(7):
        r = unit * (2.4 + n * 0.72) * 2
        turn = math.pi / 6 + n * 0.055
        points = [(cx * 2 + r * math.cos(turn + k * math.pi / 3), cy * 2 + r * math.sin(turn + k * math.pi / 3)) for k in range(6)]
        draw.line(points + points[:2], fill=max(26, 96 - n * 11), width=max(2, int(unit / 60)))
    lines = lines.resize((width, height), Image.LANCZOS)
    image.paste(Image.new("RGBA", image.size, (150, 118, 235, 255)), mask=lines)

    emblem = Image.open(os.path.join(ROOT, "src/ProjectLauncher/Branding/prism-emblem.png")).convert("RGBA")
    emblem = emblem.crop(emblem.getchannel("A").point(lambda a: 255 if a > 8 else 0).getbbox())
    emblem = emblem.resize((round(emblem.width * unit / emblem.height), unit), Image.LANCZOS)
    name = spaced("PRISM", round(unit * 0.52), "Medium", (243, 236, 255), round(unit * 0.17), max(1, round(unit / 110)))
    slogan = spaced(SLOGAN[language], 100, "Medium", (190, 171, 255), 30)
    slogan = slogan.resize((name.width, round(slogan.height * name.width / slogan.width)), Image.LANCZOS)

    space, between = round(unit * 0.26), round(unit * 0.17)
    x = round(cx - (emblem.width + space + name.width) / 2)
    y = round(cy - (name.height + between + slogan.height) / 2)
    halo = Image.new("RGBA", image.size, (150, 110, 255, 0))
    halo.paste((150, 110, 255, 255), (x, cy - unit // 2), emblem.getchannel("A"))
    halo.putalpha(halo.getchannel("A").filter(ImageFilter.GaussianBlur(unit / 9)).point(lambda a: int(a * 0.5)))
    image.alpha_composite(halo)
    image.alpha_composite(emblem, (x, cy - unit // 2))
    image.alpha_composite(name, (x + emblem.width + space, y))
    image.alpha_composite(slogan, (x + emblem.width + space, y + name.height + between))
    image.convert("RGB").save(path, optimize=True)
    print(os.path.basename(path), (width, height), "marca de", (x, cy - unit // 2), "a", (x + emblem.width + space + name.width, cy + unit // 2), os.path.getsize(path) // 1024, "KB")


if __name__ == "__main__":
    folder = os.path.join(ROOT, "docs", "branding")
    os.makedirs(folder, exist_ok=True)
    for language in SLOGAN:
        banner(2560, 1440, 330, (1280, 720), language, os.path.join(folder, f"prism-youtube-{language}.png"))
        # Algo a la derecha y arriba, lejos de la foto de perfil
        banner(1500, 500, 220, (830, 235), language, os.path.join(folder, f"prism-x-{language}.png"))
