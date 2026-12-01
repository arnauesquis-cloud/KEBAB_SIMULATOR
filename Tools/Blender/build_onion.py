"""Low-poly whole red onion for BRASA Kebab VR, modelled in Blender.

Run (from the project folder):
    blender --background --factory-startup --python Tools/Blender/build_onion.py

Outputs (all inside the project):
    Assets/Models/Ingredients/Onion/Onion.blend                       editable Blender source
    Assets/Models/Ingredients/Onion/Onion.fbx                         Onion (render, 2 materials) + Onion_Collision (convex hull)
    Assets/Models/Ingredients/Onion/Textures/OnionPalette.png         32 px flat-colour palette, point filtered in Unity
    Assets/Models/Ingredients/Onion/Textures/OnionCrossSection.png    concentric rings for the cut faces of the future slicing system
    Documentation/Previews/09_Ceba.png                                side / 3-4 / top / bottom views

Units are metres. Pivot at the base of the onion (root tips at z = 0 in Blender, y = 0 in Unity).
About 0.087 m wide and 0.10 m tall with the dry stem (the tomato is 0.09 x 0.072 m).
Then run BRASA/10 in Unity to build the materials and the prefab.

Ready for the future slicing system (not implemented here, no pre-made slices):
    * every part (bulb, dry stem, each root) is a closed, outward-facing shell, so a mesh slicer can cap the cuts;
    * the bulb's long axis is the local up axis (Blender Z, Unity Y): rings come from cuts perpendicular to it;
    * the cut faces get Onion_Flesh, a separate material sampling OnionCrossSection.png (built in Unity).

Blender scene layout:
    Onion_Export      Onion, Onion_Collision   (the only objects written to the FBX)
    Onion_Parts       empty after the build: Bulb, Stem and Roots are built here and joined into Onion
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
OUT_DIR = os.path.join(ROOT, "Assets", "Models", "Ingredients", "Onion")
FBX_PATH = os.path.join(OUT_DIR, "Onion.fbx")
BLEND_PATH = os.path.join(OUT_DIR, "Onion.blend")
PNG_PATH = os.path.join(OUT_DIR, "Textures", "OnionPalette.png")
CROSS_PATH = os.path.join(OUT_DIR, "Textures", "OnionCrossSection.png")
PREVIEW_PATH = os.path.join(ROOT, "Documentation", "Previews", "09_Ceba.png")

SEED = 20261128

# Palette texture: 4 x 4 cells of 8 px. Every triangle samples the centre of one cell,
# so each facet gets one flat colour (no gradients, no gloss).
TEX, CELL = 32, 8
PALETTE = [
    "#571A3A",  # 0  deepest purple (underside)
    "#6B2147",  # 1
    "#7E2853",  # 2
    "#913060",  # 3  main purple
    "#A2396B",  # 4
    "#B04477",  # 5  magenta
    "#BE5484",  # 6  highlight facets
    "#CC7395",  # 7  pinkish patches
    "#CD8C88",  # 8  dry stem, salmon
    "#B06E6C",  # 9  dry stem, shadow
    "#E3CCA2",  # 10 beige, root plate
    "#C9A97A",  # 11 beige, roots
    "#A3855A",  # 12 beige, root shadow
    "#74244C",  # 13 neck purple
    "#913060",  # 14 spare (main purple)
    "#913060",  # 15 spare
]
SKIN, ROOT_MAT = 0, 1  # material slots

# Bulb profile from the root plate to the neck: (radius, height). Wider in the lower half,
# tapering into a narrow neck. The rings lean and twist a little, so it is not a solid of revolution.
SIDES = 14
PROFILE = [
    (0.0115, 0.0062),
    (0.0222, 0.0090),
    (0.0325, 0.0150),
    (0.0400, 0.0245),
    (0.0432, 0.0355),
    (0.0425, 0.0460),
    (0.0378, 0.0565),
    (0.0295, 0.0655),
    (0.0190, 0.0735),
    (0.0105, 0.0805),
    (0.0064, 0.0865),
    (0.0049, 0.0915),
]
NECK_TOP = 0.0935
LEAN = Vector((0.0040, 0.0014, 0))  # neck offset at the top
OVAL_Y = 0.94                        # slightly oval cross-section
TWIST = 0.14                         # radians, base to neck: the faint spiral of the skin
PLATE = [(0.0075, 0.0053), (0.0, 0.0049)]  # root plate: inner ring and centre, slightly domed downwards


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


def axis_at(h):
    """Centre of the bulb at height h: straight at the base, leaning towards the neck."""
    t = h / NECK_TOP
    return LEAN * (t * t)


def skin_cell(rng, normal_z, height, column_bias):
    """Darker at the base, lighter on the shoulders, with per-column stripes and a few pink patches."""
    t = 0.5 * (normal_z * 0.5 + 0.5) + 0.5 * min(height / 0.072, 1.0)
    base = 1 + round(t * 4) + column_bias  # ~1..6
    if height > 0.078:  # neck: darker and duller
        base = rng.choice((2, 3, 13, 4))
    elif base >= 4 and rng.random() < 0.08:
        return 7
    step = rng.choices((-1, 0, 0, 0, 1), k=1)[0]
    return max(0, min(6, base + step))


def build_bulb(rng):
    p = Part()
    n = len(PROFILE)
    col_radius = [1 + jit(rng, 0.035) for _ in range(SIDES)]  # straight ridges from root to neck
    col_phase = [jit(rng, 0.06) for _ in range(SIDES)]
    col_bias = [rng.choice((-1, 0, 0, 1)) for _ in range(SIDES)]
    rings = []
    for j, (r, h) in enumerate(PROFILE):
        t = h / NECK_TOP
        ridge = math.sin(math.pi * min(t / 0.9, 1.0))  # ridges fade at the plate and in the neck
        c = axis_at(h)
        ring = []
        for i in range(SIDES):
            a = (i * 2 * math.pi / SIDES) + col_phase[i] + TWIST * t
            rr = r * (1 + (col_radius[i] - 1) * ridge) + jit(rng, 0.0006 * ridge)
            hh = h + (jit(rng, 0.0006) if 0 < j < n - 1 else 0)
            ring.append(p.vert((c.x + math.cos(a) * rr, c.y + math.sin(a) * rr * OVAL_Y, hh)))
        rings.append(ring)

    def center_at(z):
        c = axis_at(z)
        return Vector((c.x, c.y, z))

    for j in range(n - 1):
        lo, hi = rings[j], rings[j + 1]
        for i in range(SIDES):
            k = (i + 1) % SIDES
            quad = (lo[i], lo[k], hi[k], hi[i])
            mid = p.centroid(*quad)
            out = mid - center_at(mid.z)
            cell = skin_cell(rng, out.normalized().z, mid.z, col_bias[i])
            if j == 0:
                cell = rng.choice((0, 1))  # underside next to the root plate
            tris = ((quad[0], quad[1], quad[2]), (quad[0], quad[2], quad[3])) if (i + j) % 2 else \
                   ((quad[0], quad[1], quad[3]), (quad[1], quad[2], quad[3]))
            for idx, tri in enumerate(tris):
                c2 = cell
                if idx == 1 and rng.random() < 0.25 and cell <= 6:  # a few facets break the quad
                    c2 = max(0, min(6, cell + rng.choice((-1, 1))))
                p.tri(*tri, c2, SKIN, p.centroid(*tri) - center_at(p.centroid(*tri).z))

    # Neck cap (hidden under the dry stem).
    top = p.vert(center_at(NECK_TOP))
    for i in range(SIDES):
        k = (i + 1) % SIDES
        p.tri(top, rings[-1][i], rings[-1][k], 13, SKIN, Vector((0, 0, 1)))

    # Root plate: beige ring and dome under the bulb.
    (r_in, h_in), (_, h_c) = PLATE
    inner = [p.vert((math.cos(a) * r_in, math.sin(a) * r_in * OVAL_Y, h_in + jit(rng, 0.0002)))
             for a in (i * 2 * math.pi / SIDES + jit(rng, 0.05) for i in range(SIDES))]
    centre = p.vert((0, 0, h_c))
    down = Vector((0, 0, -1))
    for i in range(SIDES):
        k = (i + 1) % SIDES
        first = rings[0]
        p.tri(first[i], first[k], inner[k], 11, ROOT_MAT, down)
        p.tri(first[i], inner[k], inner[i], 11 if i % 3 else 12, ROOT_MAT, down)
        p.tri(centre, inner[i], inner[k], 10, ROOT_MAT, down)
    return p


def build_stem(rng):
    """Short dry stalk on top of the neck: leaning hexagonal tube with a ragged, slightly flared tip."""
    p = Part()
    sides = 6
    base = axis_at(NECK_TOP)
    extra_lean = Vector((0.0012, 0.0005, 0))
    rings_def = [(0.0052, 0.0890, 0.0), (0.0047, 0.0940, 0.5), (0.0043, 0.0975, 0.85)]
    rings, centers = [], []
    for r, h, t in rings_def:
        c = Vector((base.x, base.y, h)) + extra_lean * t
        centers.append(c)
        rings.append([p.vert(c + Vector((math.cos(a) * r, math.sin(a) * r, 0)))
                      for a in (i * 2 * math.pi / sides + 0.2 + jit(rng, 0.08) for i in range(sides))])
    # Ragged tip: flared ring with alternating heights, like a torn dry leaf.
    tip_c = Vector((base.x, base.y, 0.0992)) + extra_lean
    tip = []
    for i in range(sides):
        a = i * 2 * math.pi / sides + 0.2 + jit(rng, 0.1)
        r = 0.0056 + jit(rng, 0.0006)
        tip.append(p.vert(tip_c + Vector((math.cos(a) * r, math.sin(a) * r, 0.0014 if i % 2 else -0.0006))))
    rings.append(tip)
    centers.append(tip_c)
    for j in range(len(rings) - 1):
        mid = (centers[j] + centers[j + 1]) / 2
        for i in range(sides):
            k = (i + 1) % sides
            a, b, c, d = rings[j][i], rings[j][k], rings[j + 1][k], rings[j + 1][i]
            cell = 8 if (i + j) % 2 else 9
            p.tri(a, b, c, cell, SKIN, p.centroid(a, b, c) - mid)
            p.tri(a, c, d, cell, SKIN, p.centroid(a, c, d) - mid)
    hollow = p.vert(tip_c - Vector((0, 0, 0.0012)))  # sunken dry centre
    for i in range(sides):
        k = (i + 1) % sides
        p.tri(hollow, rings[-1][i], rings[-1][k], 9, SKIN, Vector((0, 0, 1)))
    bottom = p.vert(centers[0] - Vector((0, 0, 0.0004)))  # buried in the neck, closes the shell
    for i in range(sides):
        k = (i + 1) % sides
        p.tri(bottom, rings[0][i], rings[0][k], 9, SKIN, Vector((0, 0, -1)))
    return p


def plate_height(rho):
    (r_in, h_in), (_, h_c) = PLATE
    r0, h0 = PROFILE[0]
    if rho <= r_in:
        return h_c + (h_in - h_c) * rho / r_in
    return h_in + (h0 - h_in) * (rho - r_in) / (r0 - r_in)


def build_roots(rng, count=13):
    """Short beige root strands fanning out from the plate: tapered triangular prisms with a slight curl."""
    p = Part()
    for k in range(count):
        theta = 2 * math.pi * k / count + jit(rng, 0.25)
        radial = Vector((math.cos(theta), math.sin(theta) * OVAL_Y, 0)).normalized()
        side = Vector((-radial.y, radial.x, 0))
        rho0 = 0.0020 + rng.random() * 0.0060
        start = radial * rho0 + Vector((0, 0, plate_height(rho0) + 0.0007))  # root base slightly inside the plate
        out = 0.55 + rng.random() * 0.85
        direction = (radial * out + Vector((0, 0, -1))).normalized()
        length = 0.0058 + rng.random() * 0.0035
        curl = side * jit(rng, 0.0014)
        spine = [start, start + direction * length * 0.5 + curl * 0.4, start + direction * length + curl]
        widths = [0.0013, 0.0009]
        rows = []
        for s, w in zip(spine[:-1], widths):
            fwd = direction
            u = fwd.cross(side).normalized()
            rows.append([p.vert(s + side * w), p.vert(s - side * w), p.vert(s + u * w * 1.1)])
        tip = p.vert(spine[-1])
        for j in range(len(rows) - 1):
            a, b = rows[j], rows[j + 1]
            mid = (spine[j] + spine[j + 1]) / 2
            for i in range(3):
                n_ = (i + 1) % 3
                cell = 11 if i == 2 else 12
                p.tri(a[i], a[n_], b[n_], cell, ROOT_MAT, p.centroid(a[i], a[n_], b[n_]) - mid)
                p.tri(a[i], b[n_], b[i], cell, ROOT_MAT, p.centroid(a[i], b[n_], b[i]) - mid)
        last = rows[-1]
        for i in range(3):
            n_ = (i + 1) % 3
            tri = (last[i], last[n_], tip)
            p.tri(*tri, 11 if i == 2 else 12, ROOT_MAT, p.centroid(*tri) - (spine[-2] + spine[-1]) / 2)
        first = rows[0]
        p.tri(first[0], first[1], first[2], 12, ROOT_MAT, spine[0] - spine[1])
    return p


def build_collision(collection):
    """10-sided convex hull of the bulb, from the root tips (flat base at z = 0) to the top of the dry stem."""
    sides = 10
    pts = []
    for r, h in PROFILE[1:] + [(0.0050, NECK_TOP), (0.0050, 0.0992)]:
        c = axis_at(min(h, NECK_TOP)) + (Vector((0.0012, 0.0005, 0)) if h > NECK_TOP else Vector())
        for i in range(sides):
            a = i * 2 * math.pi / sides
            pts.append((c.x + math.cos(a) * r * 0.99, c.y + math.sin(a) * r * 0.99 * OVAL_Y, h))
    for i in range(sides):  # footprint of the roots
        a = i * 2 * math.pi / sides
        pts.append((math.cos(a) * 0.0105, math.sin(a) * 0.0105 * OVAL_Y, 0.0))
    bm = bmesh.new()
    verts = [bm.verts.new(v) for v in pts]
    res = bmesh.ops.convex_hull(bm, input=verts)
    loose = {g for g in res["geom_interior"] + res["geom_unused"] if isinstance(g, bmesh.types.BMVert)}
    bmesh.ops.delete(bm, geom=list(loose), context="VERTS")
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    mesh = bpy.data.meshes.new("Onion_Collision")
    bm.to_mesh(mesh)
    bm.free()
    for poly in mesh.polygons:
        poly.use_smooth = False
    obj = bpy.data.objects.new("Onion_Collision", mesh)
    collection.objects.link(obj)
    return obj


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


def is_closed(obj):
    """Every edge shared by exactly two faces: closed shells, as a mesh slicer needs to cap a cut."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    ok = all(len(e.link_faces) == 2 for e in bm.edges)
    bm.free()
    return ok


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


