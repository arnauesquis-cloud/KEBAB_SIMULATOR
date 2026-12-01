"""Low-poly whole tomato for BRASA Kebab VR, modelled in Blender.

Run (from the project folder):
    blender --background --factory-startup --python Tools/Blender/build_tomato.py

Outputs (all inside the project):
    Assets/Models/Ingredients/Tomato/Tomato.blend                  editable Blender source
    Assets/Models/Ingredients/Tomato/Tomato.fbx                    Tomato (render, 2 materials) + Tomato_Collision (convex hull)
    Assets/Models/Ingredients/Tomato/Textures/TomatoPalette.png    32 px flat-colour palette, point filtered in Unity
    Documentation/Previews/07_Tomaquet.png                         side / 3-4 / top / bottom views

Units are metres. Pivot at the base of the tomato (z = 0 in Blender, y = 0 in Unity).
About 0.09 m wide and 0.072 m tall with the stem (the lettuce is 0.2 x 0.14 m).
Then run BRASA/08 in Unity to build the materials and the prefab.

Blender scene layout:
    Tomato_Export      Tomato, Tomato_Collision   (the only objects written to the FBX)
    Tomato_Parts       empty after the build: Body, Sepals and Stem are built here and joined into Tomato
"""
import math
import os
import random
import tempfile

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "Models", "Ingredients", "Tomato")
FBX_PATH = os.path.join(OUT_DIR, "Tomato.fbx")
BLEND_PATH = os.path.join(OUT_DIR, "Tomato.blend")
PNG_PATH = os.path.join(OUT_DIR, "Textures", "TomatoPalette.png")
PREVIEW_PATH = os.path.join(ROOT, "Documentation", "Previews", "07_Tomaquet.png")

SEED = 20261127

# Palette texture: 4 x 4 cells of 8 px. Every triangle samples the centre of one cell,
# so each facet gets one flat colour (no gradients, no gloss).
TEX, CELL = 32, 8
PALETTE = [
    "#861F15",  # 0  deepest red (underside)
    "#9C2718",  # 1
    "#B0301D",  # 2
    "#C23923",  # 3  main red
    "#CF4229",  # 4
    "#DA4D2F",  # 5
    "#E35C37",  # 6  highlight facets
    "#E07842",  # 7  blossom spot underneath
    "#3E5818",  # 8  green, sepal undersides
    "#4D6B1F",  # 9
    "#5D7F26",  # 10 green, stem
    "#6F922F",  # 11 green, sepal tops
    "#84A83B",  # 12 green, ridge highlight / stem cut
    "#C23923",  # 13 spare (main red)
    "#C23923",  # 14 spare
    "#C23923",  # 15 spare
]
RED, GREEN = 0, 1  # material slots

# Body profile from the base to the top: (radius, height). Slightly flattened sphere
# with a flat-ish base and a dimple around the stem.
SIDES = 12
PROFILE = [
    (0.0065, 0.0004),
    (0.0180, 0.0016),
    (0.0320, 0.0078),
    (0.0405, 0.0188),
    (0.0435, 0.0318),
    (0.0415, 0.0442),
    (0.0340, 0.0540),
    (0.0215, 0.0600),
    (0.0095, 0.0598),
]
TOP_POLE = 0.0568  # sunken below the last ring: the hollow the stem sits in
LOBES, LOBE_DEPTH = 5, 0.045


# ---------------------------------------------------------------- geometry


class Part:
    """Triangle list with shared vertices, one palette cell and one material per triangle."""

    def __init__(self):
        self.verts, self.faces, self.cells, self.mats = [], [], [], []

    def vert(self, v):
        self.verts.append(Vector(v))
        return len(self.verts) - 1

    def tri(self, ia, ib, ic, cell, mat, outward):
        a, b, c = self.verts[ia], self.verts[ib], self.verts[ic]
        n = (b - a).cross(c - a)
        if n.length < 1e-12:
            return
        if n.dot(outward) < 0:  # Blender front faces are counter-clockwise
            ib, ic = ic, ib
        self.faces.append((ia, ib, ic))
        self.cells.append(cell)
        self.mats.append(mat)

    def centroid(self, *ids):
        return sum((self.verts[i] for i in ids), Vector()) / len(ids)


def jit(rng, amount):
    return (rng.random() * 2 - 1) * amount


def red_cell(rng, normal_z, height):
    """Darker towards the base, lighter on the shoulders, with random facet steps."""
    t = 0.55 * (normal_z * 0.5 + 0.5) + 0.45 * (height / 0.06)
    base = 1 + round(t * 4)  # 1..5
    step = rng.choices((-1, 0, 0, 1), k=1)[0]
    return max(0, min(6, base + step))


