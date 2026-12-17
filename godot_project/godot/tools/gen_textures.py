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


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    window_view(f"{out}/window_view.png")
    rug(f"{out}/rug.png")
    floor(f"{out}/floor.png")
    print("textures written to", out)
