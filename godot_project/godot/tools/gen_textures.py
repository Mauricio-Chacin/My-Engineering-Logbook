"""
Generates the flat 2D textures used as "cards" in the 3D room (2.5D look).

Run:   python3 gen_textures.py <output_dir>
Needs: pip install pillow
"""
import sys
from PIL import Image, ImageDraw

SKY, TEAL, PALE = "#3C89A4", "#2F7690", "#7FB1BD"
SMOKE, SNOW, PAPER = "#897D92", "#F5EAD4", "#E8D9C0"
FERN, MOSS, SAND, TAUPE = "#3A5849", "#9CA372", "#D6B395", "#A68577"
PINK, CORAL, RED = "#D97688", "#CE6B59", "#A93A38"


def window_view(path):
    """Poster-style landscape seen through the window (volcano, lake, hills)."""
    w, h = 1024, 594     # same aspect as the window opening (2.5 x 1.45 m)
    im = Image.new("RGB", (w, h), SKY)
    d = ImageDraw.Draw(im)
    for i, c in enumerate([PALE, "#9CC3C9", "#B8D3CF"]):        # sky bands
        d.rectangle([0, 170 + i * 45, w, h], fill=c)
    d.ellipse([140, 70, 250, 180], fill=SNOW)                      # sun
    d.polygon([(380, 330), (640, 120), (700, 140), (930, 330)], fill=SMOKE)   # volcano
    d.polygon([(600, 152), (640, 120), (700, 140), (735, 175), (690, 165), (650, 185)], fill=SNOW)
    d.polygon([(640, 118), (620, 60), (690, 30), (740, 50), (700, 90), (680, 125)], fill="#A99DB0")  # smoke
    d.polygon([(0, 360), (260, 300), (520, 350), (780, 310), (1024, 345), (1024, h), (0, h)], fill=MOSS)
    d.polygon([(0, 420), (300, 380), (640, 430), (1024, 400), (1024, h), (0, h)], fill=FERN)
    d.rectangle([0, 500, w, h], fill=TEAL)                          # lake
    im.save(path)


def rug(path):
    """Pink rug with dashed border and diamonds, like the intro mockup."""
    w, h = 512, 448
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle([0, 0, w - 1, h - 1], 28, fill=PINK)
    for x in range(40, w - 40, 26):                                 # dashed border
        d.line([(x, 28), (x + 13, 28)], fill=SNOW, width=4)
        d.line([(x, h - 28), (x + 13, h - 28)], fill=SNOW, width=4)
    for y in range(40, h - 40, 26):
        d.line([(28, y), (28, y + 13)], fill=SNOW, width=4)
        d.line([(w - 28, y), (w - 28, y + 13)], fill=SNOW, width=4)
    for cx, cy in [(110, 110), (402, 110), (110, 338), (256, 338), (402, 338)]:
        d.polygon([(cx, cy - 34), (cx + 34, cy), (cx, cy + 34), (cx - 34, cy)], fill=CORAL)
        d.ellipse([cx - 9, cy - 9, cx + 9, cy + 9], fill=SNOW)
    im.save(path)


def floor(path):
    """Light wood planks (tiles seamlessly along both axes)."""
    w, h = 512, 512
    im = Image.new("RGB", (w, h), "#D9BB9D")
    d = ImageDraw.Draw(im)
    for i in range(8):                                              # 8 planks wide
        x = i * 64
        d.line([(x, 0), (x, h)], fill="#C7A585", width=3)
        off = (i * 173) % 512                                       # staggered joints
        d.line([(x, off), (x + 64, off)], fill="#C7A585", width=3)
    im.save(path)


