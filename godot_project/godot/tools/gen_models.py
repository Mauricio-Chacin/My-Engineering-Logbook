"""
Generates the low-poly GLB models used by the Godot project.

Run from anywhere:   python3 gen_models.py <output_dir>
Needs:               pip install trimesh numpy

Every model is built from simple prisms (boxes, rounded slabs, low-poly
cylinders). Parts that share a color are merged into one mesh, so each model
costs only a few draw calls. Colors come from the project palette and are
stored as glTF material base colors; in Godot, ToonModel.cs reads those colors
and swaps in the toon shader.

Units are meters, Y is up, the "front" of every model faces +Z.
"""
import math
import sys

import numpy as np
import trimesh
from trimesh.visual.material import PBRMaterial

# --- Palette (design/palette.png) -------------------------------------------
PAL = {
    "sky": "#3C89A4", "teal": "#2F7690", "pale_sky": "#7FB1BD",
    "smoke": "#897D92", "red": "#A93A38", "brick": "#733230",
    "coral": "#CE6B59", "pink": "#D97688", "sand": "#D6B395",
    "snow": "#F5EAD4", "paper": "#E8D9C0", "fern": "#3A5849",
    "moss": "#9CA372", "taupe": "#A68577", "ink": "#29282A",
    # Two helper tones derived from the palette (darker sand for cork/wood).
    "cork": "#C49A72", "wood_dark": "#8C6650",
}


def rgba(name):
    """Palette hex -> glTF color. glTF stores colors in LINEAR space, so the
    sRGB hex values are converted, otherwise they import washed out."""
    h = PAL[name].lstrip("#")
    srgb = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in srgb]
    return lin + [1.0]


# --- Primitive builders ------------------------------------------------------
def box(size, center):
    """Axis-aligned box. size=(x,y,z), center=(x,y,z)."""
    m = trimesh.creation.box(extents=size)
    m.apply_translation(center)
    return m


def prism(points_xz, y0, y1):
    """Extrude a CONVEX 2D outline (in the XZ plane) from y0 to y1."""
    n = len(points_xz)
    bottom = [(x, y0, z) for x, z in points_xz]
    top = [(x, y1, z) for x, z in points_xz]
    verts = np.array(bottom + top, dtype=float)
    faces = []
    for i in range(1, n - 1):          # caps as triangle fans
        faces.append([0, i + 1, i])        # bottom (faces down)
        faces.append([n, n + i, n + i + 1])  # top (faces up)
    for i in range(n):                 # side walls
        j = (i + 1) % n
        faces.append([i, j, n + j])
        faces.append([i, n + j, n + i])
    # Convex shape: make every face point away from the center (outward).
    faces = np.array(faces)
    c = verts.mean(axis=0)
    tri = verts[faces]
    normal = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    inward = np.einsum("ij,ij->i", normal, tri.mean(axis=1) - c) < 0
    faces[inward] = faces[inward][:, ::-1]
    return trimesh.Trimesh(verts, faces, process=True)


def rounded_rect(w, d, r, seg=3, cx=0.0, cz=0.0):
    """Outline of a rectangle w x d with rounded corners (seg steps each)."""
    pts = []
    corners = [(w / 2 - r, d / 2 - r, 0), (-w / 2 + r, d / 2 - r, 90),
               (-w / 2 + r, -d / 2 + r, 180), (w / 2 - r, -d / 2 + r, 270)]
    for x, z, a0 in corners:
        for s in range(seg + 1):
            a = math.radians(a0 + 90 * s / seg)
            pts.append((cx + x + r * math.cos(a), cz + z + r * math.sin(a)))
    return pts


def cylinder(radius, height, center, sections=8, axis="y"):
    m = trimesh.creation.cylinder(radius=radius, height=height, sections=sections)
    if axis == "x":
        m.apply_transform(trimesh.transformations.rotation_matrix(math.pi / 2, [0, 1, 0]))
    elif axis == "y":
        m.apply_transform(trimesh.transformations.rotation_matrix(math.pi / 2, [1, 0, 0]))
    m.apply_translation(center)
    return m


