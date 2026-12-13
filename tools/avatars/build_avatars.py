"""Builds the catalogue of character avatars shipped with Project Launcher.

Reads tools/avatars/sources.json (what each avatar is and where its picture comes from), downloads every picture once
into a cache folder, crops it to a square around the face, saves it as WebP (512 px at most) in avatars/images and
writes avatars/catalog.json, the only file the launcher reads.

    python tools/avatars/build_avatars.py --cache <folder>                 build everything
    python tools/avatars/build_avatars.py --cache <folder> --only a,b      rebuild some avatars
    python tools/avatars/build_avatars.py --cache <folder> --sheet out.png contact sheet of the result, to review it

Needs Pillow, numpy and opencv-python-headless (only on the machine that builds the catalogue; the launcher just reads
the WebP files). The pictures come from public wiki pages through the MediaWiki API: nothing behind a login.
"""
import argparse, hashlib, io, json, os, sys, time, urllib.parse, urllib.request

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
OUT = os.path.join(ROOT, "avatars")
UA = {"User-Agent": "ProjectLauncherAvatarCatalog/1.0 (offline avatar catalogue build script)"}
SIDE = 512
MAX_BYTES = 48 * 1024


def fetch(url, tries=5):
    for attempt in range(tries):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=60) as response:
                return response.read()
        except Exception as error:
            if attempt == tries - 1:
                raise
            # Too many requests: wait longer each time.
            time.sleep((15 if getattr(error, "code", 0) == 429 else 2) * (attempt + 1))


def api(base, **params):
    params.setdefault("format", "json")
    return json.loads(fetch(base + "?" + urllib.parse.urlencode(params)).decode("utf-8-sig"))


def wiki_base(source):
    if "fandom" in source:
        return f"https://{source['fandom']}.fandom.com/api.php", f"https://{source['fandom']}.fandom.com/wiki/"
    base = source["wiki"]
    return base, base.rsplit("/", 2)[0] + "/wiki/" if base.endswith("/w/api.php") else base.rsplit("/", 1)[0] + "/wiki/"


def resolve(source):
    """The picture URL and the page it was taken from."""
    if "url" in source:
        return source["url"], source.get("page", source["url"])
    base, pages = wiki_base(source)
    if "file" in source:
        title = source["file"] if source["file"].startswith("File:") else "File:" + source["file"]
        # Wikimedia asks for its standard thumbnail sizes rather than the originals: 1280 px is plenty for 512.
        sized = {}
        if "wikimedia.org" in base:
            info = next(iter(api(base, action="query", titles=title, prop="imageinfo", iiprop="size")["query"]["pages"].values()))["imageinfo"][0]
            sized = {"iiurlwidth": str(max([250] + [step for step in (330, 500, 960, 1280) if step < info["width"]]))}
        result = api(base, action="query", titles=title, prop="imageinfo", iiprop="url", redirects="1", **sized)
        page = next(iter(result["query"]["pages"].values()))
        if "imageinfo" not in page:
            raise LookupError(f"no file {title}")
        info = page["imageinfo"][0]
        return info.get("thumburl", info["url"]), pages + urllib.parse.quote(title.replace(" ", "_"))
    result = api(base, action="query", titles=source["page"], prop="pageimages", piprop="original", redirects="1")
    page = next(iter(result["query"]["pages"].values()))
    if "original" not in page:
        raise LookupError(f"no picture for page {source['page']}")
    return page["original"]["source"], pages + urllib.parse.quote(page["title"].replace(" ", "_"))


_anime = cv2.CascadeClassifier(os.path.join(HERE, "lbpcascade_animeface.xml"))
_human = cv2.CascadeClassifier(cv2.data.haarcascades + "haarcascade_frontalface_default.xml")


