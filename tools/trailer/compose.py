"""Monta el tráiler: corta las tomas de scripts/Trailer.ps1 al ritmo de music.py y añade rótulos y transiciones.

python compose.py --takes DIR --music WAV --art DIR --language es --output MP4 [--still 12.5,30 --stills DIR]
Un compás dura 2 s y un pulso 0,5 s: todos los tiempos de SCENES caen sobre pulsos.
"""
import argparse
import glob
import math
import os
import re
import subprocess
import tempfile
from concurrent.futures import ProcessPoolExecutor

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

W, H, FPS = 1920, 1080, 60
SCORE, TOTAL = 82.0, 89.0  # la música acaba en SCORE; después, el logo a solas con la voz lejana
VOICE = SCORE + 1.3
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
BACK = (30, 17, 19)  # BGR, el violeta oscuro de la marca (#13111E)
FONT = os.path.join(ROOT, "src/ProjectLauncher/Fonts/MPLUS1p-%s.ttf")

TEXT = {
    "es": dict(
        a="Todos tus juegos.", b="Toda tu música.", c="En un solo lugar.", slogan="UNA COLECCIÓN. MUCHOS MUNDOS.",
        three="Tres formas de ver tu colección", names=("Cuadrícula", "Librero", "XMB"),
        grid=("Cuadrícula", "Tu colección, de un vistazo"), layouts=("Cuatro distribuciones", "Elige la tuya"),
        colours=("A tu gusto", "Colores, fondos y widgets"),
        shelf=("Librero", "Tus juegos en una habitación 3D"), tv=("Con su televisor", "Para ver los tráileres de tus juegos"),
        rooms=("Decórala a tu manera", "Muebles, luces y recuerdos"),
        xmb=("XMB", "Como en las consolas de siempre"), bar=("Todo a un botón", "Juegos, música y vídeos"),
        library=("Tu biblioteca de juegos", "Steam, Epic, emuladores y más"), sheet=("Una ficha para cada juego", "Horas, valoración, imágenes y manual"),
        case=("Cajas en 3D", "Gíralas, ábrelas y saca el disco"),
        music=("Tu biblioteca de música", "Álbumes, playlists y bandas sonoras"), vinyl=("Ponla en la tornamesa", "Tus discos, en vinilo"),
        visual=("Mírala sonar", "Ocho visualizadores"), panel=("Siempre a mano", "Sin salir de tus juegos"),
        stats=("Tus estadísticas", "Cuánto juegas y a qué"), profiles=("Un perfil para cada uno", "Con 500 avatares para elegir"),
        end="Ya disponible para Windows 10 y 11"),
    "en": dict(
        a="All your games.", b="All your music.", c="All in one place.", slogan="ONE COLLECTION. MANY WORLDS.",
        three="Three ways to see your collection", names=("Grid", "Shelf", "XMB"),
        grid=("Grid", "Your collection at a glance"), layouts=("Four layouts", "Pick yours"),
        colours=("Make it yours", "Colours, backgrounds and widgets"),
        shelf=("Shelf", "Your games in a 3D room"), tv=("With its own TV", "To watch your games' trailers"),
        rooms=("Decorate it your way", "Furniture, lights and keepsakes"),
        xmb=("XMB", "Just like the classic consoles"), bar=("One button away", "Games, music and videos"),
        library=("Your game library", "Steam, Epic, emulators and more"), sheet=("A page for every game", "Hours, rating, pictures and manual"),
        case=("Cases in 3D", "Turn them, open them, take the disc out"),
        music=("Your music library", "Albums, playlists and soundtracks"), vinyl=("Put it on the turntable", "Your records, on vinyl"),
        visual=("Watch it play", "Eight visualizers"), panel=("Always at hand", "Without leaving your games"),
        stats=("Your statistics", "What you play, and how much"), profiles=("A profile for everyone", "With 500 avatars to choose from"),
        end="Available now for Windows 10 and 11"),
}


# --- Utilidades --------------------------------------------------------------
def clamp(x):
    return max(0.0, min(1.0, x))


def out(x):
    return 1 - (1 - clamp(x)) ** 4


def smooth(x):
    x = clamp(x)
    return x * x * (3 - 2 * x)


def lerp(a, b, p):
    return a + (b - a) * p


def over(frame, layer, x, y, alpha=1.0):
    """Pone una capa BGRA premultiplicada en (x, y), recortada al cuadro."""
    x, y = int(round(x)), int(round(y))
    h, w = layer.shape[:2]
    x0, y0, x1, y1 = max(0, x), max(0, y), min(W, x + w), min(H, y + h)
    if x0 >= x1 or y0 >= y1 or alpha <= 0:
        return
    part = layer[y0 - y : y1 - y, x0 - x : x1 - x].astype(np.float32) * alpha
    room = frame[y0:y1, x0:x1]
    room[:] = np.clip(part[..., :3] + room * (1 - part[..., 3:] / 255), 0, 255).astype(np.uint8)


