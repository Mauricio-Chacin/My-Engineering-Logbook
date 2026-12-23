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


# ---- the window: one landscape, four times of the day -----------------------

W, H, UP = 1024, 594, 4           # design size (same shape as the 2.5 x 1.45 m opening); drawn 4x bigger
WINDOW_PIXELS = (2048, 1188)      # saved size

# From the chair you only see the lower part of the window (rows 365 to 575),
# so the volcano, the sun / moon and the horizon are all placed down there.
WINDOWS = {
    "morning": dict(
        sky=["#7FB1BD", "#A9C6C2", "#E8D3B4", "#F0BE9C", "#E9A08A"],
        sun=("#FBE9B0", (262, 458), 40), halo=["#F3C79F", "#F7D9A8"],
        clouds=("#F5EAD4", [(90, 392, 150), (690, 372, 170), (420, 250, 190)]),
        volcano="#A08AA0", shade="#8C7692", snow="#FBE6D2", smoke="#D9B9B4",
        far="#A9AE84", near="#54745B", trees="#41604B", lake="#7FA9AE", shine="#F5D6B0", mist="#F5EAD4"),
    "noon": dict(
        sky=["#3C89A4", "#5B9DB2", "#7FB1BD", "#9CC3C9", "#B8D3CF"],
        sun=("#F5EAD4", (262, 400), 27), halo=["#A9CCCD", "#CFE0D3"],
        clouds=("#F5EAD4", [(330, 432, 150), (800, 392, 170), (120, 230, 210), (600, 180, 230)]),
        volcano="#897D92", shade="#766A80", snow="#F5EAD4", smoke="#B9AEBE",
        far="#9CA372", near="#3A5849", trees="#2C463A", lake="#2F7690", shine="#7FB1BD", mist=None),
    "afternoon": dict(
        sky=["#733230", "#A93A38", "#CE6B59", "#E2935A", "#F0B95E"],
        sun=("#F9E08C", (330, 462), 52), halo=["#F0A65A", "#F4C468"],
        clouds=("#E9A08A", [(110, 398, 190), (790, 384, 210), (470, 260, 260)]),
        volcano="#6B4A62", shade="#573B54", snow="#F3C08A", smoke="#B5706A",
        far="#8A6B4A", near="#463F3C", trees="#332F30", lake="#A8564C", shine="#F4C468", mist=None),
    "night": dict(
        sky=["#161B33", "#1B2340", "#222D4F", "#2B3A5F", "#37496D"],
        sun=("#F5EAD4", (262, 410), 26), halo=["#2C3B60", "#3A4C72"],
        clouds=("#33436A", [(420, 440, 160), (820, 402, 180), (140, 250, 220)]),
        volcano="#3B3F60", shade="#30334F", snow="#A9B4CC", smoke="#4A5075",
        far="#2A3F46", near="#1B2A2E", trees="#121D21", lake="#1D2C4C", shine="#C9CDB8", mist=None),
}