def build_body(rng):
    p = Part()
    rings = []
    n = len(PROFILE)
    for j, (r, h) in enumerate(PROFILE):
        offset = 0.5 * (j % 2)  # alternate rings by half a step: zig-zag facets
        weight = math.sin(math.pi * j / (n - 1))  # lobes strongest at the equator
        ring = []
        for i in range(SIDES):
            a = (i + offset) * 2 * math.pi / SIDES + jit(rng, 0.05)
            rr = r * (1 + LOBE_DEPTH * weight * math.cos(LOBES * a + 0.4)) + jit(rng, 0.0008 * weight)
            hh = h + (jit(rng, 0.0008) if 1 < j < n - 1 else 0)
            ring.append(p.vert((math.cos(a) * rr, math.sin(a) * rr, hh)))
        rings.append((ring, offset))
    bottom = p.vert((0, 0, 0))
    top = p.vert((jit(rng, 0.0004), jit(rng, 0.0004), TOP_POLE))
    center = Vector((0, 0, 0.031))

    def face(ia, ib, ic):
        c = p.centroid(ia, ib, ic)
        out = c - center
        nz = out.normalized().z
        p.tri(ia, ib, ic, red_cell(rng, nz, c.z), RED, out)

    for j in range(n - 1):
        (lo, olo), (hi, ohi) = rings[j], rings[j + 1]
        for i in range(SIDES):
            k = (i + 1) % SIDES
            if ohi > olo:  # hi[i] sits between lo[i] and lo[k]
                face(lo[i], lo[k], hi[i])
                face(hi[i], lo[k], hi[k])
            else:  # lo[i] sits between hi[i] and hi[k]
                face(hi[i], hi[k], lo[i])
                face(lo[i], hi[k], lo[k])
    first, last = rings[0][0], rings[-1][0]
    for i in range(SIDES):
        k = (i + 1) % SIDES
        p.tri(bottom, first[i], first[k], 7, RED, Vector((0, 0, -1)))  # pale blossom spot
        c = p.centroid(top, last[i], last[k])
        p.tri(top, last[i], last[k], 2 + (i % 2), RED, Vector((c.x, c.y, 0.004)))
    return p


def surface(rho):
    """Approximate height of the upper body at a given radius (ignores lobes and jitter)."""
    pts = [(0.0, TOP_POLE)] + [(r, h) for r, h in reversed(PROFILE[4:])]
    for (r0, h0), (r1, h1) in zip(pts, pts[1:]):
        if rho <= r1:
            return h0 + (h1 - h0) * (rho - r0) / (r1 - r0)
    return pts[-1][1]


def surface_normal(direction, rho):
    d = 0.0005
    slope = (surface(rho + d) - surface(max(rho - d, 0))) / (2 * d)
    return Vector((-slope * direction.x, -slope * direction.y, 1)).normalized()


def build_sepals(rng, count=5):
    """Five thick star-shaped sepals lying over the shoulder: diamond cross-section, pointed tip."""
    p = Part()
    half_width = [0.0040, 0.0064, 0.0050]
    for s_i in range(count):
        theta0 = math.radians(s_i * 360 / count + 18 + jit(rng, 7))
        bend = math.radians(jit(rng, 9))
        length = 0.026 + jit(rng, 0.003)
        curl = rng.random() * 0.0025  # some tips lift off the skin
        stations = []
        for t in (0.0, 0.33, 0.66, 1.0):
            theta = theta0 + bend * t * t
            radial = Vector((math.cos(theta), math.sin(theta), 0))
            side = Vector((-radial.y, radial.x, 0))
            rho = 0.0028 + length * t
            lift = 0.0016 + curl * t ** 3
            up = surface_normal(radial, rho)
            spine = radial * rho + Vector((0, 0, surface(rho))) + up * lift
            stations.append((spine, side, up))
        rows = []
        for (spine, side, up), w in zip(stations[:-1], half_width):
            thick = 0.0034 if w > 0.005 else 0.0029
            rows.append({
                "L": p.vert(spine + side * w + up * 0.0010),
                "T": p.vert(spine + up * thick),
                "R": p.vert(spine - side * w + up * 0.0010),
                "B": p.vert(spine),
                "c": spine + up * (thick * 0.45),
            })
        tip = p.vert(stations[-1][0] + stations[-1][2] * 0.0008)
        tip_c = p.verts[tip]
        quads = [("L", "T", 11), ("T", "R", 12), ("R", "B", 8), ("B", "L", 9)]
        for a, b in zip(rows, rows[1:]):
            mid = (a["c"] + b["c"]) / 2
            for u, v, cell in quads:
                for tri in ((a[u], a[v], b[v]), (a[u], b[v], b[u])):
                    p.tri(*tri, cell, GREEN, p.centroid(*tri) - mid)
        last = rows[-1]
        for u, v, cell in quads:
            tri = (last[u], last[v], tip)
            p.tri(*tri, cell, GREEN, p.centroid(*tri) - (last["c"] + tip_c) / 2)
        first = rows[0]
        inward = first["c"] - rows[1]["c"]
        p.tri(first["L"], first["T"], first["R"], 9, GREEN, inward)
        p.tri(first["L"], first["R"], first["B"], 9, GREEN, inward)
    return p