def beam(p0, p1, thickness):
    """Thin box from p0 to p1 (used for strings)."""
    p0, p1 = np.array(p0, float), np.array(p1, float)
    v = p1 - p0
    length = np.linalg.norm(v)
    m = trimesh.creation.box(extents=[length, thickness, thickness])
    # rotate +X onto v
    m.apply_transform(trimesh.geometry.align_vectors([1, 0, 0], v / length))
    m.apply_translation((p0 + p1) / 2)
    return m


# --- Model assembly ----------------------------------------------------------
GRID, CELL = 8, 32          # color atlas: 8 x 8 swatches of 32 px = 256 x 256 px


def outline_hull(mesh, width):
    """Inverted-hull outline: a copy of the part pushed outward by `width` with
    its faces flipped. The renderer then only draws the rim that sticks out
    behind the object, which reads as an ink outline."""
    m = mesh.copy()
    m.merge_vertices()
    fn = m.face_normals
    out = m.vertices.copy()
    for vi, faces in enumerate(m.vertex_faces):
        normals = []
        for f in faces[faces >= 0]:          # distinct planes touching this vertex
            if all(np.dot(fn[f], n) < 0.95 for n in normals):
                normals.append(fn[f])
        # offset d with d . n = width for every plane -> every face moves out by width
        A = np.array(normals)
        d, *_ = np.linalg.lstsq(A, np.full(len(A), width), rcond=None)
        out[vi] += d
    return trimesh.Trimesh(out, m.faces[:, ::-1], process=False)


class Model:
    """Collects parts, then writes ONE textured mesh (+ an outline mesh).

    UV texture atlas: every color used by the model becomes a small square
    (swatch) in a 256 x 256 texture, and each face's UVs point at its swatch.
    The model then needs a single material and a single draw call, and it can
    be recolored later just by editing or swapping that texture.
    """

    def __init__(self, outline=0.004):
        self.parts = []          # (color, mesh)
        self.hulls = []
        self.outline = outline

    def add(self, color, mesh, outline=False):
        self.parts.append((color, mesh))
        if outline and self.outline > 0:
            self.hulls.append(outline_hull(mesh, self.outline))

    def export(self, path, atlas_dir=None):
        from PIL import Image
        colors = list(dict.fromkeys(c for c, _ in self.parts))
        assert len(colors) <= GRID * GRID
        atlas = Image.new("RGB", (GRID * CELL, GRID * CELL), PAL["ink"])
        meshes = []
        for i, color in enumerate(colors):
            cx, cy = i % GRID, i // GRID
            atlas.paste(PAL[color], (cx * CELL, cy * CELL, (cx + 1) * CELL, (cy + 1) * CELL))
            m = trimesh.util.concatenate([mesh for c, mesh in self.parts if c == color])
            m.unmerge_vertices()   # one normal per face = crisp, flat low-poly look
            # glTF UV origin is top-left; point every vertex at the swatch center.
            uv = np.tile([(cx + 0.5) / GRID, 1 - (cy + 0.5) / GRID], (len(m.vertices), 1))
            m.visual = trimesh.visual.TextureVisuals(uv=uv)
            meshes.append(m)
        body = trimesh.util.concatenate(meshes)
        body.visual = trimesh.visual.TextureVisuals(
            uv=body.visual.uv,
            material=PBRMaterial(name="atlas", baseColorTexture=atlas,
                                 metallicFactor=0.0, roughnessFactor=1.0))
        scene = trimesh.Scene()
        scene.add_geometry(body, node_name="body", geom_name="body")
        tris = len(body.faces)
        if self.hulls:
            hull = trimesh.util.concatenate(self.hulls)
            hull.unmerge_vertices()
            # Named "outline": ToonMaterials.cs gives it the flat ink material.
            hull.visual = trimesh.visual.TextureVisuals(material=PBRMaterial(
                name="outline", baseColorFactor=rgba("ink")))
            scene.add_geometry(hull, node_name="outline", geom_name="outline")
            tris += len(hull.faces)
        scene.export(path, include_normals=True)
        if atlas_dir:
            atlas.save(f"{atlas_dir}/{path.split('/')[-1][:-4]}_atlas.png")
        print(f"{path}: {len(colors)} colors, {tris} triangles")