def window_view(path, part):
    """The volcano landscape at one time of the day, in flat poster colors."""
    import random
    c = WINDOWS[part]
    rng = random.Random(5)
    im = Image.new("RGB", (W * UP, H * UP), c["sky"][0])
    d = ImageDraw.Draw(im)

    def poly(points, fill):
        d.polygon([(x * UP, y * UP) for x, y in points], fill=fill)

    def disk(x, y, r, fill):
        d.ellipse([(x - r) * UP, (y - r) * UP, (x + r) * UP, (y + r) * UP], fill=fill)

    def pill(x, y, w, h, fill):
        d.rounded_rectangle([x * UP, y * UP, (x + w) * UP, (y + h) * UP], h * UP / 2, fill=fill)

    # sky: flat bands, closer together near the horizon
    for y, color in zip([150, 290, 385, 432], c["sky"][1:]):
        d.rectangle([0, y * UP, W * UP, H * UP], fill=color)
    if part == "night":
        for _ in range(150):
            disk(rng.uniform(0, W), rng.uniform(0, 470), rng.choice([0.8, 1.0, 1.0, 1.7]), "#F5EAD4")

    # sun or crescent moon, with two flat halos
    color, (sx, sy), r = c["sun"]
    disk(sx, sy, r * 2.0, c["halo"][0])
    disk(sx, sy, r * 1.5, c["halo"][1])
    disk(sx, sy, r, color)
    if part == "night":
        disk(sx + r * 0.42, sy - r * 0.18, r * 0.82, c["halo"][1])

    # clouds: two stacked pills
    cloud, places = c["clouds"]
    for x, y, w in places:
        pill(x, y, w, 9, cloud)
        pill(x + w * 0.22, y - 8, w * 0.5, 10, cloud)

    # volcano with a shaded side, snow and a puff of smoke
    poly([(655, 383), (640, 352), (668, 326), (712, 318), (748, 332), (722, 350), (688, 358), (676, 383)], c["smoke"])
    poly([(420, 512), (648, 384), (684, 384), (930, 512)], c["volcano"])
    poly([(684, 384), (930, 512), (700, 512), (672, 430)], c["shade"])
    poly([(605, 408), (648, 384), (684, 384), (726, 406), (700, 414), (682, 403), (660, 422), (640, 408), (622, 416)], c["snow"])

    # far hills, mist, near hills with pines
    poly([(0, 492), (150, 470), (330, 494), (520, 482), (700, 500), (860, 478), (1024, 494), (1024, H), (0, H)], c["far"])
    if c["mist"]:
        pill(-40, 497, 420, 9, c["mist"])
        pill(560, 503, 380, 8, c["mist"])
    ridge = [(0, 508), (220, 500), (430, 522), (640, 526), (840, 506), (1024, 512)]
    poly(ridge + [(1024, H), (0, H)], c["near"])

    def ground(x):
        for (x0, y0), (x1, y1) in zip(ridge, ridge[1:]):
            if x0 <= x <= x1:
                return y0 + (y1 - y0) * (x - x0) / (x1 - x0)
    for x0, x1, n in [(10, 200, 13), (770, 1015, 17)]:
        for _ in range(n):
            x, h = rng.uniform(x0, x1), rng.uniform(17, 34)
            y = ground(x) + 4
            for k in range(3):                       # three tiers of branches
                top, w = y - h + k * h * 0.24, h * (0.16 + 0.07 * k)
                poly([(x, top), (x + w, top + h * 0.46), (x - w, top + h * 0.46)], c["trees"])

    # lake with the light of the sun / moon on it
    d.rectangle([0, 536 * UP, W * UP, H * UP], fill=c["lake"])
    for k in range(6):
        w = r * (2.3 - 0.22 * k) * (1.15 if k % 2 else 0.8)
        pill(sx - w / 2 + (6 if k % 2 else -5), 539 + k * 8.5, w, 3.2, c["shine"])
    for x, y, w in [(60, 552, 70), (520, 548, 90), (700, 563, 120), (880, 550, 60), (440, 572, 60)]:
        pill(x, y, w, 2.4, c["halo"][0] if part != "noon" else c["shine"])

    if part == "night":                              # somebody is up late working
        poly([(556, 527), (556, 511), (569, 501), (582, 511), (582, 527)], "#0F181B")
        d.rectangle([564 * UP, 513 * UP, 574 * UP, 522 * UP], fill="#F3D46B")
        pill(564, 540, 10, 2.6, "#F3D46B")
        pill(566, 547, 7, 2.4, "#F3D46B")
    im.resize(WINDOW_PIXELS, Image.LANCZOS).save(path)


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
    for part in WINDOWS:
        window_view(f"{out}/window_{part}.png", part)
    rug(f"{out}/rug.png")
    floor(f"{out}/floor.png")
    paper(f"{out}/paper.png")
    font = f"{out}/../fonts/Jost-Variable.ttf"
    postage_stamp(f"{out}/stamp.png", font)
    date_stamp(f"{out}/date_stamp.png")
    print("textures written to", out)
