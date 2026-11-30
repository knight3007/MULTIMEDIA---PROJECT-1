"""Generates the R8b cel-shaded meteor sprites (original art, no third-party source).

Run from the repo root:  .venv/Scripts/python.exe -I "game/New Unity Project/Tools/gen_meteors.py"
Writes Assets/Art/Sprites/Meteors/gen_meteor_<kind>_<n>.png (256 px, transparent).
"""
import math
import random
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter

S = 1024          # draw size, downscaled to OUT for smooth edges
OUT = 256
R = 330
OUT_DIR = Path(__file__).resolve().parents[1] / "Assets" / "Art" / "Sprites" / "Meteors"

KINDS = {
    #          base             outline         shadow          highlight        crater
    "rock":   ((136, 140, 152), (44, 44, 60),   (96, 98, 114),  (184, 188, 200), (106, 108, 124)),
    "dust":   ((168, 116, 84),  (62, 38, 34),   (124, 82, 62),  (212, 160, 118), (132, 90, 66)),
    "ice":    ((150, 214, 240), (34, 78, 120),  (100, 162, 206), (226, 248, 255), (118, 180, 220)),
    "molten": ((84, 58, 62),    (34, 20, 26),   (58, 38, 44),   (122, 86, 86),   (64, 42, 48)),
    "gold":   ((122, 96, 82),   (46, 32, 30),   (90, 68, 60),   (164, 132, 112), (98, 76, 66)),
    "amethyst": ((96, 82, 128), (36, 26, 56),   (70, 58, 100),  (138, 122, 170), (78, 64, 110)),
}


def blob(rng, cx, cy, radius, bumps=5, points=72, rough=0.12):
    terms = [(k, rng.uniform(0, rough / k ** 0.6), rng.uniform(0, math.tau)) for k in range(2, bumps + 2)]
    pts = []
    for i in range(points):
        t = math.tau * i / points
        r = radius * (1 + sum(a * math.sin(k * t + p) for k, a, p in terms))
        pts.append((cx + r * math.cos(t), cy + r * math.sin(t)))
    return pts


def mask(poly):
    m = Image.new("L", (S, S), 0)
    ImageDraw.Draw(m).polygon(poly, fill=255)
    return m


def shift(m, dx, dy):
    return ImageChops.offset(m, int(dx), int(dy))


def paint(img, m, color):
    img.paste(Image.new("RGBA", (S, S), color + (255,)), (0, 0), m)