def make_desk():
    """Standing desk with a hanging drawer and a height keypad."""
    m = Model(outline=0.006)
    W, D, H, T = 1.60, 0.75, 0.74, 0.04       # top width, depth, height, thickness
    m.add("sand", prism(rounded_rect(W, D, 0.03, 2), H - T, H), outline=True)
    m.add("wood_dark", prism(rounded_rect(W - 0.01, D - 0.01, 0.03, 2), H - T - 0.008, H - T))
    for sx in (-1, 1):
        x = sx * (W / 2 - 0.18)
        m.add("ink", box((0.09, 0.40, 0.06), (x, 0.24, 0)), outline=True)           # lower column
        m.add("smoke", box((0.075, 0.32, 0.05), (x, H - T - 0.17, 0)), outline=True)  # upper column
        m.add("ink", box((0.07, 0.04, D - 0.05), (x, 0.02, 0)), outline=True)         # foot
        m.add("ink", box((0.08, 0.03, D - 0.12), (x, H - T - 0.03, 0)))  # top bracket
    m.add("ink", box((W - 0.42, 0.05, 0.05), (0, H - T - 0.06, -0.12)), outline=True)  # crossbar
    # Drawer under the top, right of center (as in the sketch).
    dx, dw = 0.30, 0.48
    m.add("taupe", box((dw, 0.10, D - 0.15), (dx, H - T - 0.06, -0.03)), outline=True)
    m.add("sand", box((dw - 0.02, 0.085, 0.015), (dx, H - T - 0.06, D / 2 - 0.10)))
    m.add("ink", box((0.16, 0.014, 0.02), (dx, H - T - 0.055, D / 2 - 0.085)))
    # Height keypad (the "oooo" panel), front-left under the top.
    kx = -0.40
    m.add("ink", box((0.16, 0.03, 0.06), (kx, H - T - 0.02, D / 2 - 0.06)))
    for i in range(4):
        m.add("snow", cylinder(0.008, 0.006, (kx - 0.05 + i * 0.033, H - T - 0.02, D / 2 - 0.028), 6, "z"))
    return m


def make_logbook():
    """Black hardcover pocket notebook, elastic band, ribbon (A5-ish)."""
    m = Model(outline=0.0015)
    w, d = 0.15, 0.21       # x: width (spine at -x), z: height of the page
    cover_t, block_t = 0.003, 0.016
    r = 0.012
    # Covers (rounded) and spine.
    m.add("ink", prism(rounded_rect(w, d, r, 3), 0, cover_t), outline=True)
    m.add("ink", prism(rounded_rect(w, d, r, 3), cover_t + block_t, 2 * cover_t + block_t), outline=True)
    m.add("ink", box((0.006, block_t + 2 * cover_t, d - 0.004), (-w / 2 + 0.003, cover_t + block_t / 2, 0)), outline=True)
    # Page block, inset from the cover edges.
    m.add("snow", prism(rounded_rect(w - 0.012, d - 0.008, r * 0.7, 3, cx=0.002), cover_t, cover_t + block_t), outline=True)
    # Elastic band wraps the book vertically, near the open edge.
    bx = w / 2 - 0.022
    tt = 2 * cover_t + block_t
    m.add("brick_band", box((0.006, 0.0015, d + 0.002), (bx, tt + 0.0007, 0)))
    m.add("brick_band", box((0.006, 0.0015, d + 0.002), (bx, -0.0007, 0)))
    m.add("brick_band", box((0.006, tt + 0.003, 0.0015), (bx, tt / 2, d / 2 + 0.0008)))
    m.add("brick_band", box((0.006, tt + 0.003, 0.0015), (bx, tt / 2, -d / 2 - 0.0008)))
    # Ribbon bookmark peeking out the bottom.
    m.add("brick", box((0.006, 0.0012, 0.03), (0.01, cover_t + 0.004, d / 2 + 0.01)))
    return m


def make_corkboard():
    """Cork board: wood frame and the cork. It starts empty: the achievements
    (paper + polaroid + red thread) are drawn on it by the app (Achievements/).
    The board stands in the XY plane, its face toward +Z."""
    m = Model(outline=0.004)
    W, H, T = 1.30, 0.85, 0.03
    m.add("wood_dark", box((W, H, T), (0, 0, 0)), outline=True)
    m.add("cork", box((W - 0.08, H - 0.08, 0.01), (0, 0, T / 2 + 0.002)))
    # a lighter top edge on the frame, like the mockup's wood grain
    m.add("taupe", box((W - 0.02, 0.012, T + 0.002), (0, H / 2 - 0.012, 0)))
    return m


