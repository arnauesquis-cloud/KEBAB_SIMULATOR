"""Low-poly whole lettuce for BRASA Kebab VR, modelled in Blender.

Run (from the project folder):
    blender --background --factory-startup --python Tools/Blender/build_lettuce.py

Outputs (all inside the project):
    Assets/Kebab/Art/Meshes/Lettuce.fbx        LettuceHead (render) + LettuceHead_Collision (convex hull)
    Assets/Kebab/Art/Textures/LettuceHead.png  64 px palette texture, point filtered in Unity
    Tools/Blender/Lettuce.blend                editable Blender source
    Documentation/Previews/06_Enciam.png       side / 3-4 / top / bottom views

Units are metres. Pivot at the base of the stalk (z = 0 in Blender, y = 0 in Unity).
About 0.2 m wide and 0.14 m tall. Then run BRASA/07 in Unity to assemble the prefab.
"""
import math
import os
import random
import tempfile

import bpy
import numpy as np
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
FBX_PATH = os.path.join(ROOT, "Assets", "Kebab", "Art", "Meshes", "Lettuce.fbx")
PNG_PATH = os.path.join(ROOT, "Assets", "Kebab", "Art", "Textures", "LettuceHead.png")
BLEND_PATH = os.path.join(ROOT, "Tools", "Blender", "Lettuce.blend")
PREVIEW_PATH = os.path.join(ROOT, "Documentation", "Previews", "06_Enciam.png")

# Palette texture: eight vertical strips of 8 px.
# 0 stalk, 1 heart, 2-3 inner leaves, 4-6 outer leaves, 7 low wrapper leaves.
TEX, STRIP = 64, 8
SEED = 20261124


# ---------------------------------------------------------------- geometry


class Part:
    """Triangle soup with shared vertices, per-corner UVs and explicit facing."""

    def __init__(self):
        self.verts, self.faces, self.uvs = [], [], []

    def vert(self, v):
        self.verts.append(Vector(v))
        return len(self.verts) - 1

    def tri(self, ia, ib, ic, ua, ub, uc, outward):
        a, b, c = self.verts[ia], self.verts[ib], self.verts[ic]
        n = (b - a).cross(c - a)
        if n.length < 1e-10:
            return
        if n.dot(outward) < 0:  # Blender front faces are counter-clockwise
            ib, ic, ub, uc = ic, ib, uc, ub
        self.faces.append((ia, ib, ic))
        self.uvs.append((ua, ub, uc))


def jit(rng, amount):
    return (rng.random() * 2 - 1) * amount


def strip_uv(strip, s, v):
    return ((strip * STRIP + 4 + s * 3.6) / TEX, 0.03 + 0.94 * v)


def cyl(phi, r, h):
    return Vector((math.cos(phi) * r, math.sin(phi) * r, h))


def stalk(p):
    """Short beige-green stalk with a visible octagonal cut underneath."""
    sides, center = 8, Vector((0, 0, 0.012))
    bottom = [p.vert(cyl(i * 2 * math.pi / sides, 0.021, 0)) for i in range(sides)]
    top = [p.vert(cyl(i * 2 * math.pi / sides, 0.03, 0.018)) for i in range(sides)]
    mid = p.vert((0, 0, 0))
    for i in range(sides):
        k = (i + 1) % sides
        u0, u1 = (0.5 + 7 * i / sides) / TEX, (0.5 + 7 * (i + 1) / sides) / TEX
        b0, b1, t0, t1 = bottom[i], bottom[k], top[i], top[k]
        out = lambda *ids: sum((p.verts[x] for x in ids), Vector()) / len(ids) - center
        p.tri(b0, b1, t1, (u0, 0.3), (u1, 0.3), (u1, 0.97), out(b0, b1, t1))
        p.tri(b0, t1, t0, (u0, 0.3), (u1, 0.97), (u0, 0.97), out(b0, t1, t0))
        p.tri(mid, b0, b1, (4 / TEX, 0.03), (u0, 0.3), (u1, 0.3), Vector((0, 0, -1)))