def premultiplied(image):
    a = np.array(image.convert("RGBA"), dtype=np.float32)
    a[..., :3] *= a[..., 3:] / 255
    return a[..., [2, 1, 0, 3]].astype(np.uint8)


def text(value, size, colour=(255, 255, 255), weight="Medium", bold=0, tracking=0, glow=0):
    font = ImageFont.truetype(FONT % weight, size)
    width = sum(font.getlength(c) + tracking for c in value) if tracking else font.getlength(value)
    pad = 24 + glow * 3
    image = Image.new("RGBA", (int(width) + pad * 2, int(size * 1.5) + pad * 2), (*colour, 0))
    draw = ImageDraw.Draw(image)
    if tracking:
        x = pad
        for c in value:
            draw.text((x, pad), c, font=font, fill=(*colour, 255), stroke_width=bold, stroke_fill=(*colour, 255))
            x += font.getlength(c) + tracking
    else:
        draw.text((pad, pad), value, font=font, fill=(*colour, 255), stroke_width=bold, stroke_fill=(*colour, 255))
    layer = premultiplied(image)
    if glow:
        halo = cv2.GaussianBlur(layer, (0, 0), glow).astype(np.float32) * np.array([1.0, 0.45, 0.6, 0.35])
        solid = layer.astype(np.float32)
        layer = np.clip(solid + halo * (1 - solid[..., 3:] / 255), 0, 255).astype(np.uint8)
    return layer