def make_door_frame():
    """The back door's frame (casing), the doormat and a light switch.
    Origin on the floor at the middle of the doorway; front faces +Z.
    The door itself is door_slab.glb (it swings on its hinge)."""
    m = Model(outline=0.004)
    W, H, C, T = 0.92, 2.04, 0.07, 0.035      # doorway width / height, casing width / depth
    m.add("snow", box((C, H + C, T), (-W / 2 - C / 2, (H + C) / 2, T / 2)), outline=True)
    m.add("snow", box((C, H + C, T), (W / 2 + C / 2, (H + C) / 2, T / 2)), outline=True)
    m.add("snow", box((W + 2 * C, C, T), (0, H + C / 2, T / 2)), outline=True)
    # doorway shadow behind the slab (seen when the door opens: daylight is a separate quad)
    m.add("ink", box((W, H, 0.004), (0, H / 2, 0.002)))
    # doormat on the floor in front of the door
    m.add("teal", box((0.80, 0.012, 0.46), (0, 0.006, 0.33)), outline=True)
    m.add("pale_sky", box((0.70, 0.014, 0.012), (0, 0.007, 0.15)))
    m.add("pale_sky", box((0.70, 0.014, 0.012), (0, 0.007, 0.51)))
    m.add("pale_sky", box((0.012, 0.014, 0.37), (-0.35, 0.007, 0.33)))
    m.add("pale_sky", box((0.012, 0.014, 0.37), (0.35, 0.007, 0.33)))
    # light switch left of the door
    m.add("snow", box((0.08, 0.12, 0.012), (-W / 2 - 0.25, 1.15, 0.006)), outline=True)
    m.add("paper", box((0.022, 0.045, 0.014), (-W / 2 - 0.25, 1.15, 0.01)))
    return m


def make_door_slab():
    """The door leaf. Origin = the hinge (left edge, floor); front faces +Z,
    so a turn around Y swings it open."""
    m = Model(outline=0.004)
    W, H, T = 0.90, 2.02, 0.04
    m.add("sky", box((W, H, T), (W / 2, H / 2, T / 2)), outline=True)
    # two raised panels (a little darker) and their ink grooves
    for y0, y1 in ((1.05, 1.86), (0.16, 0.92)):
        m.add("teal", box((W - 0.22, y1 - y0, 0.012), (W / 2, (y0 + y1) / 2, T + 0.006)), outline=True)
    # brass knob and its rose, on the opening side
    m.add("mustard", cylinder(0.035, 0.012, (W - 0.09, 1.0, T + 0.006), 10, "z"))
    m.add("mustard", cylinder(0.028, 0.05, (W - 0.09, 1.0, T + 0.035), 10, "z"), outline=True)
    # hinges
    for y in (0.3, 1.0, 1.7):
        m.add("ink", box((0.02, 0.09, T + 0.006), (0.01, y, T / 2)))
    return m


# Placeholders (simple stand-ins until they get proper models) --------------
def make_laptop():
    m = Model(outline=0.002)
    m.add("smoke", prism(rounded_rect(0.32, 0.22, 0.01, 2), 0, 0.012), outline=True)
    m.add("ink", box((0.27, 0.002, 0.10), (0, 0.013, -0.03)))       # keyboard
    m.add("taupe", box((0.09, 0.002, 0.05), (0, 0.013, 0.06)))      # trackpad
    lid = trimesh.util.concatenate([box((0.32, 0.21, 0.008), (0, 0.105, 0))])
    screen = box((0.29, 0.18, 0.002), (0, 0.105, 0.005))
    rot = trimesh.transformations.rotation_matrix(math.radians(-15), [1, 0, 0])
    for part in (lid, screen):
        part.apply_transform(rot)
        part.apply_translation((0, 0.012, -0.11))
    m.add("smoke", lid, outline=True)
    m.add("sky", screen)
    return m


