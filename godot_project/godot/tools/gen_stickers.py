"""
Draws the built-in Customize stickers (360 x 360 PNG, transparent background)
into assets/textures/stickers/.   Run:  python3 gen_stickers.py <stickers_dir>
Each sticker has a white die-cut border and an ink outline, like real vinyl stickers.
"""
import math
import sys
from PIL import Image, ImageDraw, ImageFilter

INK, WHITE = (41, 40, 42, 255), (255, 253, 248, 255)
C = {"red": (169, 58, 56, 255), "coral": (206, 107, 89, 255), "pink": (217, 118, 136, 255),
     "mustard": (217, 169, 60, 255), "moss": (156, 163, 114, 255), "sky": (60, 137, 164, 255),
     "teal": (47, 118, 144, 255), "smoke": (137, 125, 146, 255), "sand": (214, 179, 149, 255),
     "fern": (58, 88, 73, 255), "snow": (245, 234, 212, 255)}
S = 360
SS = 3            # draw 3x bigger, then shrink: smooth edges


def canvas():
    im = Image.new("RGBA", (S * SS, S * SS), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im)


def finish(im, name, out, border=True):
    """Adds the white die-cut border (a grown copy of the shape) and saves."""
    im = im.resize((S, S), Image.LANCZOS)
    if border:
        a = im.getchannel("A").point(lambda v: 255 if v > 20 else 0)
        grown = a.filter(ImageFilter.MaxFilter(15)).filter(ImageFilter.GaussianBlur(1.2))
        base = Image.new("RGBA", (S, S), WHITE)
        base.putalpha(grown)
        edge = Image.new("RGBA", (S, S), INK)
        edge.putalpha(grown.filter(ImageFilter.MaxFilter(5)).point(lambda v: min(255, v)))
        out_im = Image.alpha_composite(edge, base)
        out_im = Image.alpha_composite(out_im, im)
    else:
        out_im = im
    out_im.save(f"{out}/{name}.png")


def P(*pts):
    return [(x * SS, y * SS) for x, y in pts]


def smiley(out):
    im, d = canvas()
    d.ellipse(P((50, 50), (310, 310)), fill=C["mustard"], outline=INK, width=8 * SS)
    d.arc(P((95, 110), (165, 170)), 200, 340, fill=INK, width=10 * SS)
    d.arc(P((195, 110), (265, 170)), 200, 340, fill=INK, width=10 * SS)
    d.arc(P((100, 140), (260, 260)), 20, 160, fill=INK, width=10 * SS)
    finish(im, "smiley", out)


def heart(out):
    im, d = canvas()
    pts = []
    for i in range(100):
        t = math.tau * i / 100
        x = 16 * math.sin(t) ** 3
        y = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
        pts.append((180 + x * 9.5, 165 - y * 9.5))
    d.polygon(P(*pts), fill=C["pink"], outline=INK, width=8 * SS)
    d.arc(P((95, 95), (165, 165)), 200, 260, fill=WHITE, width=9 * SS)
    finish(im, "heart", out)


def star(out):
    im, d = canvas()
    pts = []
    for i in range(10):
        r = 150 if i % 2 == 0 else 64
        a = -math.pi / 2 + i * math.pi / 5
        pts.append((180 + r * math.cos(a), 190 + r * math.sin(a)))
    d.polygon(P(*pts), fill=C["moss"], outline=INK, width=8 * SS)
    finish(im, "star", out)


def bolt(out):
    im, d = canvas()
    d.polygon(P((205, 30), (95, 200), (170, 200), (135, 330), (265, 145), (190, 145), (235, 30)),
              fill=C["sky"], outline=INK, width=8 * SS)
    finish(im, "bolt", out)


def gear(out):
    im, d = canvas()
    pts = []
    for i in range(48):
        a = math.tau * i / 48
        r = 150 if (i // 3) % 2 == 0 else 118
        pts.append((180 + r * math.cos(a), 180 + r * math.sin(a)))
    d.polygon(P(*pts), fill=C["smoke"], outline=INK, width=8 * SS)
    d.ellipse(P((140, 140), (220, 220)), fill=WHITE, outline=INK, width=8 * SS)
    finish(im, "gear", out)


def resistor(out):
    im, d = canvas()
    d.rounded_rectangle(P((30, 120), (330, 240)), radius=60 * SS, fill=WHITE, outline=INK, width=8 * SS)
    zz = [(60, 180), (110, 180), (125, 145), (150, 215), (175, 145), (200, 215), (225, 145), (240, 180), (300, 180)]
    d.line(P(*zz), fill=C["red"], width=10 * SS, joint="curve")
    finish(im, "resistor", out)


def chip(out):
    im, d = canvas()
    for i in range(4):
        y = 105 + i * 50
        d.rectangle(P((55, y - 9), (95, y + 9)), fill=C["sand"], outline=INK, width=4 * SS)
        d.rectangle(P((265, y - 9), (305, y + 9)), fill=C["sand"], outline=INK, width=4 * SS)
    d.rounded_rectangle(P((90, 70), (270, 290)), radius=14 * SS, fill=INK)
    d.ellipse(P((110, 90), (135, 115)), fill=C["smoke"])
    finish(im, "chip", out)


def led(out):
    im, d = canvas()
    d.line(P((150, 230), (150, 335)), fill=INK, width=8 * SS)
    d.line(P((210, 230), (210, 310)), fill=INK, width=8 * SS)
    d.chord(P((105, 60), (255, 210)), 180, 360, fill=C["red"], outline=INK, width=8 * SS)
    d.rectangle(P((105, 133), (255, 230)), fill=C["red"], outline=INK, width=8 * SS)
    d.rectangle(P((95, 220), (265, 245)), fill=C["red"], outline=INK, width=8 * SS)
    d.arc(P((130, 85), (200, 155)), 190, 260, fill=WHITE, width=9 * SS)
    finish(im, "led", out)


def capacitor(out):
    im, d = canvas()
    d.line(P((40, 180), (155, 180)), fill=INK, width=10 * SS)
    d.line(P((205, 180), (320, 180)), fill=INK, width=10 * SS)
    d.line(P((155, 90), (155, 270)), fill=C["teal"], width=18 * SS)
    d.line(P((205, 90), (205, 270)), fill=C["teal"], width=18 * SS)
    d.ellipse(P((10, 10), (350, 350)), outline=(0, 0, 0, 0))
    d.rounded_rectangle(P((20, 60), (340, 300)), radius=40 * SS, outline=INK, width=1)
    finish(im, "capacitor", out)


def tag(out):
    """Brown string tag (the text is drawn by the game)."""
    im, d = canvas()
    d.polygon(P((20, 180), (75, 115), (345, 115), (345, 245), (75, 245)), fill=C["sand"], outline=INK, width=7 * SS)
    d.ellipse(P((52, 166), (80, 194)), fill=WHITE, outline=INK, width=5 * SS)
    d.line(P((66, 180), (40, 120), (70, 60), (110, 80)), fill=C["red"], width=5 * SS, joint="curve")
    finish(im, "tag", out)


def label(out):
    im, d = canvas()
    d.ellipse(P((40, 40), (320, 320)), fill=C["sand"], outline=INK, width=7 * SS)
    for i in range(24):
        a = math.tau * i / 24
        x, y = 180 + 125 * math.cos(a), 180 + 125 * math.sin(a)
        d.ellipse(P((x - 4, y - 4), (x + 4, y + 4)), fill=C["smoke"])
    finish(im, "label", out)


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    for f in (smiley, heart, star, bolt, gear, resistor, chip, led, capacitor, tag, label):
        f(out)
        print("drew", f.__name__)
