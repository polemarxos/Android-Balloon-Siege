"""Generates the Balloon Siege app icon: a big red balloon, two smaller ones and a harpoon wire
shooting up at them, on a dusk-purple sky.

Writes Assets/BalloonSiege/Icon/icon.png (full icon), icon_bg.png and icon_fg.png
(Android adaptive icon layers). Run: python3 tools/make_icon.py
"""
import os

from PIL import Image, ImageDraw, ImageFilter

S = 1024
SS = 3
W = S * SS
OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "BalloonSiege", "Icon")

BG_TOP = (52, 32, 120)
BG_BOT = (242, 140, 107)
INK = (29, 26, 58, 255)


def background():
    img = Image.new("RGBA", (W, W))
    d = ImageDraw.Draw(img)
    for y in range(W):
        k = y / (W - 1)
        c = tuple(int(BG_TOP[i] + (BG_BOT[i] - BG_TOP[i]) * k * k) for i in range(3)) + (255,)
        d.line([(0, y), (W, y)], fill=c)
    return img


def balloon(ds, dg, cx, cy, r, col, dark):
    dg.ellipse([cx - r * 1.25, cy - r * 1.25, cx + r * 1.25, cy + r * 1.25], fill=col[:3] + (120,))
    ds.ellipse([cx - r - 10 * SS, cy - r - 10 * SS, cx + r + 10 * SS, cy + r + 10 * SS], fill=INK)
    ds.ellipse([cx - r, cy - r, cx + r, cy + r], fill=dark)
    ds.ellipse([cx - r * 0.93 - r * 0.05, cy - r * 0.93 - r * 0.05, cx + r * 0.93 - r * 0.05, cy + r * 0.93 - r * 0.05], fill=col)
    ds.ellipse([cx - r * 0.55, cy - r * 0.6, cx - r * 0.25, cy - r * 0.3], fill=(255, 255, 255, 235))


def foreground(scale):
    sharp = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    glow = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    ds, dg = ImageDraw.Draw(sharp), ImageDraw.Draw(glow)
    c = W / 2
    u = W * scale / 1000.0

    def X(x):
        return c + (x - 500) * u

    def Y(y):
        return c + (y - 500) * u

    # harpoon wire going up to the big balloon (zigzag) with an arrow tip
    pts = []
    for i in range(16):
        y = 980 - i * 30
        pts.append((X(430 + (14 if i % 2 else -14)), Y(y)))
    ds.line(pts, fill=(255, 255, 255, 255), width=int(14 * u))
    tip_y = 980 - 15 * 30
    ds.polygon([(X(430), Y(tip_y - 60)), (X(395), Y(tip_y + 5)), (X(465), Y(tip_y + 5))], fill=(255, 255, 255, 255))

    balloon(ds, dg, X(560), Y(330), 250 * u, (255, 93, 93, 255), (194, 40, 72, 255))
    balloon(ds, dg, X(200), Y(250), 120 * u, (255, 176, 32, 255), (217, 142, 4, 255))
    balloon(ds, dg, X(820), Y(700), 95 * u, (90, 169, 255, 255), (27, 111, 168, 255))
    balloon(ds, dg, X(230), Y(640), 60 * u, (63, 209, 122, 255), (47, 143, 78, 255))
    glow = glow.filter(ImageFilter.GaussianBlur(30 * u))
    return Image.alpha_composite(glow, sharp)


def main():
    os.makedirs(OUT, exist_ok=True)
    bg = background()
    full = Image.alpha_composite(bg, foreground(0.86))
    full.resize((S, S), Image.LANCZOS).save(os.path.join(OUT, "icon.png"))
    bg.resize((S, S), Image.LANCZOS).save(os.path.join(OUT, "icon_bg.png"))
    # adaptive icons are cropped to the middle ~66%: keep the drawing inside it
    foreground(0.6).resize((S, S), Image.LANCZOS).save(os.path.join(OUT, "icon_fg.png"))
    print("icons written to", os.path.abspath(OUT))


if __name__ == "__main__":
    main()