def heart(p, rng):
    """Closed, slightly irregular core: the lighter centre seen from above."""
    sides = 9
    profile = [(0.018, 0.014), (0.042, 0.032), (0.05, 0.065), (0.045, 0.1), (0.028, 0.124)]
    center = Vector((0, 0, 0.07))
    rings = []
    for j, (r, h) in enumerate(profile):
        ring = []
        for i in range(sides):
            a = (i + j * 0.35) * 2 * math.pi / sides
            rr = r + (jit(rng, 0.003) if j else 0)
            hh = h + (jit(rng, 0.002) if j else 0)
            ring.append(p.vert(cyl(a, rr, hh)))
        rings.append(ring)
    apex = p.vert((jit(rng, 0.003), jit(rng, 0.003), 0.133))

    def uv(i, v):
        return ((STRIP + 0.5 + 7 * i / sides) / TEX, 0.03 + 0.94 * v)

    n = len(profile)
    for j in range(n - 1):
        for i in range(sides):
            k = (i + 1) % sides
            v0, v1 = j / n, (j + 1) / n
            a, b, c, d = rings[j][i], rings[j][k], rings[j + 1][k], rings[j + 1][i]
            out1 = (p.verts[a] + p.verts[b] + p.verts[c]) / 3 - center
            out2 = (p.verts[a] + p.verts[c] + p.verts[d]) / 3 - center
            p.tri(a, b, c, uv(i, v0), uv(i + 1, v0), uv(i + 1, v1), out1)
            p.tri(a, c, d, uv(i, v0), uv(i + 1, v1), uv(i, v1), out2)
    for i in range(sides):
        k = (i + 1) % sides
        a, b = rings[n - 1][i], rings[n - 1][k]
        out = (p.verts[a] + p.verts[b] + p.verts[apex]) / 3 - center
        p.tri(a, b, apex, uv(i, (n - 1) / n), uv(i + 1, (n - 1) / n), uv(i, 1), out)