def make_cutting_board():
    """Green self-healing cutting mat (72 x 42 cm). The customize tools sit on
    its corners and the logbook goes in the middle (Customize screen); it is
    big enough for the largest logbook (21 x 29.7 cm) plus the 4 tools."""
    m = Model(outline=0.002)
    W, D = MAT_W, MAT_D
    m.add("fern", prism(rounded_rect(W, D, 0.012, 2), 0, 0.004), outline=True)
    for i in range(1, int(W * 100)):              # faint 1 cm grid, brighter every 5 cm
        if i % 5:
            m.add("mat_fine", box((0.0008, 0.0006, D - 0.02), (-W / 2 + i * 0.01, 0.0043, 0)))
    for i in range(1, int(D * 100)):
        if i % 5:
            m.add("mat_fine", box((W - 0.02, 0.0006, 0.0008), (0, 0.0043, -D / 2 + i * 0.01)))
    for i in range(1, int(W * 20)):
        m.add("moss", box((0.0015, 0.001, D - 0.02), (-W / 2 + i * 0.05, 0.0045, 0)))
    for i in range(1, int(D * 20) + 1):
        if -D / 2 + i * 0.05 < D / 2 - 0.01:
            m.add("moss", box((W - 0.02, 0.001, 0.0015), (0, 0.0045, -D / 2 + i * 0.05)))
    return m


# --- Customize tools (they lie on the cutting mat) -------------------------
MAT_W, MAT_D = 0.72, 0.42


def ellipse(rx, rz, n=14, cx=0.0, cz=0.0):
    """Outline of an ellipse (convex, so prism() can extrude it)."""
    return [(cx + rx * math.cos(2 * math.pi * i / n), cz + rz * math.sin(2 * math.pi * i / n)) for i in range(n)]


def make_ruler():
    """Wooden 17 cm ruler with tick marks and a hanging hole."""
    m = Model(outline=0.0012)
    L, Wd, T = 0.17, 0.03, 0.003
    m.add("sand", prism(rounded_rect(L, Wd, 0.003, 2), 0, T), outline=True)
    for i in range(33):                          # tick every 5 mm, long every 1 cm
        x = -L / 2 + 0.006 + i * 0.005
        long_tick = i % 2 == 0
        tl = 0.009 if long_tick else 0.005
        m.add("ink", box((0.0007, 0.0004, tl), (x, T + 0.0002, -Wd / 2 + tl / 2)))
    m.add("fern", cylinder(0.0032, 0.0006, (L / 2 - 0.009, T + 0.0003, 0.004), 8))  # hole
    return m


def make_sticker_pack():
    """Sticker sheet card (10 x 13 cm) with a red header and a few stickers."""
    m = Model(outline=0.0012)
    W, D, T = 0.10, 0.13, 0.003
    m.add("snow", prism(rounded_rect(W, D, 0.004, 2), 0, T), outline=True)
    m.add("red", box((W - 0.004, 0.0006, 0.03), (0, T + 0.0003, -D / 2 + 0.017)))
    m.add("snow_dim", box((W - 0.03, 0.0004, 0.003), (-0.008, T + 0.0008, -D / 2 + 0.012)))  # "STICKERS"
    top = T + 0.0006
    m.add("red", cylinder(0.014, 0.0012, (-0.025, top, -0.012), 12), outline=True)        # "IT WORKS" seal
    m.add("mustard", cylinder(0.013, 0.0012, (0.025, top, -0.012), 12), outline=True)     # smiley
    m.add("ink", box((0.012, 0.0004, 0.0015), (0.025, top + 0.0008, -0.006)))
    m.add("pink", cylinder(0.007, 0.0012, (-0.031, top, 0.028), 10), outline=True)        # heart (2 bumps + tip)
    m.add("pink", cylinder(0.007, 0.0012, (-0.019, top, 0.028), 10), outline=True)
    m.add("pink", prism([(-0.038, 0.031), (-0.012, 0.031), (-0.025, 0.045)], top - 0.0006, top + 0.0006))
    m.add("moss", prism([(0.0, 0.040), (0.010, 0.018), (0.020, 0.040)], top - 0.0006, top + 0.0006), outline=True)  # star
    m.add("moss", prism([(-0.002, 0.026), (0.022, 0.026), (0.010, 0.046)], top - 0.0006, top + 0.0006))
    m.add("sky", prism([(0.034, 0.016), (0.040, 0.016), (0.034, 0.034), (0.028, 0.034)], top - 0.0006, top + 0.0006), outline=True)  # bolt
    return m


