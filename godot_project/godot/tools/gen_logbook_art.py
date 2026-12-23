"""
Draws the 2D art used by the logbook screen:
  - toolbar icons (ink line icons, 96 px, drawn at 4x and scaled down = smooth)
  - the electronic-symbols margin strip at the bottom of each page
  - prototype stickers

Run:   python3 gen_logbook_art.py <godot assets folder>
Needs: pip install pillow
"""
import math
import os
import sys
from PIL import Image, ImageDraw, ImageFont

INK, RED, TEAL, TAUPE, SNOW = "#29282A", "#A93A38", "#2F7690", "#A68577", "#F5EAD4"
S = 4                    # supersampling factor
N = 96                   # final icon size


def canvas(n=N):
    im = Image.new("RGBA", (n * S, n * S), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im)


def done(im, path, n=N):
    im.resize((n, n), Image.LANCZOS).save(path)


def P(*pts):            # scale points from a 96-grid to the supersampled canvas
    return [(x * S, y * S) for x, y in pts]


def line(d, pts, w=6, col=INK):
    d.line(P(*pts), fill=col, width=w * S, joint="curve")
    for x, y in pts:     # round caps
        r = w * S / 2
        d.ellipse([x * S - r, y * S - r, x * S + r, y * S + r], fill=col)


