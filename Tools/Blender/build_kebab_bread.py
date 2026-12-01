"""Low-poly kebab bread (lavash / durum wrap) for BRASA Kebab VR, modelled in Blender.

Two states of the same bread, sharing the same dough material and texture:
    KebabBread_Flat     opened flat bread, the base where the ingredients are added
    KebabBread_Rolled   the same bread rolled into a finished durum, filling visible at the open end

Run (from the project folder):
    blender --background --factory-startup --python Tools/Blender/build_kebab_bread.py

Outputs (all inside the project):
    Assets/Models/Ingredients/KebabBread/KebabBread.blend                    editable Blender source
    Assets/Models/Ingredients/KebabBread/KebabBread_Flat.fbx                 KebabBread_Flat (render) + KebabBread_Flat_Collision (convex prism)
    Assets/Models/Ingredients/KebabBread/KebabBread_Rolled.fbx               KebabBread_Rolled (render, submeshes Dough + Filling)
    Assets/Models/Ingredients/KebabBread/Textures/KebabBread_Dough.png       128 px tileable dough with toasted spots (shared)
    Assets/Models/Ingredients/KebabBread/Textures/KebabBread_FillingPalette.png  32 px flat-colour palette of the filling
    Documentation/Previews/13_PaKebab.png                                    flat 3/4, flat side, rolled open end, rolled side

Units are metres. Then run BRASA/13 in Unity to build the materials and the two prefabs.

Pivots and axes (Blender -> Unity: x -> -x, z -> y, -y -> z):
    Flat    centre of the disc, on its underside (z = 0): it rests exactly on the surface it is placed on.
    Rolled  centre of the bounding box. Long axis Blender Y; the open end is at Blender -Y, i.e. Unity +Z,
            the forward axis of an OpenXR grip pose, so a hand holding it points the filling forward.

Blender scene layout:
    Flat_Export     KebabBread_Flat, KebabBread_Flat_Collision   (written to KebabBread_Flat.fbx)
    Rolled_Export   KebabBread_Rolled                            (written to KebabBread_Rolled.fbx)
    Parts           empty after the build: wrap, end fold, filling core and filling pieces are joined into the rolled bread
"""
import math
import os
import random
import tempfile

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "Models", "Ingredients", "KebabBread")
FLAT_FBX = os.path.join(OUT_DIR, "KebabBread_Flat.fbx")
ROLLED_FBX = os.path.join(OUT_DIR, "KebabBread_Rolled.fbx")
BLEND_PATH = os.path.join(OUT_DIR, "KebabBread.blend")
DOUGH_PNG = os.path.join(OUT_DIR, "Textures", "KebabBread_Dough.png")
FILL_PNG = os.path.join(OUT_DIR, "Textures", "KebabBread_FillingPalette.png")
PREVIEW_PATH = os.path.join(ROOT, "Documentation", "Previews", "13_PaKebab.png")

SEED = 20261201
DOUGH, FILLING = 0, 1  # material slots

# ---- dough texture: tileable, one tile covers DOUGH_TILE metres on both models (same texel density)
DOUGH_TEX = 128
DOUGH_TILE = 0.16
DOUGH_COLORS = {
    "light": "#EDD4A4", "mid": "#E6C996", "low": "#DEBC88",       # cream / beige tones
    "spot": "#D49A5C", "spot_dark": "#BD7D44", "speck": "#DCAA6E",  # toasted spots
}

# ---- filling palette: 4 x 4 cells of 8 px, colours taken from the existing ingredient palettes
TEX, CELL = 32, 8
FILL_PALETTE = [
    "#6D3920", "#86402A", "#974A2E", "#B9652F",  # 0-3   kebab meat: dark, red, mid, roasted (KebabMeat)
    "#B4CC6C", "#90B550", "#7DA63F", "#D3D79A",  # 4-7   lettuce: light, mid, dark, rib (Lettuce)
    "#C23923", "#DA4D2F", "#E07842", "#913060",  # 8-11  tomato skin, flesh, light flesh (Tomato) / onion purple (Onion)
    "#EBD2DC", "#B9578A", "#EFE8D8", "#7A5638",  # 12-15 onion flesh, onion line, white sauce, dark core
]
MEAT, LETTUCE, TOMATO = (0, 1, 2, 3), (4, 5, 6, 7), (8, 9, 10)
ONION_SKIN, ONION_FLESH, ONION_LINE, SAUCE, CORE = 11, 12, 13, 14, 15

# ---- flat bread: slightly oval lavash, ~31 x 28 cm, 2.5-3.5 mm thick
FLAT_SIDES = 22
FLAT_RX, FLAT_RY = 0.155, 0.141
FLAT_THICK = 0.0035   # at the centre
FLAT_RIM = 0.0024     # at the edge
FLAT_TOP_RINGS = (0.36, 0.70, 0.92, 1.0)