def make_palette():
    """Wooden paint palette (tilted a bit when placed) with blobs and 2 brushes."""
    m = Model(outline=0.0012)
    T = 0.004
    m.add("sand", prism(ellipse(0.07, 0.05, 16), 0, T), outline=True)
    m.add("fern", prism(ellipse(0.009, 0.008, 10, -0.045, 0.012), T, T + 0.0005))  # thumb hole
    blobs = [("red", -0.040, -0.022), ("mustard", -0.012, -0.036), ("sky", 0.018, -0.034),
             ("moss", 0.045, -0.012), ("pink", 0.046, 0.018), ("snow", 0.022, 0.034)]
    for c, x, z in blobs:
        m.add(c, prism(ellipse(0.0085, 0.0075, 9, x, z), T, T + 0.002), outline=True)
    for (c, p0, p1) in [("red", (-0.050, 0.045), (0.030, -0.040)), ("sky", (-0.030, 0.055), (0.060, 0.010))]:
        y = T + 0.0055                  # above the paint blobs (no clipping)
        a, b = np.array(p0), np.array(p1)
        tip = a + (b - a) * 0.18        # bristles: first 8 %, metal ferrule: 8..18 %
        fer = a + (b - a) * 0.08
        m.add(c, beam((tip[0], y, tip[1]), (b[0], y, b[1]), 0.004), outline=True)   # handle
        m.add("smoke", beam((fer[0], y, fer[1]), (tip[0], y, tip[1]), 0.005))       # ferrule
        m.add("ink", beam((a[0], y, a[1]), (fer[0], y, fer[1]), 0.0045))            # bristles
    return m


def make_paper_organizer():
    """Paper & cover organizer: a pocket folder with sheets and two covers."""
    m = Model(outline=0.0012)
    import trimesh.transformations as tf

    def sheet(color, w, d, x, z, yaw, y, lines=None):
        s = box((w, 0.001, d), (0, 0, 0))
        parts = [(color, s)]
        if lines == "lined":
            for i in range(6):
                parts.append(("pale_sky", box((w - 0.008, 0.0003, 0.0007), (0, 0.0007, -d / 2 + 0.012 + i * 0.009))))
        if lines == "grid":
            for i in range(5):
                parts.append(("pale_sky", box((0.0006, 0.0003, d - 0.006), (-w / 2 + 0.008 + i * 0.008, 0.0007, 0))))
                parts.append(("pale_sky", box((w - 0.006, 0.0003, 0.0006), (0, 0.0007, -d / 2 + 0.008 + i * 0.008))))
        if lines == "dots":
            for i in range(4):
                for j in range(6):
                    parts.append(("smoke", box((0.0012, 0.0003, 0.0012), (-w / 2 + 0.008 + i * 0.009, 0.0007, -d / 2 + 0.01 + j * 0.009))))
        M = tf.rotation_matrix(yaw, [0, 1, 0])
        M[:3, 3] = (x, y, z)
        for c, p in parts:
            p.apply_transform(M)
            m.add(c, p, outline=(p is s))

    sheet("brick", 0.05, 0.08, -0.050, -0.005, 0.20, 0.001)               # leather cover
    sheet("snow", 0.04, 0.075, -0.025, -0.015, 0.10, 0.003, "grid")
    sheet("snow", 0.04, 0.075, 0.002, -0.018, 0.0, 0.005, "lined")
    sheet("snow", 0.04, 0.075, 0.030, -0.015, -0.12, 0.007, "dots")
    sheet("teal", 0.045, 0.07, 0.055, 0.0, -0.30, 0.009)                  # fabric cover
    # Front pocket (covers the lower half of the sheets).
    m.add("taupe", box((0.15, 0.014, 0.05), (0, 0.007, 0.035)), outline=True)
    m.add("smoke", box((0.146, 0.0008, 0.004), (0, 0.0144, 0.012)))
    m.add("snow", box((0.05, 0.0008, 0.016), (0, 0.0144, 0.036)), outline=True)      # label
    m.add("red", box((0.13, 0.0006, 0.0012), (0, 0.0145, 0.053)))                     # string
    m.add("red", cylinder(0.003, 0.0012, (0, 0.0148, 0.053), 8))
    return m