def auto_square(image):
    """A square (left, top, side) around the face: the detected face, else the top of the figure."""
    w, h = image.size
    rgba = np.array(image.convert("RGBA"))
    alpha = rgba[:, :, 3]
    solid = alpha > 24
    if solid.any() and solid.mean() < 0.97:
        ys, xs = np.nonzero(solid)
        bx0, bx1, by0, by1 = xs.min(), xs.max(), ys.min(), ys.max()
    else:
        bx0, bx1, by0, by1 = 0, w - 1, 0, h - 1
    gray = cv2.cvtColor(rgba[:, :, :3], cv2.COLOR_RGB2GRAY)
    gray[~solid] = 255 if solid.any() and solid.mean() < 0.97 else gray[~solid]
    scale = min(1.0, 1400 / max(w, h))
    small = cv2.resize(gray, (int(w * scale), int(h * scale))) if scale < 1 else gray
    small = cv2.equalizeHist(small)
    least = max(24, int(min(small.shape) * 0.06))
    faces = []
    for cascade in (_anime, _human):
        found = cascade.detectMultiScale(small, scaleFactor=1.08, minNeighbors=5, minSize=(least, least))
        if len(found):
            faces = [tuple(v / scale for v in f) for f in found]
            break
    if faces:
        # The biggest face; among similar ones the highest (the character, not a mascot at its feet).
        fx, fy, fw, fh = max(faces, key=lambda f: f[2] * f[3] - f[1] * 0.001)
        side = min(fw * 2.5, w, h)
        cx, cy = fx + fw / 2, fy + fh / 2 + fh * 0.22
    else:
        fig_w, fig_h = bx1 - bx0 + 1, by1 - by0 + 1
        if fig_h > fig_w * 1.25:
            # A standing figure: its head and shoulders, about a third of its height, centred on the top rows.
            side = min(max(fig_h * 0.34, fig_w * 0.55), w, h)
            band = solid[by0:by0 + max(4, int(fig_h * 0.1)), :] if solid.any() else None
            top_xs = np.nonzero(band)[1] if band is not None and band.any() else None
            cx = top_xs.mean() if top_xs is not None and len(top_xs) else (bx0 + bx1) / 2
            cy = by0 + side * 0.46
        else:
            side = min(max(fig_w, fig_h), w, h)
            cx, cy = (bx0 + bx1) / 2, (by0 + by1) / 2
    left = min(max(0, cx - side / 2), w - side)
    top = min(max(0, cy - side / 2), h - side)
    return int(left), int(top), int(side)


def square(image, crop):
    w, h = image.size
    if crop == "full":
        side = min(w, h)
        left, top = (w - side) // 2, (h - side) // 2
    elif crop:
        # [centre x, centre y, side]: fractions of the width, the height and the shorter side.
        side = crop[2] * min(w, h)
        left, top = crop[0] * w - side / 2, crop[1] * h - side / 2
        left, top, side = int(min(max(0, left), max(0, w - side))), int(min(max(0, top), max(0, h - side))), int(min(side, w, h))
    else:
        left, top, side = auto_square(image)
    return image.crop((left, top, left + side, top + side))