class Studio:
    def __init__(self, opts):
        self.o, self.t = opts, TEXT[opts.language]
        self.marks, self.files, self.cache = {}, {}, {}
        for log in glob.glob(os.path.join(opts.takes, "*.log")):
            part = os.path.splitext(os.path.basename(log))[0]
            for name, frame in re.findall(r"TRAILER_MARK (\S+) (\d+)", open(log, encoding="utf8", errors="replace").read()):
                if name != "end":
                    self.marks[name] = (part, int(frame))
        self.layers = {}
        yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
        d = np.hypot((xx - W / 2) / W, (yy - H * 0.45) / H)
        glow = np.clip(1 - d * 1.7, 0, 1)[..., None] ** 1.6
        self.ground = (np.array(BACK, np.float32) + glow * np.array([92, 38, 58], np.float32)).clip(0, 255).astype(np.uint8)
        self.shade = np.zeros((H, W, 4), np.uint8)
        # Casi opaco bajo el rótulo, para que no se mezcle con los textos del programa, y libre a la derecha
        rise, side = np.clip((yy - H * 0.64) / (H * 0.12), 0, 1), np.clip((1180 - xx) / 620, 0, 1)
        fall = np.maximum(rise * rise * (3 - 2 * rise) * side * side * (3 - 2 * side), 0.55 * np.clip((yy - H * 0.7) / (H * 0.3), 0, 1))
        self.shade[..., 3] = (fall * 246).astype(np.uint8)
        self.shade[..., 0], self.shade[..., 1], self.shade[..., 2] = (fall * 20).astype(np.uint8), (fall * 8).astype(np.uint8), (fall * 11).astype(np.uint8)
        emblem = Image.open(os.path.join(ROOT, "src/ProjectLauncher/Branding/prism-emblem.png")).convert("RGBA")
        emblem = emblem.crop(emblem.getbbox())
        self.emblem = premultiplied(emblem.resize((int(emblem.width * 430 / emblem.height), 430), Image.LANCZOS))
        self.covers = []
        for folder in sorted(glob.glob(os.path.join(opts.art, "*"))):
            title = os.path.join(folder, "title.txt")
            if os.path.exists(title) and open(title, encoding="utf-8-sig").read().strip() not in ("Dead Cells", "Valheim"):
                self.covers.append(cv2.imread(os.path.join(folder, "capsule.jpg")))
        self.games = len(self.covers)
        self.covers += [self.album(n, *colours) for n, colours in enumerate((("1b2a5c", "f4c95d"), ("7a2e3b", "f0e2c8"), ("14532d", "d9f26b"), ("40307a", "ff8fb1"),
                                                                            ("b45309", "fbe3a2"), ("134e5e", "7fe0e8"), ("3b0764", "ffd36e"), ("1e3a8a", "c8d2e0")))]
        rng = np.random.default_rng(11)
        # Portadas repartidas en una rejilla con azar, a distintas distancias
        places = [(c, r) for c in range(7) for r in range(4)]
        rng.shuffle(places)
        self.spread = [((c + 0.5 + rng.uniform(-0.25, 0.25)) / 7 * 2.3 - 1.15, (r + 0.5 + rng.uniform(-0.25, 0.25)) / 4 * 2.2 - 1.1, rng.uniform(0.75, 1.7), rng.uniform(-14, 14)) for c, r in places][: self.games]
        # Los discos entran con «Toda tu música», por delante de los juegos
        self.spread += [(x, y, z, rng.uniform(-12, 12)) for x, y, z in ((-0.80, -0.55, 1.5), (-0.28, 0.72, 1.45), (0.30, -0.72, 1.4), (0.80, 0.50, 1.6), (-0.72, 0.66, 1.25), (0.74, -0.42, 1.2), (-0.26, -0.74, 1.25), (0.30, 0.70, 1.3))]

    @staticmethod
    def album(index, back, front):
        """La misma portada inventada que dibuja ImportReadmeRecords."""
        dark, light = (np.array([int(c[i : i + 2], 16) for i in (4, 2, 0)], np.float32) for c in (back, front))
        y, x = np.mgrid[0:480, 0:480].astype(np.float32)
        wave = 300 + index * 9 + 26 * np.sin(x / (38 + index * 6)) + 12 * np.sin(x / 17 + index)
        sun = (x - 170 - index * 18) ** 2 + (y - 190) ** 2 < 9500
        mix = np.where(y > wave, 1 - np.clip((y - wave) / 190, 0, 0.85), np.where(sun, 1, y / 1500))[..., None]
        return (dark + (light - dark) * mix).astype(np.uint8)

    def layer(self, key, make):
        if key not in self.layers:
            self.layers[key] = make()
        return self.layers[key]

    def clip(self, mark, t):
        """Fotograma de una toma, t segundos después de su marca."""
        part, start = self.marks[mark]
        if part not in self.files:
            self.files[part] = [cv2.VideoCapture(os.path.join(self.o.takes, part + ".avi")), -1, None]
        take = self.files[part]
        want = max(0, start + int(round(t * FPS)))
        if want != take[1]:
            if want != take[1] + 1:
                take[0].set(cv2.CAP_PROP_POS_FRAMES, want)
            ok, image = take[0].read()
            if not ok:
                raise RuntimeError(f"{part}.avi no tiene el fotograma {want} ({mark} + {t:.2f} s)")
            take[1], take[2] = want, image
        return take[2]

    # --- Piezas ---
    def caption(self, frame, key, t, length):
        """Rótulo inferior: barra violeta, título y frase; entra deslizándose y sale con un fundido."""
        title, line = self.t[key]
        gone = 1 - smooth((t - length + 0.3) / 0.25)
        over(frame, self.shade, 0, 0, smooth(t / 0.3) * gone)
        big = self.layer(("cap", title), lambda: text(title, 78, bold=1))
        small = self.layer(("cap", line), lambda: text(line, 40, (217, 206, 255), "Regular"))
        bar = int(136 * out(t / 0.4))
        if bar and gone > 0.02:
            cv2.rectangle(frame, (92, 990 - bar), (99, 990), tuple(int(lerp(b, c, gone)) for b, c in zip((30, 17, 19), (255, 120, 155))), -1)
        over(frame, big, 102 - 70 * (1 - out((t - 0.05) / 0.45)), 814, smooth((t - 0.05) / 0.25) * gone)
        over(frame, small, 104 - 70 * (1 - out((t - 0.15) / 0.45)), 908, smooth((t - 0.15) / 0.25) * gone)

    def zoom(self, image, z, fx=0.5, fy=0.5):
        if z <= 1.0005:
            return image.copy()
        m = np.float32([[z, 0, (W - W * z) * fx], [0, z, (H - H * z) * fy]])
        return cv2.warpAffine(image, m, (W, H), flags=cv2.INTER_LINEAR)

    def window(self, frame, image, cx, cy, scale, yaw=0.0, pitch=0.0, alpha=1.0, radius=26):
        """La imagen como una ventana flotante con perspectiva, esquinas redondas y sombra."""
        h, w = image.shape[:2]
        pts = np.float32([[-w / 2, -h / 2], [w / 2, -h / 2], [w / 2, h / 2], [-w / 2, h / 2]]) * scale
        y, p, focal = math.radians(yaw), math.radians(pitch), 2200.0
        quad = []
        for px, py in pts:
            X, Z = px * math.cos(y), px * math.sin(y)
            Y, Z = py * math.cos(p) - Z * math.sin(p), py * math.sin(p) + Z * math.cos(p)
            k = focal / (focal + Z)
            quad.append((cx + X * k, cy + Y * k))
        m = cv2.getPerspectiveTransform(np.float32([[0, 0], [w, 0], [w, h], [0, h]]), np.float32(quad))

        def shape():
            mask = np.zeros((h, w), np.uint8)
            cv2.rectangle(mask, (radius, 0), (w - radius, h), 255, -1)
            cv2.rectangle(mask, (0, radius), (w, h - radius), 255, -1)
            for a in (radius, w - radius - 1):
                for b in (radius, h - radius - 1):
                    cv2.circle(mask, (a, b), radius, 255, -1, cv2.LINE_AA)
            return mask

        mask = cv2.warpPerspective(self.layer(("mask", w, h, radius), shape), m, (W, H), flags=cv2.INTER_LINEAR)
        small = cv2.resize(mask, (W // 8, H // 8), interpolation=cv2.INTER_AREA)
        soft = cv2.resize(cv2.GaussianBlur(small, (0, 0), 5), (W, H))
        soft = np.roll(soft, 26, axis=0).astype(np.float32)[..., None] * (0.55 * alpha / 255)
        warped = cv2.warpPerspective(image, m, (W, H), flags=cv2.INTER_AREA if scale < 0.6 else cv2.INTER_LINEAR)
        a = mask.astype(np.float32)[..., None] * (alpha / 255)
        frame[:] = (frame * (1 - soft) * (1 - a) + warped * a).astype(np.uint8)

    def backdrop(self, t):
        """Fondo violeta con las aristas del prisma girando despacio."""
        frame = self.ground.copy()
        lines = np.zeros((H // 2, W // 2), np.uint8)
        for n in range(4):
            r = (240 + n * 170 + (t * 22) % 170)
            turn = t * 0.10 + n * 0.16
            pts = np.array([[W / 4 + r * math.cos(turn + k * math.pi / 3) * 0.9, H / 4 + r * math.sin(turn + k * math.pi / 3) * 0.9] for k in range(6)])
            cv2.polylines(lines, [(pts * 16).astype(np.int32)], True, 90 - n * 18, 1, cv2.LINE_AA, 4)
        lines = cv2.resize(lines, (W, H)).astype(np.float32)[..., None] / 255
        return np.clip(frame + lines * np.array([150, 80, 105]), 0, 255).astype(np.uint8)

    def heading(self, frame, value, y, t, length, size=92, colour=(255, 255, 255)):
        layer = self.layer(("head", value, size), lambda: text(value, size, colour, bold=1, glow=16))
        gone = 1 - smooth((t - length + 0.3) / 0.25)
        k = lerp(1.12, 1.0, out(t / 0.7)) + 0.012 * t
        h, w = layer.shape[:2]
        shown = cv2.resize(layer, (int(w * k), int(h * k)), interpolation=cv2.INTER_LINEAR)
        over(frame, shown, W / 2 - w * k / 2, y - h * k / 2, smooth(t / 0.3) * gone)

    # --- Escenas: reciben el tiempo desde su inicio y su duración ---
    def intro(self, t, length):
        """Las portadas flotan repartidas; al final se juntan en el centro."""
        frame = self.backdrop(t)
        pull = clamp((t - 5.2) / 2.7) ** 2.6
        for n in sorted(range(len(self.covers)), key=lambda i: (i >= self.games, self.spread[i][2])):
            x, y, z, tilt = self.spread[n]
            born = smooth((t - 0.15 - (n % 9) * 0.13) / 0.7) if n < self.games else smooth((t - 2.2 - (n - self.games) * 0.07) / 0.35)
            if born <= 0:
                continue
            drift = 1 + 0.035 * t * z
            r = pull * (2.4 + z)
            px, py = x * drift * (1 - pull), y * drift * (1 - pull)
            px, py = px * math.cos(r) - py * math.sin(r) * H / W, py * math.cos(r) + px * math.sin(r) * W / H * 0.6
            scale = 0.42 * z * drift * (1 - 0.92 * pull)
            cover = self.layer(("cover", n), lambda n=n: self.cover(n))
            h, w = cover.shape[:2]
            m = cv2.getRotationMatrix2D((w / 2, h / 2), tilt + 200 * pull * (1 if n % 2 else -1), scale)
            size = int(max(w, h) * scale * 1.45) + 2
            m[0, 2] += size / 2 - w / 2
            m[1, 2] += size / 2 - h / 2
            shown = cv2.warpAffine(cover, m, (size, size), flags=cv2.INTER_AREA if scale < 0.5 else cv2.INTER_LINEAR)
            dim = 0.30 + 0.45 * clamp((z - 0.7) / 0.9) if n < self.games else 0.85
            shown = (shown.astype(np.float32) * np.array([dim + 0.4 * pull] * 3 + [1])).clip(0, 255).astype(np.uint8)
            over(frame, shown, W / 2 + px * W / 2 - size / 2, H / 2 + py * H / 2 - size / 2, born)
        for key, start, end in (("a", 0.5, 2.25), ("b", 2.25, 4.0), ("c", 4.0, 6.9)):
            if start <= t < end:
                veil = smooth((t - 0.5) / 0.4) * (1 - smooth((t - 6.4) / 0.4))
                over(frame, self.layer("veil", self.veil), 0, 0, veil)
                self.heading(frame, self.t[key], H / 2, t - start, end - start, 118)
        light = clamp((t - 6.6) / 1.4) ** 3
        if light:
            glow = self.layer("light", self.light)
            frame = np.clip(frame + glow * (light * 1.5), 0, 255).astype(np.uint8)
        return frame

    def cover(self, n):
        image = Image.fromarray(cv2.cvtColor(self.covers[n], cv2.COLOR_BGR2RGB)).resize((600, 900 if n < self.games else 600), Image.LANCZOS).convert("RGBA")
        mask = Image.new("L", image.size, 0)
        ImageDraw.Draw(mask).rounded_rectangle((3, 3, 596, image.height - 4), 26, fill=255)
        image.putalpha(mask)
        return premultiplied(image)

    def veil(self):
        yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
        a = np.exp(-(((xx - W / 2) / 760) ** 2 + ((yy - H / 2) / 190) ** 2) ** 1.2) * 0.80
        return np.dstack([a * BACK[0], a * BACK[1], a * BACK[2], a * 255]).astype(np.uint8)

    def light(self):
        yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
        d = np.hypot(xx - W / 2, yy - H / 2)
        g = np.exp(-d / 130) + 0.45 * np.exp(-d / 420)
        return (g[..., None] * np.array([255, 205, 225], np.float32)).astype(np.float32)

    def logo(self, t, length, closing=False):
        frame = self.backdrop(t + 3)
        k = lerp(1.28, 1.0, out(t / 0.9)) + 0.006 * t
        h, w = self.emblem.shape[:2]
        up = 60 if closing else 0
        shown = cv2.resize(self.emblem, (int(w * k), int(h * k)), interpolation=cv2.INTER_LINEAR)
        glow = self.layer("light", self.light)
        frame = np.clip(frame + np.roll(glow, -190 - up, axis=0) * (0.16 + 0.55 * math.exp(-t * 2.2)), 0, 255).astype(np.uint8)
        over(frame, shown, W / 2 - w * k / 2, 355 - up - h * k / 2)
        spread = out((t - 0.15) / 0.9)
        x = W / 2 - 2 * 205 * lerp(0.72, 1, spread)
        for c in "PRISM":
            letter = self.layer(("letter", c), lambda c=c: text(c, 150, (243, 236, 255), bold=3))
            over(frame, letter, x - letter.shape[1] / 2, 610 - up, smooth((t - 0.15) / 0.4))
            x += 205 * lerp(0.72, 1, spread)
        slogan = self.layer("slogan", lambda: text(self.t["slogan"], 36, (185, 166, 255), tracking=11))
        over(frame, slogan, W / 2 - slogan.shape[1] / 2 + 5, 818 - up, smooth((t - 0.8) / 0.5))
        if closing:
            end = self.layer("end", lambda: text(self.t["end"], 40, (255, 255, 255)))
            p = smooth((t - 2) / 0.5)
            over(frame, end, W / 2 - end.shape[1] / 2, 905 + 16 * (1 - p), p)
        else:
            frame = self.push(frame, t, length)
        return frame

    def farewell(self, t, length):
        """Remate tras la música: el logo repite su animación en la oscuridad, con destellos al compás de la voz."""
        frame = (self.backdrop(t + 20) * 0.45).astype(np.uint8)
        e = t - 0.6
        if e > 0:
            glow = np.roll(self.layer("light", self.light), -110, axis=0)
            beat = sum(math.exp(-(t - at) * 3) * (1 - math.exp(-(t - at) * 25)) for at in (1.4, 1.9) if t > at)
            frame = np.clip(frame + glow * (0.10 + 0.40 * math.exp(-e * 2.2) + 0.35 * beat), 0, 255).astype(np.uint8)
            k = lerp(1.28, 1.0, out(e / 0.9)) * 0.92 + 0.008 * e
            h, w = self.emblem.shape[:2]
            shown = cv2.resize(self.emblem, (int(w * k), int(h * k)), interpolation=cv2.INTER_LINEAR)
            over(frame, shown, W / 2 - w * k / 2, 430 - h * k / 2, smooth(e / 0.5))
            spread = out((e - 0.15) / 0.9)
            x = W / 2 - 2 * 205 * lerp(0.72, 1, spread)
            for c in "PRISM":
                letter = self.layer(("letter", c), lambda c=c: text(c, 150, (243, 236, 255), bold=3))
                over(frame, letter, x - letter.shape[1] / 2, 670, smooth((e - 0.15) / 0.4))
                x += 205 * lerp(0.72, 1, spread)
            # Destellos en el emblema: dos grandes con cada «kira» y otros más pequeños con los ecos
            for at, sx, sy, size in ((1.4, 150, -150, 150), (1.9, -165, -40, 125), (2.5, 105, 130, 80), (3.0, -95, -175, 64), (3.6, 200, 25, 48), (4.2, -190, 120, 36)):
                p = (t - at) / 0.75
                if 0 < p < 1:
                    self.spark(frame, W / 2 + sx, 430 + sy, size * math.sin(math.pi * p ** 0.6), p * 0.5)
        return frame

    def spark(self, frame, x, y, size, turn):
        if size < 3:
            return
        n = int(size) + 2
        yy, xx = np.mgrid[-n : n + 1, -n : n + 1].astype(np.float32) / size
        c, d = math.cos(turn), math.sin(turn)
        u, v = np.abs(xx * c - yy * d), np.abs(xx * d + yy * c)
        star = np.clip(1.15 - (np.sqrt(u) + np.sqrt(v)), 0, 1) * 2.4 + 0.35 * np.exp(-(xx**2 + yy**2) * 9)
        a = np.clip(star, 0, 1) * 255
        over(frame, np.dstack([a, a * 0.93, a * 0.97, a]).astype(np.uint8), x - n, y - n)

    def push(self, frame, t, length):
        """Los últimos instantes de una escena se acercan de golpe hacia el corte."""
        p = clamp((t - length + 0.25) / 0.25) ** 2
        return self.zoom(frame, 1 + 0.35 * p) if p > 0 else frame

    def three(self, t, length):
        frame = self.backdrop(t)
        self.heading(frame, self.t["three"], 128, t, 9, 72)
        for n, (mark, at) in enumerate((("grid-walk", 0.4), ("shelf-living", 0.2), ("xmb-presentation", 0))):
            p = out((t - n * 0.5 + 0.02) / 0.6)
            if p <= 0:
                continue
            image = cv2.resize(self.clip(mark, at + t), (1280, 720), interpolation=cv2.INTER_AREA)
            x = W / 2 + (n - 1) * 610
            self.window(frame, image, x, 560 + 420 * (1 - p), 0.45, yaw=(1 - n) * 16, alpha=smooth(p * 1.6), radius=22)
            name = self.layer(("name", n), lambda n=n: text(self.t["names"][n], 50, (230, 220, 255)))
            over(frame, name, x - name.shape[1] / 2, 760, smooth((t - n * 0.5 - 0.15) / 0.3))
        return self.push(frame, t, length)

    def arrive(self, mark, at, t, z=(1.0, 1.04), focus=(0.5, 0.5), yaw=18.0, settle=0.95, speed=1.0, length=1.0):
        """La toma llega como ventana inclinada y se abre hasta llenar el cuadro."""
        image = self.clip(mark, at + t * speed)
        p = out(t / settle)
        if p > 0.9985:
            return self.zoom(image, lerp(*z, clamp((t - settle) / max(0.1, length - settle))), *focus)
        frame = self.backdrop(t)
        self.window(frame, image, W / 2 + 90 * (1 - p) * (1 if yaw > 0 else -1), H / 2 + 50 * (1 - p), lerp(0.62, z[0] + 0.0, p), yaw=yaw * (1 - p), pitch=7 * (1 - p), radius=26 if p < 0.97 else 2)
        return frame

    def full(self, mark, at, t, length, z=(1.0, 1.05), focus=(0.5, 0.5), speed=1.0, punch=0.06):
        """La toma a pantalla completa, con un golpe corto de acercamiento al entrar."""
        k = lerp(z[0], z[1], clamp(t / length)) + punch * (1 - out(t / 0.35))
        return self.zoom(self.clip(mark, at + t * speed), k, *focus)


# --- Guion: inicio, fin, dibujo y rótulo (clave, inicio, fin) ----------------
def script(s):
    a, f = s.arrive, s.full
    tv, pace = [float(x) for x in (s.o.tv + ",1").split(",")[:2]]
    return [
        (0, 8, s.intro),
        (8, 12, s.logo),
        (12, 14, s.three),
        # Cuadrícula
        (14, 18, lambda t, d: a("grid-walk", 0.1, t, length=d)),
        (18, 19, lambda t, d: f("grid-Full", 0.35, t, d)),
        (19, 20, lambda t, d: f("grid-Panel", 0.0, t, d)),
        (20, 21, lambda t, d: f("grid-Handheld", 0.0, t, d)),
        (21, 21.5, lambda t, d: f("grid-theme0", 0, t, d)),
        (21.5, 22, lambda t, d: f("grid-theme2", 0, t, d)),
        (22, 24, lambda t, d: f("grid-widgets", 0.2, t, d, z=(1.05, 1.16), focus=(0.35, 0.3))),
        # Librero
        (24, 27, lambda t, d: a("shelf-study", 0.1, t, yaw=-18, length=d)),
        (27, 29, lambda t, d: f("shelf-walk", 0.3, t, d)),
        (29, 32, lambda t, d: f("shelf-tv", tv, t, d, speed=pace)),
        (32, 33, lambda t, d: f("shelf-study", 2.2, t, d)),
        (33, 34, lambda t, d: f("shelf-living", 0.3, t, d)),
        (34, 36, lambda t, d: f("shelf-night", 0.3, t, d, z=(1.0, 1.08), focus=(0.2, 0.1))),
        # XMB
        (36, 39, lambda t, d: a("xmb-walk", 0.0, t, length=d)),
        (39, 41, lambda t, d: f("xmb-presentation", 0.2, t, d)),
        (41, 44, lambda t, d: f("xmb-bar", 0.1, t, d)),
        # Biblioteca de juegos
        (44, 48, lambda t, d: a("library-walk", 0.1, t, yaw=-18, length=d)),
        (48, 50, lambda t, d: f("library-game", 0.1, t, d, z=(1.0, 1.06), focus=(0.1, 0.3))),
        (50, 56, lambda t, d: f("case-crash", 0.3, t, d, z=(1.0, 1.08), focus=(0.5, 0.42), speed=1.12)),
        # Biblioteca de música
        (56, 59, lambda t, d: a("music-library", 0.2, t, length=d)),
        (59, 60, lambda t, d: f("music-album", 0.55, t, d)),
        (60, 61, lambda t, d: f("shelf-records", 2.2, t, d)),
        (61, 64, lambda t, d: f("shelf-play", s.o.deck, t, d)),
        (64, 65, lambda t, d: f("xmb-visual2", 0.4, t, d)),
        (65, 66, lambda t, d: f("xmb-visual4", 0.4, t, d)),
        (66, 67, lambda t, d: f("xmb-visual6", 0.4, t, d)),
        (67, 68, lambda t, d: f("music-panel", 0.5, t, d)),
        # Y además
        (68, 70, lambda t, d: f("extra-statistics", 0, t, d)),
        (70, 72, lambda t, d: f("extra-profiles", 0.1, t, d)),
        (72, 72.5, lambda t, d: f("grid-theme1", 0.2, t, d)),
        (72.5, 73, lambda t, d: f("shelf-living", 1.0, t, d)),
        (73, 73.25, lambda t, d: f("xmb-presentation", 1.0, t, d)),
        (73.25, 73.5, lambda t, d: f("case-kratos", 0.0, t, d)),
        (73.5, 73.75, lambda t, d: f("xmb-visual7", 0.5, t, d)),
        (73.75, 74, lambda t, d: f("grid-theme3", 0.2, t, d)),
        (74, 82, lambda t, d: s.logo(t, d, closing=True)),
        (82, 89, s.farewell),
    ]


CAPTIONS = [("grid", 14.6, 18), ("layouts", 18.05, 21), ("colours", 21.05, 24), ("shelf", 24.6, 29), ("tv", 29.05, 32), ("rooms", 32.05, 36),
            ("xmb", 36.6, 41), ("bar", 41.05, 44), ("library", 44.6, 48), ("sheet", 48.05, 50), ("case", 50.05, 56),
            ("music", 56.6, 60), ("vinyl", 60.05, 64), ("visual", 64.05, 67), ("panel", 67.0, 68), ("stats", 68.05, 70), ("profiles", 70.05, 72)]
FLASHES = {8: 1.0, 14: 0.35, 24: 0.35, 36: 0.35, 44: 0.4, 56: 0.6, 68: 0.35, 74: 1.0}


def picture(s, now):
    start, end, draw = next(x for x in s.scenes if x[0] <= now < x[1])
    frame = draw(now - start, end - start)
    for key, a, b in CAPTIONS:
        if a <= now < b:
            s.caption(frame, key, now - a, b - a)
    for at, power in FLASHES.items():
        if 0 <= now - at < 0.7:
            k = power * math.exp(-(now - at) * 7)
            frame = np.clip(frame + (np.array([255, 235, 245], np.float32) - frame) * k, 0, 255).astype(np.uint8)
    end = SCORE if now < SCORE else TOTAL
    dark = min(smooth(now / 0.6), 1 - smooth((now - end + 1.3) / 1.2))
    return frame if dark >= 1 else (frame * dark).astype(np.uint8)


def studio(opts):
    cv2.setNumThreads(1)
    s = Studio(opts)
    s.scenes = script(s)
    return s


def chunk(job):
    opts, first, last, path = job
    s = studio(opts)
    pipe = subprocess.Popen(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-f", "rawvideo", "-pix_fmt", "bgr24", "-s", f"{W}x{H}", "-r", str(FPS), "-i", "-",
                             "-vf", "scale=out_color_matrix=bt709:out_range=tv", "-c:v", "libx264", "-preset", "fast", "-crf", "17", "-pix_fmt", "yuv420p",
                             "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-threads", "2", path], stdin=subprocess.PIPE)
    for n in range(first, last):
        pipe.stdin.write(picture(s, n / FPS).tobytes())
    pipe.stdin.close()
    if pipe.wait():
        raise RuntimeError("ffmpeg falló")
    return path


def sound(opts):
    """Filtros de audio: la música a volumen de emisión y, si la hay, la voz del remate, lejana y con eco."""
    score = f"[1:a]loudnorm=I=-14:TP=-1.2:LRA=9,aresample=48000,apad=whole_dur={TOTAL}[score]"
    if not opts.voice:
        return score + ";[score]anull[mix]"
    cut = "atrim={}:{},asetpts=PTS-STARTPTS,".format(*opts.voice_cut.split(",")) if opts.voice_cut else ""
    ms = int(VOICE * 1000)
    # Sin graves ni agudos y con muchas reflexiones cortas suena lejos; las repeticiones de medio segundo son el eco
    return (score + f";[2:a]{cut}aresample=48000,aformat=channel_layouts=mono,loudnorm=I=-20:TP=-3,aresample=48000,afade=t=in:d=0.03,apad=pad_dur=4,"
            "highpass=f=320,lowpass=f=3000,aecho=0.8:0.7:23|41|67|97|131:0.42|0.36|0.30|0.24|0.18,"
            "aecho=0.75:0.8:500|1000|1500|2000:0.5|0.32|0.2|0.12,asplit[l][r];[r]adelay=17,lowpass=f=2400[r2];"
            f"[l][r2]join=inputs=2:channel_layout=stereo,volume=1.4,adelay={ms}|{ms},apad=whole_dur={TOTAL}[voice];"
            f"[score][voice]amix=inputs=2:normalize=0,alimiter=limit=0.87:level=0,afade=t=out:st={TOTAL - 1}:d=1[mix]")


def finish(opts, *video):
    """Une la imagen con el sonido; escribe aparte y sustituye al final, para no perder el vídeo si algo falla."""
    voice = ["-i", opts.voice] if opts.voice else []
    part = opts.output + ".part.mp4"
    subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", *video, "-i", opts.music, *voice, "-filter_complex", sound(opts), "-map", "0:v", "-map", "[mix]",
                    "-c:v", "copy", "-ar", "48000", "-c:a", "aac", "-b:a", "256k", "-t", str(TOTAL), "-movflags", "+faststart", part], check=True)
    os.replace(part, opts.output)


def main():
    p = argparse.ArgumentParser()
    for name in ("takes", "music", "art", "output"):
        p.add_argument("--" + name)
    p.add_argument("--language", default="es", choices=TEXT)
    p.add_argument("--tv", default="5.2", help="segundo de la toma del televisor en que ya se ve el vídeo y, tras una coma, la velocidad")
    p.add_argument("--deck", type=float, default=2.5, help="segundo de la toma de la tornamesa en que empieza")
    p.add_argument("--voice", default="", help="voz del remate final; se le añade el eco")
    p.add_argument("--voice-cut", default="", help="trozo de esa voz, en segundos: 12.4,13.8")
    p.add_argument("--sound-only", action="store_true", help="cambia solo el sonido de un vídeo ya montado")
    p.add_argument("--still", default="", help="solo estos segundos, como imágenes")
    p.add_argument("--stills", default=".")
    opts = p.parse_args()
    if opts.still:
        s = studio(opts)
        for value in opts.still.split(","):
            cv2.imwrite(os.path.join(opts.stills, f"still-{float(value):06.2f}.jpg"), picture(s, float(value)), [cv2.IMWRITE_JPEG_QUALITY, 90])
        return
    if opts.sound_only:
        finish(opts, "-i", opts.output)
        return
    frames, workers = int(TOTAL * FPS), max(2, min(10, (os.cpu_count() or 4) - 4))
    with tempfile.TemporaryDirectory(dir=os.path.dirname(os.path.abspath(opts.output))) as folder:
        # Trozos pequeños: los procesos se reparten las escenas lentas
        size = 2 * FPS
        jobs = [(opts, a, min(frames, a + size), os.path.join(folder, f"{a:06}.mp4")) for a in range(0, frames, size)]
        with ProcessPoolExecutor(workers) as pool:
            parts = list(pool.map(chunk, jobs))
        listing = os.path.join(folder, "list.txt")
        with open(listing, "w", encoding="utf8") as f:
            f.writelines(f"file '{os.path.basename(x)}'\n" for x in parts)
        finish(opts, "-f", "concat", "-safe", "0", "-i", listing)


if __name__ == "__main__":
    main()