# ---- rolled bread: spiral wrap, ~21.5 cm long, ~6 cm wide
ROLL_LEN = 0.215
R0 = 0.0262           # outer radius of the inner layer at the start of the spiral
SHEET = 0.0028        # dough thickness
LAYER = SHEET + 0.0004
TURNS = 1.3
STEPS_PER_TURN = 10
K = round(TURNS * STEPS_PER_TURN)            # 13 segments, 14 samples per cross-section
THETA = 2 * math.pi * TURNS
PHI0 = math.radians(70) - THETA              # the outer flap edge ends on the upper right side
TWIST = math.radians(32)                     # the seam runs diagonally along the bread
SLANT = 0.012                                # open end cut on a slant: the opening looks up and forward
# (s along the length from the closed end, scale x, scale z): pinched fold at the closed end, slight flare at the open end
ROLL_RINGS = [(0.00, .70, .30), (0.06, .90, .70), (0.20, 1.0, .92), (0.42, 1.02, .93),
              (0.64, 1.03, .94), (0.84, 1.04, .95), (1.00, 1.07, .98)]
RECESS = 0.006                               # filling surface sits this far inside the rim
CORE_RX, CORE_RZ = 0.0222, 0.0202            # filling core, inside the innermost dough layer
INNER_LIMIT = (0.0234, 0.0214)               # filling must stay inside this ellipse while inside the wrap
OPEN_Y = -ROLL_LEN / 2


# ---------------------------------------------------------------- geometry


class Part:
    """Triangles with shared vertices. A face either samples a palette cell or uses its vertices' own UVs."""

    def __init__(self):
        self.verts, self.vuv, self.faces, self.cells, self.mats = [], [], [], [], []

    def vert(self, v, uv=None):
        self.verts.append(Vector(v))
        self.vuv.append(uv)
        return len(self.verts) - 1

    def tri(self, ia, ib, ic, mat, outward, cell=None):
        a, b, c = self.verts[ia], self.verts[ib], self.verts[ic]
        n = (b - a).cross(c - a)
        if n.length < 1e-12:
            return
        if n.dot(outward) < 0:  # Blender front faces are counter-clockwise
            ib, ic = ic, ib
        self.faces.append((ia, ib, ic))
        self.cells.append(cell)
        self.mats.append(mat)

    def quad(self, a, b, c, d, mat, outward, cell=None, flip=False):
        if flip:
            self.tri(a, b, d, mat, outward, cell)
            self.tri(b, c, d, mat, outward, cell)
        else:
            self.tri(a, b, c, mat, outward, cell)
            self.tri(a, c, d, mat, outward, cell)

    def centroid(self, *ids):
        return sum((self.verts[i] for i in ids), Vector()) / len(ids)

    def transformed(self, m):
        out = Part()
        out.verts = [m @ v for v in self.verts]
        out.vuv, out.faces, out.cells, out.mats = list(self.vuv), list(self.faces), list(self.cells), list(self.mats)
        return out


def jit(rng, amount):
    return (rng.random() * 2 - 1) * amount


def planar_uv(v, offset=(0.37, 0.61)):
    return (v.x / DOUGH_TILE + offset[0], v.y / DOUGH_TILE + offset[1])


# ---- flat bread


def flat_outline(rng):
    """Radius factor per angle: oval, softly wavy, a little irregular."""
    p1, p2, p3 = (rng.random() * 6.28 for _ in range(3))
    out = []
    for i in range(FLAT_SIDES):
        a = i * 2 * math.pi / FLAT_SIDES + jit(rng, 0.05)
        f = 1 + 0.022 * math.sin(3 * a + p1) + 0.014 * math.sin(5 * a + p2) + jit(rng, 0.012)
        lift = 0.0016 * max(0.0, math.sin(2 * a + p3)) + 0.0004 * rng.random()  # soft edge curling up here and there
        out.append((a, f, lift))
    return out