def leaf(p, rng, theta, half, r, y, cup, droop, strip, back_strip, stagger):
    """One cupped leaf wrapped around the head: 4 rows x 5 columns.

    Both sides are real geometry (opaque material, no double-sided shader).
    r / y give the leaf spine from base to tip; edges curl out and the top edge is zig-zagged.
    """
    width = [0.3, 0.9, 1.0, 0.9]
    cols, rows = 4, len(r)
    front = [[0] * (cols + 1) for _ in range(rows)]
    back = [[0] * (cols + 1) for _ in range(rows)]
    uvf = [[None] * (cols + 1) for _ in range(rows)]
    uvb = [[None] * (cols + 1) for _ in range(rows)]
    for j in range(rows):
        tj = j / (rows - 1)
        for k in range(cols + 1):
            s = k / cols * 2 - 1
            phi = math.radians(theta + s * half * width[j])
            rad = r[j] + (stagger if j else 0) + s * s * cup * tj + (1 - abs(s)) * 0.002 * tj
            h = y[j] - s * s * droop * tj
            if j and k != cols // 2:
                rad += jit(rng, 0.003)
                h += jit(rng, 0.003)
            if j == rows - 1:
                h += (0.003 if k % 2 == 0 else -0.002) + (0.006 if k == cols // 2 else jit(rng, 0.0015))
            pos = cyl(phi, rad, max(h, 0.002))
            front[j][k], back[j][k] = p.vert(pos), p.vert(pos)
            uvf[j][k], uvb[j][k] = strip_uv(strip, s, tj), strip_uv(back_strip, s, tj)
    for j in range(rows - 1):
        for k in range(cols):
            # Mirror the diagonals around the midrib so each leaf folds symmetrically.
            if k < cols // 2:
                tris = [((j, k), (j, k + 1), (j + 1, k + 1)), ((j, k), (j + 1, k + 1), (j + 1, k))]
            else:
                tris = [((j, k), (j, k + 1), (j + 1, k)), ((j, k + 1), (j + 1, k + 1), (j + 1, k))]
            for t in tris:
                c = sum((p.verts[front[a][b]] for a, b in t), Vector()) / 3
                out = Vector((c.x, c.y, 0)).normalized()
                p.tri(*(front[a][b] for a, b in t), *(uvf[a][b] for a, b in t), out)
                p.tri(*(back[a][b] for a, b in t), *(uvb[a][b] for a, b in t), -out)


def build_head():
    rng = random.Random(SEED)
    p = Part()
    stalk(p)
    heart(p, rng)
    for i in range(5):  # inner leaves hug the pale heart
        leaf(p, rng, i * 72 + jit(rng, 6), 50 + jit(rng, 4),
             [0.022, 0.054, 0.058, 0.05], [0.012, 0.058, 0.106, 0.134],
             0.004, 0.004, 2 + i % 2, 1, i * 0.0012)
    for i in range(6):  # outer leaves overlap the inner ones and open slightly
        leaf(p, rng, 30 + i * 60 + jit(rng, 7), 46 + jit(rng, 5),
             [0.026, 0.068, 0.08, 0.088], [0.008, 0.048, 0.098, 0.13],
             0.010, 0.008, 4 + i % 3, 2 + i % 2, i * 0.0012)
    for i in range(3):  # three low, darker leaves flare out around the base
        leaf(p, rng, 10 + i * 120 + jit(rng, 10), 56 + jit(rng, 5),
             [0.03, 0.072, 0.086, 0.09], [0.006, 0.03, 0.06, 0.082],
             0.008, 0.012, 7, 4 + i, i * 0.002)
    return p


def build_collision():
    """8-sided convex hull: sits flat on its base and does not roll away."""
    sides = 8
    profile = [(0.024, 0), (0.072, 0.03), (0.086, 0.07), (0.072, 0.115), (0.032, 0.142)]
    p = Part()
    rings = [[p.vert(cyl(i * 2 * math.pi / sides, r, h)) for i in range(sides)] for r, h in profile]
    bottom, top = p.vert((0, 0, 0)), p.vert((0, 0, profile[-1][1]))
    center, z = Vector((0, 0, 0.07)), (0, 0)
    for j in range(len(profile) - 1):
        for i in range(sides):
            k = (i + 1) % sides
            a, b, c, d = rings[j][i], rings[j][k], rings[j + 1][k], rings[j + 1][i]
            p.tri(a, b, c, z, z, z, (p.verts[a] + p.verts[c]) / 2 - center)
            p.tri(a, c, d, z, z, z, (p.verts[a] + p.verts[c]) / 2 - center)
    for i in range(sides):
        k = (i + 1) % sides
        p.tri(bottom, rings[0][i], rings[0][k], z, z, z, Vector((0, 0, -1)))
        p.tri(top, rings[-1][i], rings[-1][k], z, z, z, Vector((0, 0, 1)))
    return p


def to_object(name, part, material=None):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in part.verts], [], part.faces)
    assert not mesh.validate(clean_customdata=False) and len(mesh.polygons) == len(part.faces)
    uv = mesh.uv_layers.new(name="UVMap")
    for poly, corners in zip(mesh.polygons, part.uvs):
        poly.use_smooth = False  # faceted low-poly shading
        for li, c in zip(poly.loop_indices, corners):
            uv.data[li].uv = c
    if material:
        mesh.materials.append(material)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


# ---------------------------------------------------------------- texture


def hex_color(h):
    return np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])


def lerp3(a, b, c, t):
    a, b, c = hex_color(a), hex_color(b), hex_color(c)
    return a + (b - a) * (t / 0.45) if t < 0.45 else b + (c - b) * ((t - 0.45) / 0.55)


def hash2(x, y):
    m = 0xFFFFFFFF
    h = ((x * 73856093) & m) ^ ((y * 19349663) & m) ^ 0x5BD1E995
    h ^= h >> 13
    h = (h * 0x5BD1E995) & m
    h ^= h >> 15
    return h


STRIPS = {
    1: ("#D3D79A", "#B4CC6C", "#A2C35A"),
    2: ("#D6D69C", "#9BBE58", "#86AE45"),
    3: ("#CFD294", "#90B550", "#7DA63F"),
    4: ("#C9CB88", "#789F3E", "#648F32"),
    5: ("#C3C67F", "#6F983A", "#5C872E"),
    6: ("#CCCD8C", "#7FA543", "#6A9536"),
    7: ("#BBBE78", "#648C34", "#527A29"),
}