def paper(path):
    """Seamless postcard paper: fine grain + soft blotches + a few fibers."""
    import numpy as np
    n = 512
    rng = np.random.default_rng(11)

    def wrap_blur(a, r):                     # box blur that wraps at the edges
        for axis in (0, 1):
            a = sum(np.roll(a, k, axis) for k in range(-r, r + 1)) / (2 * r + 1)
        return a
    grain = rng.normal(0, 1, (n, n))
    blotch = wrap_blur(rng.normal(0, 1, (n, n)), 24)
    v = grain * 4.0 + blotch / blotch.std() * 3.0
    base = np.array([0xE8, 0xD9, 0xC0], float)
    img = np.clip(base[None, None, :] + v[..., None] * np.array([1.0, 0.95, 0.85]), 0, 255)
    im = Image.fromarray(img.astype("uint8"))
    d = ImageDraw.Draw(im)
    for _ in range(90):                      # short fibers
        x, y = rng.uniform(0, n, 2)
        dx, dy = rng.normal(0, 7, 2)
        d.line([(x, y), (x + dx, y + dy)], fill=(200, 184, 160), width=1)
    im.save(path)


def scallop_mask(w, h, r):
    """White stamp shape with a perforated (scalloped) edge."""
    m = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(m)
    d.rectangle([r, r, w - r, h - r], fill=255)
    step = 2 * r + 2
    for x in range(r, w - r + 1, step):
        d.ellipse([x - r, 0, x + r, 2 * r], fill=255)
        d.ellipse([x - r, h - 2 * r, x + r, h], fill=255)
    for y in range(r, h - r + 1, step):
        d.ellipse([0, y - r, 2 * r, y + r], fill=255)
        d.ellipse([w - 2 * r, y - r, w, y + r], fill=255)
    return m


def stamp_image(w, h, r, paper_col):
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    shadow = Image.new("RGBA", (w - 8, h - 8), (41, 40, 42, 70))
    mask = scallop_mask(w - 8, h - 8, r)
    im.paste(shadow, (8, 8), mask)
    im.paste(Image.new("RGBA", (w - 8, h - 8), paper_col), (0, 0), mask)
    return im


def postage_stamp(path, font):
    """Top-right postcard stamp: mountain scene, "LOGBOOK POST"."""
    from PIL import ImageFont
    w, h = 300, 360
    im = stamp_image(w, h, 9, SNOW)
    d = ImageDraw.Draw(im)
    x0, y0, x1, y1 = 30, 30, w - 38, h - 38
    d.rectangle([x0, y0, x1, y1], fill=SKY)
    d.polygon([(x0, y1 - 95), (x0 + 120, y0 + 85), (x1 - 40, y1 - 95)], fill=SNOW)
    d.polygon([(x0 + 70, y1 - 95), (x0 + 175, y0 + 120), (x1, y1 - 95)], fill=SMOKE)
    d.rectangle([x0, y1 - 95, x1, y1], fill=FERN)
    f_big = ImageFont.truetype(font, 34)
    f_small = ImageFont.truetype(font, 24)
    d.text((x0 + 14, y0 + 8), "1c", font=f_big, fill=SNOW)
    d.text((x0 + 14, y1 - 80), "LOGBOOK", font=f_small, fill=SNOW)
    d.text((x0 + 14, y1 - 50), "POST", font=f_small, fill=SNOW)
    # Postmark: a ring and wavy cancel lines, half over the stamp.
    d.ellipse([w - 150, 150, w - 10, 290], outline=(115, 50, 48, 170), width=4)
    import math
    for k in range(3):
        pts = [(x, 210 + k * 18 + 6 * math.sin(x / 14)) for x in range(-40 + w - 290, w - 150, 4)]
        d.line(pts, fill=(115, 50, 48, 150), width=3)
    im.save(path)


def date_stamp(path):
    """Scalloped paper badge for today's date (the text is drawn by Godot)."""
    w, h = 300, 200
    im = stamp_image(w, h, 8, SNOW)
    d = ImageDraw.Draw(im)
    d.rectangle([26, 26, w - 34, h - 34], outline=RED, width=5)
    im.save(path)


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    window_view(f"{out}/window_view.png")
    rug(f"{out}/rug.png")
    floor(f"{out}/floor.png")
    paper(f"{out}/paper.png")
    font = f"{out}/../fonts/Jost-Variable.ttf"
    postage_stamp(f"{out}/stamp.png", font)
    date_stamp(f"{out}/date_stamp.png")
    print("textures written to", out)