def make_chair():
    m = Model(outline=0.005)
    m.add("ink", cylinder(0.03, 0.40, (0, 0.25, 0), 6))
    for i in range(5):
        a = i * 2 * math.pi / 5
        m.add("ink", beam((0, 0.05, 0), (0.28 * math.cos(a), 0.04, 0.28 * math.sin(a)), 0.035))
    m.add("teal", prism(rounded_rect(0.48, 0.46, 0.06, 2), 0.45, 0.53), outline=True)
    m.add("teal", box((0.46, 0.50, 0.06), (0, 0.80, 0.22)), outline=True)
    m.add("ink", box((0.05, 0.03, 0.30), (-0.26, 0.68, 0.02)))
    m.add("ink", box((0.05, 0.03, 0.30), (0.26, 0.68, 0.02)))
    return m


def make_bookshelf():
    """Empty wooden bookshelf against the right wall (open side faces -X).
    The user's logbooks are placed on its 5 shelves by the app
    (scripts/Shelf/ShelfBooks.cs), so the model has no books of its own."""
    m = Model(outline=0.006)
    W, H, D = 0.35, 1.9, 1.1      # deep along Z: it stands against the right wall
    m.add("shelf_wood", box((W, 0.03, D), (0, 0.015, 0)), outline=True)
    m.add("shelf_wood", box((W, 0.03, D), (0, H - 0.015, 0)), outline=True)
    m.add("shelf_wood", box((W, H, 0.03), (0, H / 2, -D / 2 + 0.015)), outline=True)
    m.add("shelf_wood", box((W, H, 0.03), (0, H / 2, D / 2 - 0.015)), outline=True)
    m.add("shelf_back", box((0.02, H, D), (0.16, H / 2, 0)), outline=True)
    for s in range(5):
        y = 0.03 + s * 0.37
        m.add("shelf_light", box((W, 0.025, D), (0, y, 0)), outline=True)
    return m


def make_logbook_open():
    """The same logbook lying open (for the Log screen later).
    Spine along Z at x = 0; each half rises slightly toward the spine."""
    m = Model(outline=0.0015)
    w, d, cover_t, half_t = 0.15, 0.21, 0.003, 0.008
    for side in (-1, 1):
        tilt = trimesh.transformations.rotation_matrix(math.radians(-4 * side), [0, 0, 1])
        cover = prism(rounded_rect(w, d, 0.012, 3, cx=side * w / 2), 0, cover_t)
        pages = box((w - 0.008, half_t, d - 0.008), (side * (w / 2 - 0.002), cover_t + half_t / 2, 0))
        lines = [box((w - 0.04, 0.0006, 0.0025), (side * (w / 2 + 0.004), cover_t + half_t + 0.0003, -0.08 + i * 0.016))
                 for i in range(11)]
        for part in [cover, pages] + lines:
            part.apply_transform(tilt)
        m.add("ink", cover, outline=True)
        m.add("snow", pages, outline=True)
        for ln in lines:
            m.add("pale_sky", ln)
    # Ribbon across the right page, elastic band resting beside the book.
    m.add("brick", box((0.006, 0.0012, d + 0.03), (0.04, cover_t + half_t + 0.004, 0.015)))
    m.add("brick_band", box((0.006, 0.002, d + 0.002), (w + 0.012, 0.001, 0)))
    return m