def build_stem(rng):
    """Short hexagonal stalk with a slight lean and a pale cut on top. Its base is buried in the body."""
    p = Part()
    sides = 6
    lean = Vector((0.0018, 0.0008, 0))
    rings_def = [(0.0046, 0.0552, 0.0), (0.0041, 0.0640, 0.45), (0.0038, 0.0722, 1.0)]
    rings, centers = [], []
    for r, h, t in rings_def:
        c = Vector((0, 0, h)) + lean * t
        centers.append(c)
        rings.append([p.vert(c + Vector((math.cos(a) * r, math.sin(a) * r, 0)))
                      for a in (i * 2 * math.pi / sides + 0.3 + jit(rng, 0.08) for i in range(sides))])
    for j in range(len(rings) - 1):
        mid = (centers[j] + centers[j + 1]) / 2
        for i in range(sides):
            k = (i + 1) % sides
            a, b, c, d = rings[j][i], rings[j][k], rings[j + 1][k], rings[j + 1][i]
            cell = 10 if (i + j) % 2 else 9
            p.tri(a, b, c, cell, GREEN, p.centroid(a, b, c) - mid)
            p.tri(a, c, d, cell, GREEN, p.centroid(a, c, d) - mid)
    cap = p.vert(centers[-1] + Vector((0, 0, 0.0006)))
    for i in range(sides):
        k = (i + 1) % sides
        p.tri(cap, rings[-1][i], rings[-1][k], 12, GREEN, Vector((0, 0, 1)))
    return p


def build_collision():
    """8-sided convex hull with a flat base: the tomato rests on the counter and rolls only a little."""
    sides = 8
    profile = [(0.016, 0.0), (0.035, 0.006), (0.045, 0.020), (0.045, 0.040), (0.035, 0.055), (0.017, 0.062)]
    p = Part()
    rings = [[p.vert((math.cos(i * 2 * math.pi / sides) * r, math.sin(i * 2 * math.pi / sides) * r, h))
              for i in range(sides)] for r, h in profile]
    bottom, top = p.vert((0, 0, 0)), p.vert((0, 0, 0.063))
    center = Vector((0, 0, 0.031))
    for j in range(len(profile) - 1):
        for i in range(sides):
            k = (i + 1) % sides
            a, b, c, d = rings[j][i], rings[j][k], rings[j + 1][k], rings[j + 1][i]
            p.tri(a, b, c, 3, RED, p.centroid(a, b, c) - center)
            p.tri(a, c, d, 3, RED, p.centroid(a, c, d) - center)
    for i in range(sides):
        k = (i + 1) % sides
        p.tri(bottom, rings[0][i], rings[0][k], 3, RED, Vector((0, 0, -1)))
        p.tri(top, rings[-1][i], rings[-1][k], 3, RED, Vector((0, 0, 1)))
    return p


def cell_uv(cell):
    return ((cell % 4 + 0.5) * CELL / TEX, (cell // 4 + 0.5) * CELL / TEX)


def to_object(name, part, collection, materials=()):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in part.verts], [], part.faces)
    assert not mesh.validate(clean_customdata=False) and len(mesh.polygons) == len(part.faces), name
    for m in materials:
        mesh.materials.append(m)
    uv = mesh.uv_layers.new(name="UVMap")
    for poly, cell, mat in zip(mesh.polygons, part.cells, part.mats):
        poly.use_smooth = False  # faceted low-poly shading
        poly.material_index = mat if materials else 0
        for li in poly.loop_indices:
            uv.data[li].uv = cell_uv(cell)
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


# ---------------------------------------------------------------- texture and materials


def hex_color(h):
    return np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])