def build_flat(rng, outline):
    p = Part()
    up, down = Vector((0, 0, 1)), Vector((0, 0, -1))

    def ring_point(a, f, t, z):
        return Vector((math.cos(a) * FLAT_RX * f * t, math.sin(a) * FLAT_RY * f * t, z))

    # Top: centre + rings; thinner towards the rim, small bumps inside, the rim lifts where the edge curls.
    top_c = p.vert((0, 0, FLAT_THICK + 0.0003))
    top = []
    for t in FLAT_TOP_RINGS:
        ring = []
        for a, f, lift in outline:
            h = FLAT_THICK + (FLAT_RIM - FLAT_THICK) * t * t
            if t < 0.9:
                h += jit(rng, 0.0007)
            h += lift * max(0.0, (t - 0.6) / 0.4) ** 2
            ring.append(p.vert(ring_point(a + jit(rng, 0.03) * (t < 1), f * (1 + jit(rng, 0.012) * (t < 1)), t, h)))
        top.append(ring)
    # Bottom: flat at z = 0 up to 92 %, the outer edge follows the curl of the rim.
    bot_c = p.vert((0, 0, 0))
    bot_in = [p.vert(ring_point(a, f, 0.92, 0.0)) for a, f, lift in outline]
    bot_out = [p.vert(ring_point(a, f, 1.0, 0.0006 + lift)) for a, f, lift in outline]
    for i in range(len(p.verts)):
        p.vuv[i] = planar_uv(p.verts[i])

    n = FLAT_SIDES
    for i in range(n):
        k = (i + 1) % n
        p.tri(top_c, top[0][i], top[0][k], DOUGH, up)
        for j in range(len(top) - 1):
            p.quad(top[j][i], top[j][k], top[j + 1][k], top[j + 1][i], DOUGH, up, flip=(i + j) % 2 == 0)
        p.tri(bot_c, bot_in[i], bot_in[k], DOUGH, down)
        p.quad(bot_in[i], bot_in[k], bot_out[k], bot_out[i], DOUGH, down, flip=i % 2 == 0)
        mid = p.centroid(top[-1][i], top[-1][k], bot_out[k], bot_out[i])
        p.quad(top[-1][i], top[-1][k], bot_out[k], bot_out[i], DOUGH, Vector((mid.x, mid.y, 0)), flip=i % 2 == 1)
    return p


def build_flat_collision(outline, collection):
    """12-sided convex prism following the outline of the flat bread, from z = 0 to the full thickness."""
    sides = 12
    pts = []
    for i in range(sides):
        a = i * 2 * math.pi / sides
        # radius factor of the closest outline sample
        f = min(outline, key=lambda o: abs(math.atan2(math.sin(o[0] - a), math.cos(o[0] - a))))[1]
        for z in (0.0, FLAT_THICK):
            pts.append((math.cos(a) * FLAT_RX * f * 0.985, math.sin(a) * FLAT_RY * f * 0.985, z))
    return hull_object("KebabBread_Flat_Collision", pts, collection)


def hull_object(name, pts, collection):
    bm = bmesh.new()
    verts = [bm.verts.new(v) for v in pts]
    res = bmesh.ops.convex_hull(bm, input=verts)
    loose = {g for g in res["geom_interior"] + res["geom_unused"] if isinstance(g, bmesh.types.BMVert)}
    bmesh.ops.delete(bm, geom=list(loose), context="VERTS")
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for poly in mesh.polygons:
        poly.use_smooth = False
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    return obj


# ---- rolled bread


def build_wrap(rng):
    """The bread rolled 1.3 turns: a spiral sheet extruded along Y, closed shell (outer, inner, edges, ends)."""
    p = Part()
    last = len(ROLL_RINGS) - 1
    jr = [[jit(rng, 0.03 if j in (0, last) else 0.018) for _ in range(STEPS_PER_TURN)] for j in range(len(ROLL_RINGS))]
    outer, inner, phis = [], [], []
    for j, (s, sx, sz) in enumerate(ROLL_RINGS):
        o_ring, i_ring, ph = [], [], []
        for k in range(K + 1):
            th = k * THETA / K
            phi = PHI0 + TWIST * s + th
            r = (R0 + LAYER * th / (2 * math.pi)) * (1 + jr[j][k % STEPS_PER_TURN])
            y = ROLL_LEN / 2 - s * ROLL_LEN
            if j == last:
                y += SLANT * math.sin(phi) + jit(rng, 0.0015)
            elif j == last - 1:
                y += SLANT * 0.35 * math.sin(phi)
            elif j == 0:
                y += jit(rng, 0.0015)
            arc = (R0 + LAYER * th / (4 * math.pi)) * th
            uv = (arc / DOUGH_TILE + 0.21, y / DOUGH_TILE + 0.48)
            c, sn = math.cos(phi), math.sin(phi)
            o_ring.append(p.vert((c * r * sx, y, sn * r * sz), uv))
            i_ring.append(p.vert((c * (r - SHEET) * sx, y, sn * (r - SHEET) * sz), uv))
            ph.append(phi)
        outer.append(o_ring)
        inner.append(i_ring)
        phis.append(ph)

    for j in range(last):
        for k in range(K):
            mid = p.centroid(outer[j][k], outer[j][k + 1], outer[j + 1][k + 1], outer[j + 1][k])
            radial = Vector((mid.x, 0, mid.z))
            flip = (j + k) % 2 == 0
            p.quad(outer[j][k], outer[j][k + 1], outer[j + 1][k + 1], outer[j + 1][k], DOUGH, radial, flip=flip)
            p.quad(inner[j][k], inner[j][k + 1], inner[j + 1][k + 1], inner[j + 1][k], DOUGH, -radial, flip=flip)
        # long edges of the sheet: hidden start inside, visible flap edge (the seam) outside
        for k, sign in ((0, -1), (K, 1)):
            phi = phis[j][k]
            tangent = Vector((-math.sin(phi), 0, math.cos(phi))) * sign
            p.quad(outer[j][k], inner[j][k], inner[j + 1][k], outer[j + 1][k], DOUGH, tangent)
    for j, axis in ((0, Vector((0, 1, 0))), (last, Vector((0, -1, 0)))):
        for k in range(K):
            p.quad(outer[j][k], outer[j][k + 1], inner[j][k + 1], inner[j][k], DOUGH, axis)
    return p, inner


