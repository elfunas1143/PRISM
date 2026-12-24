"""Draws the PRISM emblem ("Prisma infinito"): a hexagonal frame around an isometric cube, joined by three struts,
with a lavender-to-violet gradient. Writes the PNG the start screen embeds and the program's icon.

    python tools/branding/make_prism_logo.py

Output: src/ProjectLauncher/Branding/prism-emblem.png (1024 px, transparent) and src/ProjectLauncher/prism.ico (16-256 px; outside Branding, which is left out of the export).
"""
import math
import pathlib

from PIL import Image, ImageDraw, ImageFilter

ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT = ROOT / "src" / "ProjectLauncher" / "Branding"
SIZE = 1024
SCALE = 4  # supersampling, for smooth edges

LIGHT = (228, 214, 255)   # upper left
DEEP = (122, 78, 224)     # lower right
INNER_LIGHT = (206, 186, 255)
INNER_DEEP = (104, 64, 214)


def hexagon(cx, cy, radius):
    """Pointy-top hexagon: vertices at 90, 30, -30, -90, -150 and 150 degrees (y grows downwards)."""
    return [(cx + radius * math.cos(math.radians(a)), cy - radius * math.sin(math.radians(a)))
            for a in (90, 30, -30, -90, -150, 150)]


def stroke(draw, points, width, closed=False):
    """A polyline with round joins and caps."""
    sequence = points + [points[0]] if closed else points
    for a, b in zip(sequence, sequence[1:]):
        draw.line([a, b], fill=255, width=int(width))
    for x, y in sequence:
        r = width / 2
        draw.ellipse([x - r, y - r, x + r, y + r], fill=255)


def gradient(size, start, end):
    """A diagonal gradient from the upper left to the lower right."""
    small = Image.new("RGB", (256, 256))
    pixels = small.load()
    for y in range(256):
        for x in range(256):
            t = min(1.0, max(0.0, (x + y) / 510))
            pixels[x, y] = tuple(round(s + (e - s) * t) for s, e in zip(start, end))
    return small.resize((size, size), Image.BICUBIC)


def emblem(size):
    big = size * SCALE
    c = big / 2
    outer_r = big * 0.46
    inner_r = outer_r * 0.50
    outer_w = outer_r * 0.13
    inner_w = outer_r * 0.055
    strut_w = outer_r * 0.06
    # The frame sits a little inside its radius so the stroke stays within the picture.
    frame = hexagon(c, c, outer_r - outer_w / 2)
    cube = hexagon(c, c, inner_r)

    outer_mask = Image.new("L", (big, big), 0)
    stroke(ImageDraw.Draw(outer_mask), frame, outer_w, closed=True)
    inner_mask = Image.new("L", (big, big), 0)
    d = ImageDraw.Draw(inner_mask)
    stroke(d, cube, inner_w, closed=True)
    # The visible top face: the centre joined to the upper left, upper right and bottom vertices.
    for i in (5, 1, 3):
        stroke(d, [(c, c), cube[i]], inner_w)
    # Struts from the cube to the frame, the "infinite" depth of the prism.
    for i in (5, 1, 3):
        stroke(d, [cube[i], frame[i]], strut_w)

    picture = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    picture.paste(gradient(big, INNER_LIGHT, INNER_DEEP), (0, 0), inner_mask)
    picture.paste(gradient(big, LIGHT, DEEP), (0, 0), outer_mask)
    picture = picture.resize((size, size), Image.LANCZOS)

    # A soft violet glow behind the strokes.
    glow_alpha = picture.getchannel("A").filter(ImageFilter.GaussianBlur(size * 0.03)).point(lambda a: int(a * 0.45))
    glow = Image.new("RGBA", (size, size), (140, 96, 240, 0))
    glow.putalpha(glow_alpha)
    return Image.alpha_composite(glow, picture)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    emblem(SIZE).save(OUT / "prism-emblem.png", optimize=True)
    # The icon: the emblem on a dark rounded square, so it reads on light and dark taskbars.
    icon = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    ImageDraw.Draw(icon).rounded_rectangle([0, 0, 255, 255], radius=56, fill=(20, 18, 31, 255))
    mark = emblem(512).resize((216, 216), Image.LANCZOS)
    icon.alpha_composite(mark, (20, 20))
    icon.save(OUT.parent / "prism.ico", sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
    icon.save(OUT / "prism-icon.png")
    print("written", OUT)


if __name__ == "__main__":
    main()