def build_texture():
    px = np.ones((TEX, TEX, 4))
    for y in range(TEX):  # Blender rows start at the bottom, like UV v = 0
        for x in range(TEX):
            px[y, x, :3] = hex_color(PALETTE[(y // CELL) * 4 + x // CELL])
    os.makedirs(os.path.dirname(PNG_PATH), exist_ok=True)
    img = bpy.data.images.new("TomatoPalette", TEX, TEX, alpha=False)
    img.pixels = px.ravel().tolist()
    img.filepath_raw = PNG_PATH
    img.file_format = "PNG"
    img.save()
    return img


def build_material(name, img):
    """Flat, matte material: palette texture sampled with Closest, no specular gloss."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    bsdf = nodes.get("Principled BSDF")
    tex = nodes.new("ShaderNodeTexImage")
    tex.image, tex.interpolation = img, "Closest"
    tex.location = (-320, 260)
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.9
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.2
    mat.diffuse_color = (*hex_color(PALETTE[3] if "Skin" in name else PALETTE[11]), 1)  # viewport solid colour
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
    cam.data.clip_start = 0.005
    scene.collection.objects.link(cam)
    scene.camera = cam
    center = Vector((0, 0, 0.034))
    shots = []
    for elev, az in [(8, 0), (30, 45), (89, 0), (-70, 20)]:  # side, 3/4, top, bottom
        e, a = math.radians(elev), math.radians(az)
        cam.location = center + 0.3 * Vector((math.cos(e) * math.sin(a), -math.cos(e) * math.cos(a), math.sin(e)))
        cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
        path = os.path.join(tempfile.gettempdir(), f"tomato_view_{len(shots)}.png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(path)
        shots.append(np.array(img.pixels[:]).reshape(img.size[1], img.size[0], 4))
        bpy.data.images.remove(img)
        os.remove(path)
    sheet = np.concatenate(shots, axis=1)
    out = bpy.data.images.new("TomatoPreview", sheet.shape[1], sheet.shape[0], alpha=False)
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


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0  # no Tomato.blend1 inside Assets/
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.cursor.location = (0, 0, 0)

    export_col = bpy.data.collections.new("Tomato_Export")
    parts_col = bpy.data.collections.new("Tomato_Parts")
    scene.collection.children.link(export_col)
    scene.collection.children.link(parts_col)

    img = build_texture()
    skin = build_material("Tomato_Skin", img)
    leaf = build_material("Tomato_Leaf", img)
    mats = (skin, leaf)

    rng = random.Random(SEED)
    body_part = build_body(rng)
    sepal_part = build_sepals(rng)
    stem_part = build_stem(rng)
    body = to_object("Tomato_Body", body_part, parts_col, mats)
    sepals = to_object("Tomato_Sepals", sepal_part, parts_col, mats)
    stem = to_object("Tomato_Stem", stem_part, parts_col, mats)
    assert signed_volume(body) > 0 and signed_volume(sepals) > 0, "inverted normals"

    # Join the parts into one mesh (one renderer, two submeshes) and move it to the export collection.
    bpy.ops.object.select_all(action="DESELECT")
    for o in (body, sepals, stem):
        o.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()
    tomato = body
    tomato.name = tomato.data.name = "Tomato"
    parts_col.objects.unlink(tomato)
    export_col.objects.link(tomato)

    collision = to_object("Tomato_Collision", build_collision(), export_col)
    collision.display_type = "WIRE"
    collision.hide_render = True
    assert signed_volume(collision) > 0, "inverted collision"

    # Pivot at the base: lowest point exactly at z = 0, origin at the world origin; bake transforms.
    min_z = min(v.co.z for v in tomato.data.vertices)
    for o in (tomato, collision):
        o.data.transform(Matrix.Translation((0, 0, -min_z)))
        o.data.update()
    bpy.ops.object.select_all(action="DESELECT")
    for o in (tomato, collision):
        o.select_set(True)
    bpy.context.view_layer.objects.active = tomato
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Export only the Tomato_Export collection.
    os.makedirs(OUT_DIR, exist_ok=True)
    layer_col = bpy.context.view_layer.layer_collection.children["Tomato_Export"]
    bpy.context.view_layer.active_layer_collection = layer_col
    bpy.ops.export_scene.fbx(
        filepath=FBX_PATH, use_active_collection=True, object_types={"MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", bake_space_transform=True,
        mesh_smooth_type="FACE", use_tspace=False, use_custom_props=False,
        add_leaf_bones=False, bake_anim=False, path_mode="STRIP",
    )

    os.makedirs(os.path.dirname(PREVIEW_PATH), exist_ok=True)
    render_preview(PREVIEW_PATH)
    img.filepath = PNG_PATH
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH, relative_remap=True, compress=True)

    co = [v.co for v in tomato.data.vertices]
    xs, ys, zs = [c.x for c in co], [c.y for c in co], [c.z for c in co]
    per_mat = [sum(1 for p in tomato.data.polygons if p.material_index == i) for i in range(2)]
    print(f"BRASA_TOMATO_BLENDER_OK tris={len(tomato.data.polygons)} verts={len(co)} "
          f"skinTris={per_mat[0]} leafTris={per_mat[1]} "
          f"size={max(xs) - min(xs):.4f}x{max(ys) - min(ys):.4f}x{max(zs) - min(zs):.4f} minZ={min(zs):.4f} "
          f"collisionTris={len(collision.data.polygons)} objects={[o.name for o in export_col.objects]}")


main()