def build_end_fold(wrap, inner):
    """Thin lens closing the hollow behind the pinched end: the bottom of the durum, folded in."""
    p = Part()
    t = 0.003 / (ROLL_RINGS[1][0] * ROLL_LEN)
    rim = []
    for k in range(STEPS_PER_TURN):  # one full turn of the innermost layer, closed loop
        a, b = wrap.verts[inner[0][k]], wrap.verts[inner[1][k]]
        v = a.lerp(b, t)
        rim.append(p.vert(v, (v.x / DOUGH_TILE, v.z / DOUGH_TILE)))
    y = ROLL_LEN / 2 - 0.003
    front = p.vert((0, y + 0.0008, 0), (0, 0))
    back = p.vert((0, y - 0.0012, 0), (0, 0))
    for k in range(STEPS_PER_TURN):
        n = (k + 1) % STEPS_PER_TURN
        p.tri(front, rim[k], rim[n], DOUGH, Vector((0, 1, 0)))
        p.tri(back, rim[k], rim[n], DOUGH, Vector((0, -1, 0)))
    return p


def filling_plane_y(z):
    """Surface of the filling at the open end: follows the slanted rim, RECESS inside it."""
    return OPEN_Y + RECESS + SLANT * z / R0


def build_core(rng):
    """Solid plug of filling inside the wrap; its domed front face is the visible mix of meat, lettuce and sauce."""
    p = Part()
    sides = 10
    back_y = ROLL_LEN / 2 - 0.55 * ROLL_LEN
    back, front, mid = [], [], []
    for i in range(sides):
        a = i * 2 * math.pi / sides + 0.15
        x, z = math.cos(a) * CORE_RX, math.sin(a) * CORE_RZ
        back.append(p.vert((x, back_y, z)))
        front.append(p.vert((x, filling_plane_y(z), z)))
        xm, zm = x * 0.55 + jit(rng, 0.0012), z * 0.55 + jit(rng, 0.0012)
        mid.append(p.vert((xm, filling_plane_y(zm) - 0.0022 - rng.random() * 0.001, zm)))
    centre_z = 0.0
    centre = p.vert((0, filling_plane_y(centre_z) - 0.0035, centre_z))
    back_c = p.vert((0, back_y, 0))
    fwd = Vector((0, -1, SLANT / R0))
    mix = (SAUCE, MEAT[2], LETTUCE[1], MEAT[0], SAUCE, LETTUCE[0], MEAT[3], SAUCE, MEAT[1], LETTUCE[2])
    for i in range(sides):
        k = (i + 1) % sides
        c = p.centroid(back[i], back[k], front[k], front[i])
        p.quad(back[i], back[k], front[k], front[i], FILLING, Vector((c.x, 0, c.z)), cell=CORE)
        p.tri(back_c, back[i], back[k], FILLING, Vector((0, 1, 0)), cell=CORE)
        p.tri(mid[i], front[i], front[k], FILLING, fwd, cell=mix[i])
        p.tri(mid[i], front[k], mid[k], FILLING, fwd, cell=mix[(i + 3) % sides])
        p.tri(centre, mid[i], mid[k], FILLING, fwd, cell=mix[(i + 6) % sides])
    return p