def build_palette():
    px = np.ones((TEX, TEX, 4))
    for y in range(TEX):  # Blender rows start at the bottom, like UV v = 0
        for x in range(TEX):
            px[y, x, :3] = hex_color(PALETTE[(y // CELL) * 4 + x // CELL])
    return save_image("OnionPalette", px, PNG_PATH)


def build_cross_section(size=128):
    """Flat cut face of a red onion: purple skin edge, pale layers separated by magenta lines."""
    flesh, core, line, skin = (hex_color(c) for c in ("#EBD2DC", "#F3E4E8", "#B9578A", "#6E2148"))
    px = np.ones((size, size, 4))
    yy, xx = np.mgrid[0:size, 0:size]
    r = np.hypot(xx + 0.5 - size / 2, yy + 0.5 - size / 2) / (size / 2)
    rgb = np.where(r[..., None] < 0.24, core, flesh)
    for ring in (0.36, 0.50, 0.63, 0.76, 0.87):
        rgb = np.where((np.abs(r - ring) < 0.022)[..., None], line, rgb)
    rgb = np.where((r > 0.94)[..., None], skin, rgb)
    px[..., :3] = rgb
    return save_image("OnionCrossSection", px, CROSS_PATH)


def build_material(name, img, viewport):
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
    mat.diffuse_color = (*hex_color(viewport), 1)  # viewport solid colour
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
    center = Vector((0, 0, 0.052))
    shots = []
    for elev, az in [(8, 0), (30, 45), (89, 0), (-70, 20)]:  # side, 3/4, top, bottom
        e, a = math.radians(elev), math.radians(az)
        cam.location = center + 0.36 * Vector((math.cos(e) * math.sin(a), -math.cos(e) * math.cos(a), math.sin(e)))
        cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
        path = os.path.join(tempfile.gettempdir(), f"onion_view_{len(shots)}.png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(path)
        shots.append(np.array(img.pixels[:]).reshape(img.size[1], img.size[0], 4))
        bpy.data.images.remove(img)
        os.remove(path)
    sheet = np.concatenate(shots, axis=1)
    out = bpy.data.images.new("OnionPreview", sheet.shape[1], sheet.shape[0], alpha=False)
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
    bpy.context.preferences.filepaths.save_version = 0  # no Onion.blend1 inside Assets/
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.cursor.location = (0, 0, 0)

    export_col = bpy.data.collections.new("Onion_Export")
    parts_col = bpy.data.collections.new("Onion_Parts")
    scene.collection.children.link(export_col)
    scene.collection.children.link(parts_col)

    img = build_palette()
    cross = build_cross_section()
    skin = build_material("Onion_Skin", img, PALETTE[3])
    root = build_material("Onion_Root", img, PALETTE[11])
    flesh = build_material("Onion_Flesh", cross, "#EBD2DC")  # cut faces only: kept in the .blend for reference
    flesh.node_tree.nodes["Image Texture"].interpolation = "Linear"
    flesh.use_fake_user = True
    mats = (skin, root)

    rng = random.Random(SEED)
    bulb = to_object("Onion_Bulb", build_bulb(rng), parts_col, mats)
    stem = to_object("Onion_Stem", build_stem(rng), parts_col, mats)
    roots = to_object("Onion_Roots", build_roots(rng), parts_col, mats)
    for o in (bulb, stem, roots):
        assert signed_volume(o) > 0, "inverted normals: " + o.name
        assert is_closed(o), "open shell: " + o.name

    # Join the parts into one mesh (one renderer, two submeshes) and move it to the export collection.
    bpy.ops.object.select_all(action="DESELECT")
    for o in (bulb, stem, roots):
        o.select_set(True)
    bpy.context.view_layer.objects.active = bulb
    bpy.ops.object.join()
    onion = bulb
    onion.name = onion.data.name = "Onion"
    parts_col.objects.unlink(onion)
    export_col.objects.link(onion)

    collision = build_collision(export_col)
    collision.display_type = "WIRE"
    collision.hide_render = True
    assert signed_volume(collision) > 0, "inverted collision"

    # Pivot at the base: lowest point exactly at z = 0, origin at the world origin; bake transforms.
    min_z = min(v.co.z for v in onion.data.vertices)
    for o in (onion, collision):
        o.data.transform(Matrix.Translation((0, 0, -min_z)))
        o.data.update()
    col_min = min(v.co.z for v in collision.data.vertices)
    collision.data.transform(Matrix.Translation((0, 0, -col_min)))  # hull base on the same floor as the root tips
    collision.data.update()
    bpy.ops.object.select_all(action="DESELECT")
    for o in (onion, collision):
        o.select_set(True)
    bpy.context.view_layer.objects.active = onion
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Export only the Onion_Export collection.
    os.makedirs(OUT_DIR, exist_ok=True)
    layer_col = bpy.context.view_layer.layer_collection.children["Onion_Export"]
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
    cross.filepath = CROSS_PATH
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH, relative_remap=True, compress=True)

    co = [v.co for v in onion.data.vertices]
    xs, ys, zs = [c.x for c in co], [c.y for c in co], [c.z for c in co]
    cz = [v.co.z for v in collision.data.vertices]
    per_mat = [sum(1 for p in onion.data.polygons if p.material_index == i) for i in range(2)]
    print(f"BRASA_ONION_BLENDER_OK tris={len(onion.data.polygons)} verts={len(co)} "
          f"skinTris={per_mat[0]} rootTris={per_mat[1]} "
          f"size={max(xs) - min(xs):.4f}x{max(ys) - min(ys):.4f}x{max(zs) - min(zs):.4f} minZ={min(zs):.4f} "
          f"collisionTris={len(collision.data.polygons)} collisionZ={min(cz):.4f}-{max(cz):.4f} "
          f"objects={[o.name for o in export_col.objects]}")


main()