def meteor(kind, seed):
    rng = random.Random(f"{kind}-{seed}")
    base, outline, shadow, light, crater = KINDS[kind]
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    c = S / 2
    shape = blob(rng, c, c, R, rough=0.16)
    full = mask(shape)
    inner = full.filter(ImageFilter.MinFilter(25))          # outline about 12 px at draw size
    paint(img, full, outline)
    paint(img, inner, base)
    # cel shading: dark crescent bottom-right, light crescent top-left
    paint(img, ImageChops.subtract(inner, shift(inner, -R * 0.16, -R * 0.16)), shadow)
    hl = ImageChops.subtract(inner, shift(inner, R * 0.1, R * 0.1))
    paint(img, ImageChops.multiply(hl, shift(inner, R * 0.04, R * 0.04)), light)

    d = ImageDraw.Draw(img)
    placed = []
    for _ in range(40):                                      # craters with a lit lower-right rim, not overlapping
        if len(placed) >= rng.randint(4, 6): break
        a, rr = rng.uniform(0, math.tau), rng.uniform(0, R * 0.62)
        x, y, s = c + rr * math.cos(a), c + rr * math.sin(a), rng.uniform(R * 0.09, R * 0.26)
        if any(math.hypot(x - px, y - py) < s + ps + R * 0.04 for px, py, ps in placed): continue
        placed.append((x, y, s))
        d.ellipse((x - s, y - s * 0.85, x + s, y + s * 0.85), fill=crater + (255,))
        d.chord((x - s, y - s * 0.85, x + s, y + s * 0.85), 300, 150, fill=light + (255,))
        d.ellipse((x - s * 0.82, y - s * 0.72, x + s * 0.78, y + s * 0.6), fill=crater + (255,))
        d.ellipse((x - s * 0.82, y - s * 0.72, x + s * 0.5, y + s * 0.35), fill=shadow + (255,))

    if kind == "ice":
        shards(img, rng, c, (196, 242, 255), (34, 78, 120), (255, 255, 255), count=5)
    elif kind == "amethyst":
        shards(img, rng, c, (206, 132, 246), (52, 22, 80), (250, 214, 255), count=6)
    elif kind == "gold":
        for _ in range(rng.randint(5, 7)):
            a, rr = rng.uniform(0, math.tau), rng.uniform(0, R * 0.7)
            x, y = c + rr * math.cos(a), c + rr * math.sin(a)
            nug = blob(rng, x, y, rng.uniform(R * 0.07, R * 0.13), bumps=3, points=24, rough=0.3)
            d.polygon(nug, fill=(255, 202, 60, 255), outline=(110, 70, 20, 255), width=6)
            d.ellipse((x - R * 0.04, y - R * 0.05, x + R * 0.01, y), fill=(255, 246, 190, 255))
    elif kind == "molten":
        glow = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        g = ImageDraw.Draw(glow)
        for _ in range(4):
            a = rng.uniform(0, math.tau); x, y = c + R * 0.1 * math.cos(a), c + R * 0.1 * math.sin(a)
            pts = [(x, y)]
            for _ in range(6):
                a += rng.uniform(-0.7, 0.7); step = R * rng.uniform(0.1, 0.17)
                x, y = x + step * math.cos(a), y + step * math.sin(a); pts.append((x, y))
            g.line(pts, fill=(255, 120, 30, 255), width=30, joint="curve")
            g.line(pts, fill=(255, 226, 120, 255), width=12, joint="curve")
        glow.putalpha(ImageChops.multiply(glow.getchannel("A"), inner))
        halo = glow.filter(ImageFilter.GaussianBlur(18))
        img.alpha_composite(halo); img.alpha_composite(glow)
    return img.resize((OUT, OUT), Image.LANCZOS)


def shards(img, rng, c, fill, outline, shine, count):
    """Chunky crystal clusters rooted on the rim: a lit facet, a dark facet and a bold outline."""
    d = ImageDraw.Draw(img)
    dark = tuple(int(v * 0.68) for v in fill)
    sites = [rng.uniform(0, math.tau) for _ in range(max(2, count // 2))]
    for site in sites:
        for _ in range(rng.randint(2, 3)):
            a = site + rng.uniform(-0.25, 0.25); rr = rng.uniform(R * 0.55, R * 0.8)
            x, y = c + rr * math.cos(a), c + rr * math.sin(a)
            ang = a + rng.uniform(-0.5, 0.5); length = rng.uniform(R * 0.3, R * 0.55); w = length * 0.24
            ux, uy = math.cos(ang), math.sin(ang); px, py = -uy * w, ux * w
            left, right = (x + px, y + py), (x - px, y - py)
            shoulder_l = (x + px + ux * length * 0.7, y + py + uy * length * 0.7)
            shoulder_r = (x - px + ux * length * 0.7, y - py + uy * length * 0.7)
            tip = (x + ux * length, y + uy * length)
            spine = [(x, y), tip]
            d.polygon([left, shoulder_l, tip, (x, y)], fill=fill + (255,))
            d.polygon([(x, y), tip, shoulder_r, right], fill=dark + (255,))
            d.line([left, shoulder_l, tip, shoulder_r, right], fill=outline + (255,), width=10, joint="curve")
            d.line(spine, fill=shine + (200,), width=6)


if __name__ == "__main__":
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    for kind in KINDS:
        for n in range(1, 4):
            meteor(kind, n).save(OUT_DIR / f"gen_meteor_{kind}_{n}.png", optimize=True)
    print("wrote", len(KINDS) * 3, "sprites to", OUT_DIR)