def meat_strip(rng, length, out):
    """Thin strip of doner meat, slightly bent; local +Y points out of the bread, y < 0 is buried in the filling."""
    p = Part()
    w, h = 0.0068 + jit(rng, 0.001), 0.0042 + jit(rng, 0.0006)
    bend, curl = jit(rng, 0.003), jit(rng, 0.002)
    rows, centres = [], []
    for t in (0.0, 0.5, 1.0):
        y = -(length - out) + length * t
        cx, cz = bend * t * t, curl * t * t
        taper = 1 - 0.25 * t
        centres.append(Vector((cx, y, cz)))
        rows.append([p.vert((cx + sx * w / 2 * taper + jit(rng, 0.0004), y + jit(rng, 0.0008) * t, cz + sz * h / 2 * taper))
                     for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    side_cells = (MEAT[0], MEAT[3], rng.choice(MEAT[1:3]), MEAT[3])  # bottom, right, top, left
    for j in range(2):
        mid = (centres[j] + centres[j + 1]) / 2
        for i in range(4):
            n = (i + 1) % 4
            c = p.centroid(rows[j][i], rows[j][n], rows[j + 1][n], rows[j + 1][i])
            p.quad(rows[j][i], rows[j][n], rows[j + 1][n], rows[j + 1][i], FILLING, c - mid, cell=side_cells[i])
    p.quad(*rows[0], FILLING, Vector((0, -1, 0)), cell=MEAT[0])
    p.quad(*rows[2], FILLING, Vector((0, 1, 0)), cell=MEAT[3])
    return p


def lettuce_leaf(rng, size):
    """Crinkled lettuce fan: zigzag edge out of the bread, closed thin shell."""
    p = Part()
    base_y, n, spread = -0.010, 7, math.radians(34)
    edge = []
    for i in range(n):
        a = -spread + 2 * spread * i / (n - 1)
        r = size * (1.0 if i % 2 == 0 else 0.74) * (1 + jit(rng, 0.06))
        z = (0.0016 if i % 2 else -0.0012) + jit(rng, 0.0004)
        edge.append(Vector((math.sin(a) * r, base_y + math.cos(a) * r, z)))
    th = 0.0007
    ct, cb = p.vert((0, base_y, th)), p.vert((0, base_y, -th))
    top = [p.vert(e + Vector((0, 0, th))) for e in edge]
    bot = [p.vert(e - Vector((0, 0, th))) for e in edge]
    base = Vector((0, base_y, 0))
    for i in range(n - 1):
        cell = LETTUCE[i % 3]
        p.tri(ct, top[i], top[i + 1], FILLING, Vector((0, 0, 1)), cell=cell)
        p.tri(cb, bot[i], bot[i + 1], FILLING, Vector((0, 0, -1)), cell=LETTUCE[(i + 1) % 3])
        mid = (edge[i] + edge[i + 1]) / 2 - base
        p.quad(top[i], top[i + 1], bot[i + 1], bot[i], FILLING, mid, cell=LETTUCE[3])
    for i, s in ((0, -1), (n - 1, 1)):
        out = Vector((s * math.cos(spread), -math.sin(spread) * 0.2, 0))
        p.quad(ct, top[i], bot[i], cb, FILLING, out, cell=LETTUCE[3])
    return p


def tomato_slice(rng, radius):
    """Half slice of tomato standing in the opening: light flesh inside, red skin around."""
    p = Part()
    seg, th, cy = 6, 0.0035, -0.005
    rows = {}
    for side, z in ((1, th / 2), (-1, -th / 2)):
        c = p.vert((0, cy, z))
        inner = [p.vert((math.cos(a) * radius * 0.62, cy + math.sin(a) * radius * 0.62, z))
                 for a in (math.pi * i / seg for i in range(seg + 1))]
        outer = [p.vert((math.cos(a) * radius, cy + math.sin(a) * radius + jit(rng, 0.0003), z))
                 for a in (math.pi * i / seg for i in range(seg + 1))]
        rows[side] = (c, inner, outer)
        nz = Vector((0, 0, side))
        for i in range(seg):
            p.tri(c, inner[i], inner[i + 1], FILLING, nz, cell=TOMATO[2])
            p.quad(inner[i], inner[i + 1], outer[i + 1], outer[i], FILLING, nz, cell=TOMATO[1])
    (ct, it, ot), (cb, ib, ob) = rows[1], rows[-1]
    centre = Vector((0, cy, 0))
    for i in range(seg):  # skin
        mid = p.centroid(ot[i], ot[i + 1]) - centre
        p.quad(ot[i], ot[i + 1], ob[i + 1], ob[i], FILLING, Vector((mid.x, mid.y, 0)), cell=TOMATO[0])
    down = Vector((0, -1, 0))  # flat cut along the diameter, buried in the filling
    for e in (0, -1):
        p.quad(ot[e], it[e], ib[e], ob[e], FILLING, down, cell=TOMATO[1])
        p.quad(it[e], ct, cb, ib[e], FILLING, down, cell=TOMATO[1])
    return p


def onion_arc(rng, radius):
    """Half ring of red onion: purple outside, pale inside, square section."""
    p = Part()
    seg, w, cy = 6, 0.0026, -0.003
    a0, a1 = math.radians(12), math.radians(168)
    rings, centres = [], []
    for i in range(seg + 1):
        a = a0 + (a1 - a0) * i / seg
        d = Vector((math.cos(a), math.sin(a), 0))
        c = Vector((0, cy, 0)) + d * radius
        centres.append(c)
        rings.append([p.vert(c + d * sr * w / 2 + Vector((0, 0, sz * w / 2)))
                      for sr, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    cells = (ONION_FLESH, ONION_SKIN, ONION_LINE, ONION_LINE)  # inner, outer, top, bottom faces
    order = ((0, 1, ONION_LINE), (1, 2, ONION_SKIN), (2, 3, ONION_LINE), (3, 0, ONION_FLESH))
    for i in range(seg):
        mid = (centres[i] + centres[i + 1]) / 2
        for a, b, cell in order:
            c = p.centroid(rings[i][a], rings[i][b], rings[i + 1][b], rings[i + 1][a])
            p.quad(rings[i][a], rings[i][b], rings[i + 1][b], rings[i + 1][a], FILLING, c - mid, cell=cell)
    for i, end in ((0, 0), (seg, 1)):
        a = a0 if end == 0 else a1
        out = Vector((math.sin(a), -math.cos(a), 0)) * (1 if end == 0 else -1)
        p.quad(*rings[i], FILLING, out, cell=ONION_FLESH)
    return p


def place(part, rng, x, z, tilt=0.14, outward=0.22, roll=None):
    """Moves a local piece (stem along +Y) to the filling surface at (x, z), pointing out of the opening."""
    anchor = Vector((x, filling_plane_y(z) - 0.002, z))
    d = Vector((0, -1, SLANT / R0)).normalized()
    radial = Vector((x, 0, z))
    if radial.length > 1e-6:
        d = d + radial.normalized() * outward
    d = (d + Vector((jit(rng, tilt), 0, jit(rng, tilt)))).normalized()
    q = Vector((0, 1, 0)).rotation_difference(d)
    if roll is None:
        roll = rng.random() * math.pi
    q = q @ Quaternion(Vector((0, 1, 0)), roll)
    return part.transformed(Matrix.Translation(anchor) @ q.to_matrix().to_4x4())


def tangent_roll(x, z):
    """Roll that lays a flat piece's width along the rim (tangent), so it never pokes through the wall."""
    return math.atan2(z, x) + math.pi / 2


def build_filling_pieces(rng):
    pieces = []
    for x, z, length, out in ((-0.007, 0.003, 0.036, 0.013), (0.005, 0.008, 0.033, 0.011),
                              (0.009, -0.005, 0.038, 0.012), (-0.003, -0.008, 0.031, 0.009)):
        pieces.append(("Meat", place(meat_strip(rng, length, out), rng, x, z)))
    for x, z in ((-0.008, 0.008), (0.009, 0.004), (0.001, -0.010)):
        pieces.append(("Lettuce", place(lettuce_leaf(rng, 0.023), rng, x, z, tilt=0.08, outward=0.3,
                                        roll=tangent_roll(x, z) + jit(rng, 0.25))))
    for x, z in ((0.003, 0.003), (-0.006, -0.003)):
        pieces.append(("Tomato", place(tomato_slice(rng, 0.0128), rng, x, z, tilt=0.1, outward=0.1,
                                       roll=tangent_roll(x, z) + jit(rng, 0.4))))
    for x, z in ((0.006, -0.001), (-0.003, 0.007)):
        pieces.append(("Onion", place(onion_arc(rng, 0.0115), rng, x, z, tilt=0.12, outward=0.15)))
    return pieces


# ---------------------------------------------------------------- Blender objects


def cell_uv(cell):
    return ((cell % 4 + 0.5) * CELL / TEX, (cell // 4 + 0.5) * CELL / TEX)


def to_object(name, part, collection, materials):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in part.verts], [], part.faces)
    assert not mesh.validate(clean_customdata=False) and len(mesh.polygons) == len(part.faces), name
    for m in materials:
        mesh.materials.append(m)
    uv = mesh.uv_layers.new(name="UVMap")
    for poly, cell, mat, face in zip(mesh.polygons, part.cells, part.mats, part.faces):
        poly.use_smooth = False  # faceted low-poly shading
        poly.material_index = mat
        for li, vi in zip(poly.loop_indices, face):
            uv.data[li].uv = cell_uv(cell) if cell is not None else part.vuv[vi]
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    return obj


def signed_volume(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    vol = bm.calc_volume(signed=True)
    bm.free()
    return vol


def is_closed(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    ok = all(len(e.link_faces) == 2 for e in bm.edges)
    bm.free()
    return ok


def join(objects, name, collection):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.join()
    obj = objects[0]
    obj.name = obj.data.name = name
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    collection.objects.link(obj)
    return obj


# ---------------------------------------------------------------- textures and materials


def hex_color(h):
    return np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])


def save_image(name, px, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    h, w = px.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=False)
    img.pixels = px.ravel().tolist()
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    return img


def build_dough_texture(rng):
    """Tileable cream dough: three flat tones of beige plus irregular toasted spots (posterised, toon-like)."""
    n = DOUGH_TEX
    yy, xx = np.mgrid[0:n, 0:n].astype(float)
    # Low-frequency tone variation from integer-frequency waves (tiles seamlessly).
    tone = np.zeros((n, n))
    for _ in range(6):
        fx, fy = rng.randint(1, 3), rng.randint(-2, 3)
        tone += rng.uniform(0.5, 1.0) * np.sin(2 * np.pi * (fx * xx + fy * yy) / n + rng.random() * 6.28)
    tone = (tone - tone.min()) / (tone.max() - tone.min())
    c = {k: hex_color(v) for k, v in DOUGH_COLORS.items()}
    rgb = np.where((tone < 0.38)[..., None], c["mid"], c["light"])
    rgb = np.where((tone < 0.14)[..., None], c["low"], rgb)

    def wrap_dist(cx, cy):
        dx = np.abs(xx - cx); dx = np.minimum(dx, n - dx)
        dy = np.abs(yy - cy); dy = np.minimum(dy, n - dy)
        return np.hypot(dx, dy * 1.15)

    spot = np.zeros((n, n))
    for _ in range(15):
        cx, cy, r = rng.random() * n, rng.random() * n, rng.uniform(3.5, 8.5)
        for _ in range(rng.randint(2, 3)):  # blobs made of overlapping circles: irregular toasted marks
            ox, oy, rr = jit(rng, r * 0.8), jit(rng, r * 0.6), r * rng.uniform(0.55, 0.95)
            spot = np.maximum(spot, 1 - wrap_dist(cx + ox, cy + oy) / rr)
    speck = np.zeros((n, n))
    for _ in range(36):
        speck = np.maximum(speck, 1 - wrap_dist(rng.random() * n, rng.random() * n) / rng.uniform(1.2, 2.2))
    rgb = np.where((speck > 0.05)[..., None], c["speck"], rgb)
    rgb = np.where((spot > 0.02)[..., None], c["spot"], rgb)
    rgb = np.where((spot > 0.45)[..., None], c["spot_dark"], rgb)
    px = np.ones((n, n, 4))
    px[..., :3] = rgb
    return save_image("KebabBread_Dough", px, DOUGH_PNG)


def build_filling_palette():
    px = np.ones((TEX, TEX, 4))
    for y in range(TEX):  # Blender rows start at the bottom, like UV v = 0
        for x in range(TEX):
            px[y, x, :3] = hex_color(FILL_PALETTE[(y // CELL) * 4 + x // CELL])
    return save_image("KebabBread_FillingPalette", px, FILL_PNG)


def build_material(name, img, viewport, interpolation):
    """Flat, matte material: one texture, no gloss."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    bsdf = nodes.get("Principled BSDF")
    tex = nodes.new("ShaderNodeTexImage")
    tex.image, tex.interpolation = img, interpolation
    tex.location = (-320, 260)
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.9
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.2
    mat.diffuse_color = (*hex_color(viewport), 1)
    return mat


# ---------------------------------------------------------------- preview


def render_preview(flat, rolled, target):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x = scene.render.resolution_y = 512
    scene.render.resolution_percentage = 100
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    scene.view_settings.view_transform = "Standard"
    scene.world = bpy.data.worlds.new("Preview")
    scene.world.color = (0.034, 0.031, 0.027)
    cam = bpy.data.objects.new("PreviewCamera", bpy.data.cameras.new("PreviewCamera"))
    cam.data.angle = math.radians(25)
    cam.data.clip_start = 0.005
    scene.collection.objects.link(cam)
    scene.camera = cam
    shots = []
    views = [(flat, Vector((0, 0, 0.002)), 40, 20, 0.85), (flat, Vector((0, 0, 0.002)), 5, 0, 0.85),
             (rolled, Vector((0, 0, 0)), 24, 38, 0.52), (rolled, Vector((0, 0, 0)), 12, 100, 0.58)]
    for obj, center, elev, az, dist in views:
        for o in (flat, rolled):
            o.hide_render = o is not obj
        e, a = math.radians(elev), math.radians(az)
        cam.location = center + dist * Vector((math.cos(e) * math.sin(a), -math.cos(e) * math.cos(a), math.sin(e)))
        cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
        path = os.path.join(tempfile.gettempdir(), f"kebab_bread_view_{len(shots)}.png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(path)
        shots.append(np.array(img.pixels[:]).reshape(img.size[1], img.size[0], 4))
        bpy.data.images.remove(img)
        os.remove(path)
    for o in (flat, rolled):
        o.hide_render = False
    sheet = np.concatenate(shots, axis=1)
    out = bpy.data.images.new("KebabBreadPreview", sheet.shape[1], sheet.shape[0], alpha=False)
    out.pixels = sheet.ravel().tolist()
    out.filepath_raw = target
    out.file_format = "PNG"
    out.save()
    bpy.data.images.remove(out)
    cam_data = cam.data
    bpy.data.objects.remove(cam)
    bpy.data.cameras.remove(cam_data)
    bpy.data.worlds.remove(scene.world)


# ---------------------------------------------------------------- main


def export_collection(name, path):
    layer_col = bpy.context.view_layer.layer_collection.children[name]
    bpy.context.view_layer.active_layer_collection = layer_col
    bpy.ops.export_scene.fbx(
        filepath=path, use_active_collection=True, object_types={"MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", bake_space_transform=True,
        mesh_smooth_type="FACE", use_tspace=False, use_custom_props=False,
        add_leaf_bones=False, bake_anim=False, path_mode="STRIP",
    )


def bounds(obj):
    co = [v.co for v in obj.data.vertices]
    lo = Vector((min(c.x for c in co), min(c.y for c in co), min(c.z for c in co)))
    hi = Vector((max(c.x for c in co), max(c.y for c in co), max(c.z for c in co)))
    return lo, hi


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0  # no .blend1 inside Assets/
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.cursor.location = (0, 0, 0)

    flat_col = bpy.data.collections.new("Flat_Export")
    rolled_col = bpy.data.collections.new("Rolled_Export")
    parts_col = bpy.data.collections.new("Parts")
    for c in (flat_col, rolled_col, parts_col):
        scene.collection.children.link(c)

    rng = random.Random(SEED)
    dough_img = build_dough_texture(rng)
    fill_img = build_filling_palette()
    dough = build_material("KebabBread_Dough", dough_img, DOUGH_COLORS["light"], "Linear")
    filling = build_material("KebabBread_Filling", fill_img, FILL_PALETTE[0], "Closest")
    mats = (dough, filling)  # same slot order in both models; the flat one only uses slot 0

    # ---- flat bread
    outline = flat_outline(rng)
    flat = to_object("KebabBread_Flat", build_flat(rng, outline), flat_col, (dough,))
    assert signed_volume(flat) > 0 and is_closed(flat), "flat bread shell"
    flat_collision = build_flat_collision(outline, flat_col)
    flat_collision.display_type = "WIRE"
    flat_collision.hide_render = True

    # ---- rolled bread
    wrap_part, inner = build_wrap(rng)
    wrap = to_object("Rolled_Wrap", wrap_part, parts_col, mats)
    fold = to_object("Rolled_EndFold", build_end_fold(wrap_part, inner), parts_col, mats)
    core = to_object("Filling_Core", build_core(rng), parts_col, mats)
    pieces = [to_object(f"Filling_{kind}_{i}", part, parts_col, mats)
              for i, (kind, part) in enumerate(build_filling_pieces(rng))]
    for o in [wrap, fold, core] + pieces:
        assert signed_volume(o) > 0, "inverted normals: " + o.name
        assert is_closed(o), "open shell: " + o.name

    # The filling must not poke through the dough: every filling vertex still inside the wrap stays in the inner ellipse.
    poking = 0
    for o in [core] + pieces:
        for v in o.data.vertices:
            if v.co.y > OPEN_Y + SLANT * v.co.z / R0 + 0.0005:
                if (v.co.x / INNER_LIMIT[0]) ** 2 + (v.co.z / INNER_LIMIT[1]) ** 2 > 1:
                    poking += 1
    assert poking == 0, f"{poking} filling vertices poke through the wrap"

    rolled = join([wrap, fold, core] + pieces, "KebabBread_Rolled", rolled_col)

    # Pivots: flat = centre of the disc on its underside (already), rolled = centre of its bounding box.
    lo, hi = bounds(rolled)
    rolled.data.transform(Matrix.Translation(-(lo + hi) / 2))
    rolled.data.update()
    bpy.ops.object.select_all(action="DESELECT")
    for o in (flat, flat_collision, rolled):
        o.select_set(True)
    bpy.context.view_layer.objects.active = flat
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    os.makedirs(OUT_DIR, exist_ok=True)
    export_collection("Flat_Export", FLAT_FBX)
    export_collection("Rolled_Export", ROLLED_FBX)

    os.makedirs(os.path.dirname(PREVIEW_PATH), exist_ok=True)
    render_preview(flat, rolled, PREVIEW_PATH)
    dough_img.filepath = DOUGH_PNG
    fill_img.filepath = FILL_PNG
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH, relative_remap=True, compress=True)

    flo, fhi = bounds(flat)
    rlo, rhi = bounds(rolled)
    clo, chi = bounds(flat_collision)
    per_mat = [sum(1 for p in rolled.data.polygons if p.material_index == i) for i in range(2)]
    fs, rs = fhi - flo, rhi - rlo
    print(f"BRASA_BREAD_BLENDER_OK flatTris={len(flat.data.polygons)} flatSize={fs.x:.4f}x{fs.y:.4f}x{fs.z:.4f} "
          f"flatMinZ={flo.z:.4f} collisionTris={len(flat_collision.data.polygons)} collisionZ={clo.z:.4f}-{chi.z:.4f} "
          f"rolledTris={len(rolled.data.polygons)} doughTris={per_mat[0]} fillingTris={per_mat[1]} "
          f"rolledSize={rs.x:.4f}x{rs.y:.4f}x{rs.z:.4f} pieces={len(pieces)} poking={poking} "
          f"flatObjects={[o.name for o in flat_col.objects]} rolledObjects={[o.name for o in rolled_col.objects]}")


main()