def make_plant():
    """Potted plant: tapered pot, soil and a crown of low-poly leaves.
    Meant for the monochromatic (same-hue) shading."""
    m = Model(outline=0.004)
    n = 8
    ring = lambda r, y: [(r * math.cos(2 * math.pi * i / n), y, r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    m.add("coral", trimesh.convex.convex_hull(ring(0.10, 0.0) + ring(0.14, 0.26)), outline=True)
    m.add("red", trimesh.convex.convex_hull(ring(0.145, 0.24) + ring(0.145, 0.29)), outline=True)   # rim
    m.add("wood_dark", cylinder(0.13, 0.01, (0, 0.285, 0), 8))                                  # soil
    rng = np.random.default_rng(3)
    for i in range(9):
        a = i * 2 * math.pi / 9 + rng.uniform(-0.2, 0.2)
        length = rng.uniform(0.35, 0.55)
        lift = rng.uniform(0.6, 1.1)            # radians up from horizontal
        # A leaf = flat diamond with a little thickness (convex, so outlines work).
        leaf = trimesh.convex.convex_hull([
            (0, 0, 0), (length * 0.45, 0, 0.07), (length * 0.45, 0, -0.07), (length, 0, 0),
            (length * 0.45, 0.012, 0)])
        leaf.apply_transform(trimesh.transformations.rotation_matrix(lift, [0, 0, 1]))
        leaf.apply_transform(trimesh.transformations.rotation_matrix(a, [0, 1, 0]))
        leaf.apply_translation((0, 0.28, 0))
        m.add("fern" if i % 2 else "moss", leaf, outline=True)
    return m


# --- Animated logbook rig (used by the Log screen) ---------------------------
# Three parts that Godot moves separately. All share these sizes, and the
# origin of every part is ON THE SPINE (x = 0), so the cover can rotate there.
BOOK_W, BOOK_D, COVER_T, BLOCK_T = 0.15, 0.21, 0.003, 0.008


def make_logbook_back():
    """Back cover + right page block + ribbon. Lies at x = 0 .. +W."""
    w, d, ct, bt = BOOK_W, BOOK_D, COVER_T, BLOCK_T
    m = Model(outline=0.0015)
    m.add("ink", prism(rounded_rect(w, d, 0.012, 3, cx=w / 2), 0, ct), outline=True)
    m.add("snow", box((w - 0.006, bt, d - 0.008), ((w - 0.006) / 2 + 0.002, ct + bt / 2, 0)), outline=True)
    top = ct + bt + 0.0012           # just above the page surface
    m.add("brick", beam((0.008, top, -d / 2 + 0.01), (0.008, top, d / 2), 0.006))
    m.add("brick", beam((0.008, top, d / 2), (0.014, 0.001, d / 2 + 0.045), 0.006))
    return m


def make_logbook_front():
    """Front cover + left page block, modeled OPEN (x = -W .. 0).
    Godot rotates it 180 degrees around the spine to close the book."""
    w, d, ct, bt = BOOK_W, BOOK_D, COVER_T, BLOCK_T
    m = Model(outline=0.0015)
    m.add("ink", prism(rounded_rect(w, d, 0.012, 3, cx=-w / 2), 0, ct), outline=True)
    m.add("snow", box((w - 0.006, bt, d - 0.008), (-(w - 0.006) / 2 - 0.002, ct + bt / 2, 0)), outline=True)
    return m


def make_logbook_band():
    """Elastic band around the CLOSED book (hidden when it opens)."""
    w, d, ct, bt = BOOK_W, BOOK_D, COVER_T, BLOCK_T
    h = 2 * (ct + bt)
    m = Model(outline=0)
    x = w - 0.022
    m.add("brick_band", box((0.006, 0.0015, d + 0.002), (x, h + 0.0007, 0)))
    m.add("brick_band", box((0.006, 0.0015, d + 0.002), (x, -0.0007, 0)))
    m.add("brick_band", box((0.006, h + 0.003, 0.0015), (x, h / 2, d / 2 + 0.0008)))
    m.add("brick_band", box((0.006, h + 0.003, 0.0015), (x, h / 2, -d / 2 - 0.0008)))
    return m


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    only = sys.argv[2:]          # optional: names of the models to rebuild (default: all)
    PAL["brick_band"] = "#47454A"
    PAL["shelf_wood"] = "#8B5A3C"     # bookshelf (matches the approved mockups)
    PAL["shelf_light"] = "#A87452"
    PAL["shelf_back"] = "#5C3526"
    PAL["mustard"] = "#D9A93C"        # yellow paint / smiley sticker
    PAL["snow_dim"] = "#F0C9B8"       # light text on the red sticker header
    PAL["mat_fine"] = "#4A6A58"       # faint 1 cm lines on the cutting mat     # elastic band: a touch lighter than the cover so it reads
    for name, fn in [("desk", make_desk), ("logbook", make_logbook),
                     ("logbook_open", make_logbook_open), ("plant", make_plant),
                     ("logbook_back", make_logbook_back), ("logbook_front", make_logbook_front),
                     ("logbook_band", make_logbook_band),
                     ("corkboard", make_corkboard), ("laptop", make_laptop),
                     ("cutting_board", make_cutting_board), ("chair", make_chair),
                     ("bookshelf", make_bookshelf), ("ruler", make_ruler),
                     ("sticker_pack", make_sticker_pack), ("palette", make_palette),
                     ("paper_organizer", make_paper_organizer),
                     ("door_frame", make_door_frame), ("door_slab", make_door_slab)]:
        if only and name not in only:
            continue
        fn().export(f"{out}/{name}.glb")