def paint(x, y):
    strip, col, tv = x // STRIP, x % STRIP, y / (TEX - 1)
    if strip == 0:
        c = hex_color("#DCD3A2") + (hex_color("#B9BE7E") - hex_color("#DCD3A2")) * tv
        if col in (0, 7):
            c = c * 0.94
    else:
        c = lerp3(*STRIPS[strip], tv)
    if strip >= 2 and col in (3, 4):  # pale midrib
        c = c + (hex_color("#DCDDA6") - c) * ((1 - tv) * 0.45 + 0.1)
    noise = (hash2(x // 2, y // 2) & 1023) / 1023  # chunky 2 px blotches
    return np.clip(c * (0.95 + 0.1 * noise), 0, 1)


def build_texture():
    px = np.ones((TEX, TEX, 4))
    for y in range(TEX):  # Blender rows start at the bottom, like UV v = 0
        for x in range(TEX):
            px[y, x, :3] = paint(x, y)
    img = bpy.data.images.new("LettuceHead", TEX, TEX, alpha=False)
    img.pixels = px.ravel().tolist()
    img.filepath_raw = PNG_PATH
    img.file_format = "PNG"
    img.save()
    return img


def build_material(img):
    mat = bpy.data.materials.new("Lettuce head")
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    bsdf = nodes.get("Principled BSDF")
    tex = nodes.new("ShaderNodeTexImage")
    tex.image, tex.interpolation = img, "Closest"
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.8
    return mat


# ---------------------------------------------------------------- preview


def render_preview(target):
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
    cam.data.clip_start = 0.01
    scene.collection.objects.link(cam)
    scene.camera = cam
    center = Vector((0, 0, 0.065))
    shots = []
    for elev, az in [(8, 0), (30, 45), (89, 0), (-70, 20)]:  # side, 3/4, top, bottom
        e, a = math.radians(elev), math.radians(az)
        cam.location = center + 0.62 * Vector((math.cos(e) * math.sin(a), -math.cos(e) * math.cos(a), math.sin(e)))
        cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
        path = os.path.join(tempfile.gettempdir(), f"lettuce_view_{len(shots)}.png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(path)
        shots.append(np.array(img.pixels[:]).reshape(img.size[1], img.size[0], 4))
        bpy.data.images.remove(img)
        os.remove(path)
    sheet = np.concatenate(shots, axis=1)
    out = bpy.data.images.new("LettucePreview", sheet.shape[1], sheet.shape[0], alpha=False)
    out.pixels = sheet.ravel().tolist()
    out.filepath_raw = target
    out.file_format = "PNG"
    out.save()
    bpy.data.images.remove(out)
    bpy.data.objects.remove(cam)


# ---------------------------------------------------------------- main


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    img = build_texture()
    mat = build_material(img)
    head_part = build_head()
    head = to_object("LettuceHead", head_part, mat)
    collision = to_object("LettuceHead_Collision", build_collision())
    collision.display_type = "WIRE"
    collision.hide_render = True

    bpy.ops.object.select_all(action="DESELECT")
    head.select_set(True)
    collision.select_set(True)
    bpy.context.view_layer.objects.active = head
    bpy.ops.export_scene.fbx(
        filepath=FBX_PATH, use_selection=True, object_types={"MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", bake_space_transform=True,
        mesh_smooth_type="FACE", use_tspace=False, use_custom_props=False,
        add_leaf_bones=False, bake_anim=False, path_mode="STRIP",
    )

    os.makedirs(os.path.dirname(PREVIEW_PATH), exist_ok=True)
    render_preview(PREVIEW_PATH)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH, relative_remap=True, compress=True)

    xs, ys, zs = zip(*(tuple(v) for v in head_part.verts))
    print(f"BRASA_LETTUCE_BLENDER_OK tris={len(head_part.faces)} verts={len(head_part.verts)} "
          f"size={max(xs) - min(xs):.3f}x{max(ys) - min(ys):.3f}x{max(zs) - min(zs):.3f} minZ={min(zs):.4f} "
          f"collisionTris={len(collision.data.polygons)}")


main()