def encode(image, pixel):
    side = min(SIDE, image.size[0])
    if pixel:
        side = max(side, min(SIDE, image.size[0] * (SIDE // max(1, image.size[0]))))
    picture = image.resize((side, side), Image.NEAREST if pixel else Image.LANCZOS)
    opaque = picture.mode != "RGBA" or picture.getchannel("A").getextrema()[0] == 255
    if opaque:
        picture = picture.convert("RGB")
    for quality in (85, 80, 76, 72, 68, 64):
        buffer = io.BytesIO()
        picture.save(buffer, "WEBP", quality=quality, method=6, lossless=False, alpha_quality=80)
        if buffer.tell() <= MAX_BYTES:
            break
    if buffer.tell() > MAX_BYTES and side > 384:
        return encode(image.resize((384, 384), Image.LANCZOS), pixel)
    return buffer.getvalue(), side


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--cache", required=True)
    parser.add_argument("--only", default="")
    parser.add_argument("--sheet", default="")
    parser.add_argument("--sheet-from", type=int, default=0)
    parser.add_argument("--sheet-count", type=int, default=60)
    args = parser.parse_args()
    with open(os.path.join(HERE, "sources.json"), encoding="utf-8") as stream:
        sources = json.load(stream)
    os.makedirs(os.path.join(OUT, "images"), exist_ok=True)
    os.makedirs(args.cache, exist_ok=True)
    resolved_path = os.path.join(args.cache, "resolved.json")
    resolved = json.load(open(resolved_path, encoding="utf-8")) if os.path.exists(resolved_path) else {}
    only = set(filter(None, args.only.split(",")))
    if args.sheet:
        return contact_sheet(sources, args)
    ids = [entry["id"] for entry in sources["avatars"]]
    duplicates = {i for i in ids if ids.count(i) > 1}
    if duplicates:
        sys.exit(f"repeated ids: {sorted(duplicates)}")
    problems, digests = [], {}
    chosen = [entry for entry in sources["avatars"] if not only or entry["id"] in only]

    def download(entry):
        """Resolves and downloads one picture (a few at a time, politely)."""
        key = json.dumps(entry["source"], sort_keys=True)
        if key not in resolved:
            resolved[key] = resolve(entry["source"])
        url, _ = resolved[key]
        raw = os.path.join(args.cache, hashlib.sha1(url.encode()).hexdigest()[:16])
        if not os.path.exists(raw):
            data = fetch(url)
            open(raw, "wb").write(data)
        return raw

    from concurrent.futures import ThreadPoolExecutor
    with ThreadPoolExecutor(4) as pool:
        futures = {entry["id"]: pool.submit(download, entry) for entry in chosen}
    json.dump(resolved, open(resolved_path, "w", encoding="utf-8"), indent=1)
    for entry in chosen:
        try:
            raw = futures[entry["id"]].result()
            image = Image.open(raw)
            image.seek(0)
            image = image.convert("RGBA")
            data, side = encode(square(image, entry.get("crop")), entry.get("pixel", False))
            digest = hashlib.sha1(data).hexdigest()
            if digest in digests:
                problems.append(f"{entry['id']}: same picture as {digests[digest]}")
            digests[digest] = entry["id"]
            open(os.path.join(OUT, "images", entry["id"] + ".webp"), "wb").write(data)
            print(f"ok {entry['id']} {image.size[0]}x{image.size[1]} -> {side}px {len(data) // 1024} KB")
        except Exception as error:
            problems.append(f"{entry['id']}: {error}")
            print(f"FAIL {entry['id']}: {error}")
    write_catalog(sources, resolved)
    if problems:
        print("\nPROBLEMS:\n" + "\n".join(problems))


def write_catalog(sources, resolved):
    avatars = []
    for entry in sources["avatars"]:
        file = os.path.join(OUT, "images", entry["id"] + ".webp")
        key = json.dumps(entry["source"], sort_keys=True)
        if not os.path.exists(file) or key not in resolved:
            continue
        url, page = resolved[key]
        avatars.append({
            "id": entry["id"], "name": entry["name"], "categories": entry["categories"], "image": "images/" + entry["id"] + ".webp",
            "source": {"page": page, "file": url, "terms": entry.get("terms", sources["terms"].get(entry["categories"][0], sources["terms"]["default"]))}
        })
    used = {c for a in avatars for c in a["categories"]}
    catalog = {"version": 1, "categories": [c for c in sources["categories"] if c["key"] in used], "avatars": avatars}
    with open(os.path.join(OUT, "catalog.json"), "w", encoding="utf-8", newline="\n") as stream:
        json.dump(catalog, stream, ensure_ascii=False, indent=1)
        stream.write("\n")
    total = sum(os.path.getsize(os.path.join(OUT, a["image"])) for a in avatars)
    print(f"catalog: {len(avatars)} avatars, {total / 1048576:.2f} MB, {total / max(1, len(avatars)) / 1024:.1f} KB average")


def contact_sheet(sources, args):
    entries = sources["avatars"][args.sheet_from:args.sheet_from + args.sheet_count]
    cell, columns = 128, 10
    rows = (len(entries) + columns - 1) // columns
    sheet = Image.new("RGB", (columns * cell, rows * (cell + 14)), (40, 40, 46))
    draw = ImageDraw.Draw(sheet)
    for index, entry in enumerate(entries):
        x, y = index % columns * cell, index // columns * (cell + 14)
        path = os.path.join(OUT, "images", entry["id"] + ".webp")
        if os.path.exists(path):
            tile = Image.open(path).convert("RGBA").resize((cell - 4, cell - 4), Image.LANCZOS)
            back = Image.new("RGBA", tile.size, (70, 70, 80, 255))
            sheet.paste(Image.alpha_composite(back, tile).convert("RGB"), (x + 2, y + 2))
        draw.text((x + 3, y + cell), f"{args.sheet_from + index} {entry['id']}"[:21], fill=(230, 230, 230))
    sheet.save(args.sheet)


if __name__ == "__main__":
    main()
