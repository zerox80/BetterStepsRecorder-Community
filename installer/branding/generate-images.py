"""
Erzeugt die Grafiken für den Installer (Inno Setup 7) in allen DPI-Größen.

Aufruf (aus dem Repository-Stamm):
    python installer/branding/generate-images.py

Benötigt Pillow (pip install pillow). Die erzeugten PNG-Dateien liegen bereits im
Repository; das Skript muss nur ausgeführt werden, wenn das Design geändert werden soll.
"""
import math
import os

from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
ICON_PNG = os.path.join(REPO, "src", "BetterStepsRecorder", "Resources", "StepsRecorder.png")

# Farben wie im HTML-/PDF-Export
NAVY_TOP = (26, 26, 46)       # #1a1a2e
NAVY_MID = (22, 33, 62)       # #16213e
NAVY_BOTTOM = (15, 52, 96)    # #0f3460
ACCENT = (233, 69, 96)        # #e94560

# Bildflächen laut Inno-Setup-Hilfe (Seitenverhältnis 164:314 bzw. quadratisch)
WIZARD_SIZES = [(202, 386), (269, 515), (336, 643), (403, 772), (430, 824), (534, 1022)]
SMALL_SIZES = [58, 77, 97, 116, 124, 159]


def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))


def vertical_gradient(w, h):
    img = Image.new("RGB", (w, h))
    px = img.load()
    for y in range(h):
        t = y / (h - 1)
        c = lerp(NAVY_TOP, NAVY_MID, t / 0.6) if t < 0.6 else lerp(NAVY_MID, NAVY_BOTTOM, (t - 0.6) / 0.4)
        for x in range(w):
            px[x, y] = c
    return img


def glow(size, center, radius, color, alpha):
    layer = Image.new("RGBA", size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    cx, cy = center
    d.ellipse([cx - radius, cy - radius, cx + radius, cy + radius], fill=color + (alpha,))
    return layer.filter(ImageFilter.GaussianBlur(radius * 0.55))


def footprint(draw, cx, cy, scale, angle_deg, mirror, alpha):
    """Stilisierter Fußabdruck (Sohle + Zehen), passend zum App-Icon."""
    a = math.radians(angle_deg)
    ca, sa = math.cos(a), math.sin(a)

    def tr(x, y):
        if mirror:
            x = -x
        return cx + (x * ca - y * sa) * scale, cy + (x * sa + y * ca) * scale

    fill = (255, 255, 255, alpha)
    # Sohle aus zwei überlappenden Ellipsen (Ballen + Ferse)
    for (ex, ey, rx, ry) in [(0, -6, 15, 22), (-2, 20, 11, 15)]:
        pts = []
        for i in range(40):
            t = 2 * math.pi * i / 40
            pts.append(tr(ex + rx * math.cos(t), ey + ry * math.sin(t)))
        draw.polygon(pts, fill=fill)
    # Zehen
    for (tx, ty, r) in [(-9, -36, 6.5), (1, -40, 5.0), (9, -37, 4.3), (15, -31, 3.7), (19, -24, 3.2)]:
        x, y = tr(tx, ty)
        rr = r * scale
        draw.ellipse([x - rr, y - rr, x + rr, y + rr], fill=fill)


def wizard_master(w=1068, h=2044):
    base = vertical_gradient(w, h).convert("RGBA")

    # weiche Lichtflecken
    base = Image.alpha_composite(base, glow((w, h), (int(w * 0.95), int(h * 0.12)), int(w * 0.55), (80, 120, 200), 70))
    base = Image.alpha_composite(base, glow((w, h), (int(w * 0.05), int(h * 0.92)), int(w * 0.65), ACCENT, 60))

    # feines Raster für Tiefe
    grid = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    gd = ImageDraw.Draw(grid)
    step = w // 12
    for x in range(0, w, step):
        gd.line([(x, 0), (x, h)], fill=(255, 255, 255, 10), width=2)
    for y in range(0, h, step):
        gd.line([(0, y), (w, y)], fill=(255, 255, 255, 10), width=2)
    base = Image.alpha_composite(base, grid)

    # Spur aus Fußabdrücken von unten nach oben (wird nach oben hin blasser)
    steps = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    sd = ImageDraw.Draw(steps)
    n = 5
    for i in range(n):
        t = i / (n - 1)
        y = h * 0.875 - t * h * 0.40
        x = w * 0.5 + (w * 0.11 if i % 2 == 0 else -w * 0.11) + math.sin(t * 2.4) * w * 0.06
        alpha = int(150 - 115 * t)
        footprint(sd, x, y, w / 260, -8 + 6 * math.sin(t * 3), mirror=(i % 2 == 1), alpha=alpha)
    base = Image.alpha_composite(base, steps.filter(ImageFilter.GaussianBlur(0.6)))

    # Aufnahmepunkt am Anfang der Spur
    dot = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    dd = ImageDraw.Draw(dot)
    r = w * 0.035
    cx, cy = w * 0.5, h * 0.965
    base = Image.alpha_composite(base, glow((w, h), (int(cx), int(cy)), int(r * 3), ACCENT, 120))
    dd.ellipse([cx - r, cy - r, cx + r, cy + r], fill=ACCENT + (255,))
    base = Image.alpha_composite(base, dot)

    # App-Icon mit Schatten oben
    icon = Image.open(ICON_PNG).convert("RGBA")
    isz = int(w * 0.46)
    icon = icon.resize((isz, isz), Image.LANCZOS)
    ix, iy = (w - isz) // 2, int(h * 0.11)
    shadow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    shadow.paste((0, 0, 0, 140), (ix + 10, iy + 26, ix + isz + 10, iy + isz + 26), icon.split()[3])
    base = Image.alpha_composite(base, shadow.filter(ImageFilter.GaussianBlur(28)))
    base.alpha_composite(icon, (ix, iy))

    # Akzentlinie unten (wie im HTML-Export)
    bar = ImageDraw.Draw(base)
    bar.rectangle([0, h - 12, w, h], fill=ACCENT + (255,))
    return base.convert("RGB")


def main():
    out = HERE
    master = wizard_master()
    for (w, h) in WIZARD_SIZES:
        master.resize((w, h), Image.LANCZOS).save(os.path.join(out, f"wizard-{w}x{h}.png"), optimize=True)

    icon = Image.open(ICON_PNG).convert("RGBA")
    for s in SMALL_SIZES:
        icon.resize((s, s), Image.LANCZOS).save(os.path.join(out, f"wizard-small-{s}.png"), optimize=True)

    print("Grafiken erzeugt in", out)


if __name__ == "__main__":
    main()