def rect(d, x0, y0, x1, y1, w=6, col=INK, fill=None, dash=False):
    if dash:
        for (a, b) in [((x0, y0), (x1, y0)), ((x1, y0), (x1, y1)), ((x1, y1), (x0, y1)), ((x0, y1), (x0, y0))]:
            L = math.dist(a, b)
            k = int(L // 10)
            for i in range(0, k, 2):
                t0, t1 = i / k, min(1, (i + 1) / k)
                line(d, [(a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0),
                         (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)], w, col)
        return
    d.rounded_rectangle([x0 * S, y0 * S, x1 * S, y1 * S], 6 * S, outline=col, width=w * S, fill=fill)


def icons(out):
    os.makedirs(out, exist_ok=True)
    # picture
    im, d = canvas(); rect(d, 14, 20, 82, 76)
    line(d, [(22, 68), (42, 46), (56, 60), (64, 52), (76, 66)], 5)
    d.ellipse(P((60, 30), (70, 40)), outline=INK, width=5 * S); done(im, f"{out}/picture.png")
    # pencil (draw)
    im, d = canvas()
    line(d, [(24, 72), (68, 28), (78, 38), (34, 82), (20, 84), (24, 72)], 6)
    line(d, [(60, 36), (70, 46)], 5); done(im, f"{out}/draw.png")
    # eraser
    im, d = canvas()
    line(d, [(18, 60), (50, 28), (78, 56), (52, 82), (30, 82), (18, 70), (18, 60)], 6)
    line(d, [(34, 44), (62, 72)], 5); line(d, [(52, 82), (84, 82)], 5); done(im, f"{out}/eraser.png")
    # select: dashed box + cursor
    im, d = canvas(); rect(d, 12, 12, 70, 70, 4, dash=True)
    d.polygon(P((44, 40), (80, 58), (64, 63), (74, 82), (66, 86), (56, 67), (46, 76)), fill=INK)
    done(im, f"{out}/select.png")
    # sticker: peeling square with smile
    im, d = canvas()
    line(d, [(16, 16), (80, 16), (80, 58), (58, 80), (16, 80), (16, 16)], 6)
    line(d, [(80, 58), (60, 60), (58, 80)], 5)
    d.ellipse(P((34, 34), (40, 40)), fill=INK); d.ellipse(P((52, 34), (58, 40)), fill=INK)
    d.arc([32 * S, 38 * S, 60 * S, 62 * S], 20, 160, fill=INK, width=5 * S); done(im, f"{out}/sticker.png")
    # line / arrow
    im, d = canvas(); line(d, [(18, 78), (76, 20)], 6); line(d, [(50, 20), (76, 20), (76, 46)], 6)
    done(im, f"{out}/line.png")
    # shapes
    im, d = canvas()
    d.ellipse(P((14, 14), (50, 50)), outline=INK, width=6 * S)
    line(d, [(56, 50), (80, 82), (32, 82), (56, 50)], 6)
    rect(d, 52, 14, 82, 42, 6); done(im, f"{out}/shape.png")
    # text color: "A" with bar   /   highlight: marker
    im, d = canvas(); line(d, [(26, 66), (48, 14), (70, 66)], 7); line(d, [(34, 48), (62, 48)], 6)
    done(im, f"{out}/text_color.png")
    im, d = canvas()
    line(d, [(30, 58), (58, 22), (76, 36), (48, 72), (30, 72), (30, 58)], 6); line(d, [(22, 84), (40, 84)], 6)
    done(im, f"{out}/highlight.png")
    # align left / center / right
    for name, xs in [("align_left", [(16, 80), (16, 56), (16, 80), (16, 62)]),
                     ("align_center", [(16, 80), (28, 68), (16, 80), (24, 72)]),
                     ("align_right", [(16, 80), (40, 80), (16, 80), (34, 80)])]:
        im, d = canvas()
        for i, (a, b) in enumerate(xs):
            line(d, [(a, 22 + i * 17), (b, 22 + i * 17)], 6)
        done(im, f"{out}/{name}.png")
    # size down / up
    for name, up in [("size_down", False), ("size_up", True)]:
        im, d = canvas()
        for i, x1 in enumerate([60, 48, 36]):
            line(d, [(14, 28 + i * 20), (x1, 28 + i * 20)], 6)
        line(d, [(74, 20), (74, 76)], 6)
        if up:
            line(d, [(62, 34), (74, 20), (86, 34)], 6)
        else:
            line(d, [(62, 62), (74, 76), (86, 62)], 6)
        done(im, f"{out}/{name}.png")
    # github-like octocat silhouette is a trademark: use a generic "branch" icon instead
    im, d = canvas()
    for c in [(28, 20), (28, 76), (70, 34)]:
        d.ellipse(P((c[0] - 9, c[1] - 9), (c[0] + 9, c[1] + 9)), outline=INK, width=6 * S)
    line(d, [(28, 29), (28, 67)], 6); line(d, [(70, 43), (70, 50), (32, 66)], 6)
    done(im, f"{out}/git.png")
    # zoom lens
    im, d = canvas()
    d.ellipse(P((14, 14), (62, 62)), outline=INK, width=7 * S)
    line(d, [(56, 56), (82, 82)], 10); line(d, [(28, 38), (48, 38)], 5); line(d, [(38, 28), (38, 48)], 5)
    done(im, f"{out}/zoom.png")
    # speaker: read out loud
    im, d = canvas()
    d.polygon(P((14, 38), (28, 38), (48, 20), (48, 76), (28, 58), (14, 58)), fill=INK)
    line(d, [(14, 38), (28, 38), (48, 20), (48, 76), (28, 58), (14, 58), (14, 38)], 4)
    d.arc([42 * S, 34 * S, 66 * S, 62 * S], -60, 60, fill=INK, width=6 * S)
    d.arc([42 * S, 20 * S, 84 * S, 76 * S], -55, 55, fill=INK, width=6 * S); done(im, f"{out}/speaker.png")
    # chevron (dropdown marker) and page arrows
    im, d = canvas(); d.polygon(P((24, 36), (72, 36), (48, 64)), fill=INK); done(im, f"{out}/chevron.png")


def symbols(path):
    """Electronic component symbols joined by a wire (page bottom margin)."""
    w, h = 1200, 60
    im = Image.new("RGBA", (w * 2, h * 2), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    col, lw = (166, 133, 119, 255), 4
    y = h                       # middle (in 2x pixels)

    def L(*pts):
        d.line([(x * 2, yy * 2) for x, yy in pts], fill=col, width=lw, joint="curve")

    def dot(x):
        d.ellipse([x * 2 - 6, y - 6, x * 2 + 6, y + 6], fill=col)
    cy = h / 2
    x = 10
    parts = ["res", "dot", "led", "dot", "cap", "dot", "opamp", "dot", "diode", "dot",
             "ind", "dot", "res", "dot", "led", "dot", "cap", "dot", "gnd"]
    for p in parts:
        if p == "dot":
            L((x, cy), (x + 14, cy)); dot(x + 14); x += 28; L((x - 14, cy), (x, cy)); continue
        if p == "res":
            pts = [(x, cy)] + [(x + 8 + i * 8, cy + (-10 if i % 2 == 0 else 10)) for i in range(6)] + [(x + 64, cy)]
            L(*pts); x += 64
        elif p == "cap":
            L((x, cy), (x + 22, cy)); L((x + 22, cy - 16), (x + 22, cy + 16))
            L((x + 32, cy - 16), (x + 32, cy + 16)); L((x + 32, cy), (x + 54, cy)); x += 54
        elif p in ("diode", "led"):
            L((x, cy), (x + 16, cy)); L((x + 16, cy - 14), (x + 16, cy + 14), (x + 40, cy), (x + 16, cy - 14))
            L((x + 40, cy - 14), (x + 40, cy + 14)); L((x + 40, cy), (x + 58, cy))
            if p == "led":
                for k in (0, 10):
                    L((x + 28 + k, cy - 16), (x + 38 + k, cy - 28)); L((x + 32 + k, cy - 28), (x + 38 + k, cy - 28), (x + 38 + k, cy - 22))
            x += 58
        elif p == "opamp":
            L((x, cy), (x + 14, cy)); L((x + 14, cy - 22), (x + 14, cy + 22), (x + 52, cy), (x + 14, cy - 22))
            L((x + 18, cy - 9), (x + 26, cy - 9)); L((x + 18, cy + 9), (x + 26, cy + 9)); L((x + 22, cy + 5), (x + 22, cy + 13))
            L((x + 52, cy), (x + 68, cy)); x += 68
        elif p == "ind":
            L((x, cy), (x + 8, cy))
            for i in range(4):
                d.arc([(x + 8 + i * 14) * 2, (cy - 8) * 2, (x + 22 + i * 14) * 2, (cy + 8) * 2], 180, 360, fill=col, width=lw)
            L((x + 64, cy), (x + 72, cy)); x += 72
        elif p == "gnd":
            L((x, cy), (x + 16, cy), (x + 16, cy + 6)); L((x + 4, cy + 6), (x + 28, cy + 6))
            L((x + 9, cy + 12), (x + 23, cy + 12)); L((x + 13, cy + 18), (x + 19, cy + 18)); x += 30
    im = im.crop((0, 0, int(x * 2 + 10), h * 2)).resize((int(x + 5), h), Image.LANCZOS)
    im.save(path)


def stickers(out, font):
    os.makedirs(out, exist_ok=True)
    # "IT WORKS!" red seal
    n = 360
    im = Image.new("RGBA", (n, n), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    pts = [(n / 2 + (170 if i % 2 == 0 else 150) * math.cos(i * math.pi / 24),
            n / 2 + (170 if i % 2 == 0 else 150) * math.sin(i * math.pi / 24)) for i in range(48)]
    d.polygon(pts, fill=RED)
    d.ellipse([50, 50, n - 50, n - 50], outline=SNOW, width=6)
    f = ImageFont.truetype(font, 64)
    for txt, y in [("IT", 120), ("WORKS!", 190)]:
        tw = d.textlength(txt, font=f); d.text(((n - tw) / 2, y - 32), txt, font=f, fill=SNOW)
    im.save(f"{out}/it_works.png")
    # "TESTED" teal stamp
    im = Image.new("RGBA", (420, 200), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    d.rounded_rectangle([8, 8, 412, 192], 18, outline=TEAL, width=10)
    d.rounded_rectangle([24, 24, 396, 176], 10, outline=TEAL, width=4)
    f = ImageFont.truetype(font, 92); tw = d.textlength("TESTED", font=f)
    d.text(((420 - tw) / 2, 40), "TESTED", font=f, fill=TEAL)
    im = im.rotate(-6, expand=True, resample=Image.BICUBIC); im.save(f"{out}/tested.png")


if __name__ == "__main__":
    root = sys.argv[1] if len(sys.argv) > 1 else "."
    icons(f"{root}/ui/icons")
    symbols(f"{root}/textures/logbook/margin_symbols.png")
    stickers(f"{root}/textures/stickers", f"{root}/fonts/AbrilFatface-Regular.ttf")
    print("logbook art written")
