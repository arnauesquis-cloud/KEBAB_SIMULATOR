"""Low-poly vertical kebab meat roll (doner) on its spit, for BRASA Kebab VR, modelled in Blender.

Run (from the project folder):
    blender --background --factory-startup --python Tools/Blender/build_kebab_meat.py

Outputs (all inside the project):
    Assets/Models/Ingredients/KebabMeat/KebabMeat.blend               editable Blender source
    Assets/Models/Ingredients/KebabMeat/KebabMeat.fbx                 KebabMeat (empty root) > KebabMeat_Meat, KebabMeat_Skewer, KebabMeat_Collision
    Assets/Models/Ingredients/KebabMeat/KebabMeat_Layout.json         lathe grid of the meat surface (Unity space) for the future cutting system
    Assets/Models/Ingredients/KebabMeat/Textures/KebabMeatPalette.png 32 px flat-colour palette, point filtered in Unity
    Documentation/Previews/08_RotlloCarn.png                          front / 3-4 / top / bottom views

Units are metres. Pivot of every object: the spit axis at the bottom tip of the rod (z = 0 in Blender,
y = 0 in Unity), so the roll turns around its own vertical axis. Meat: 0.60 m tall, about 0.17 m wide at the
bottom and 0.33 m at the shoulder, sized for the rotisserie on the counter. Then run BRASA/09 in Unity.

Cutting-ready structure (nothing is cut yet):
    * The meat side is a regular lathe grid: RINGS rings x SECTORS sectors, ring-major, every vertex at a known
      (angle, radius, height). Two rings per meat layer (crease + bulge), so a slice removes whole layer bands.
    * The same grid is written to KebabMeat_Layout.json, so Unity can rebuild a thinner mesh at runtime by
      reducing radii where the knife passes, without guessing anything from the imported (split) vertices.
    * Meat, skewer and collision are separate objects: the meat can shrink while the rod stays intact.
"""
import json
import math
import os
import random
import tempfile

import bmesh
import bpy
import numpy as np
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "Models", "Ingredients", "KebabMeat")
FBX_PATH = os.path.join(OUT_DIR, "KebabMeat.fbx")
BLEND_PATH = os.path.join(OUT_DIR, "KebabMeat.blend")
LAYOUT_PATH = os.path.join(OUT_DIR, "KebabMeat_Layout.json")
PNG_PATH = os.path.join(OUT_DIR, "Textures", "KebabMeatPalette.png")
PREVIEW_PATH = os.path.join(ROOT, "Documentation", "Previews", "08_RotlloCarn.png")

SEED = 20261128

# Palette texture: 4 x 4 cells of 8 px; every triangle samples one cell centre (one flat colour per facet).
TEX, CELL = 32, 8
PALETTE = [
    "#4E2716", "#5E301B", "#6D3920",  # 0-2   dark roasted brown   (Meat_Dark)
    "#86402A", "#974A2E", "#A65535",  # 3-5   reddish brown        (Meat_Red)
    "#B9652F", "#C97537", "#D78844",  # 6-8   toasted orange crust (Meat_Roasted)
    "#7C7F82", "#979A9D", "#B2B4B6",  # 9-11  grey steel           (Spit_Metal)
    "#5B5E61", "#C97537", "#C97537", "#C97537",  # 12 dark steel, 13-15 spare
]
MATERIALS = ["Meat_Dark", "Meat_Red", "Meat_Roasted", "Spit_Metal"]
DARK, RED, ROAST, METAL = range(4)
FAMILY = {DARK: (0, 1, 2), RED: (3, 4, 5), ROAST: (6, 7, 8), METAL: (9, 10, 11)}

# Dimensions (metres, Blender Z up, spit axis on Z).
SECTORS = 16
LAYERS = 14
ROD_HALF = 0.010                     # square steel rod, 2 cm
ROD_TOP = 0.785
PLATE_Z, PLATE_T, PLATE_R = 0.052, 0.012, 0.108
MEAT_BOTTOM = PLATE_Z + PLATE_T + 0.001
MEAT_HEIGHT = 0.60
MEAT_TOP = MEAT_BOTTOM + MEAT_HEIGHT
R_BOTTOM, R_TOP = 0.084, 0.168
MIN_CUT_RADIUS = ROD_HALF * 1.42 + 0.012  # keep meat around the rod when cutting later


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


def base_radius(t):
    """Slightly conical: narrow at the bottom, widest just under the rounded top shoulder."""
    r = R_BOTTOM + (R_TOP - R_BOTTOM) * t ** 0.8
    if t > 0.84:
        r *= 1 - ((t - 0.84) / 0.16) ** 2 * 0.16
    return r


def build_meat(rng):
    """Lathe grid of stacked, overlapping meat layers + domed top and flat bottom caps.

    Returns the Part plus the grid description used for KebabMeat_Layout.json.
    """
    p = Part()
    # Uneven layer thicknesses, normalised to the meat height.
    weights = [0.8 + rng.random() * 0.4 for _ in range(LAYERS)]
    scale = MEAT_HEIGHT / sum(weights)
    bounds = [MEAT_BOTTOM]
    for w in weights:
        bounds.append(bounds[-1] + w * scale)
    # Wavy boundary between layers: each boundary has its own phase, flat at both ends.
    phases = [(rng.random() * 6.283, rng.random() * 6.283) for _ in bounds]
    amps = [0.0 if k in (0, LAYERS) else 0.0070 for k in range(LAYERS + 1)]

    def wave(k, a):
        f1, f2 = phases[k]
        return amps[k] * (math.sin(2 * a + f1) + 0.5 * math.sin(3 * a + f2))

    layer_out = [jit(rng, 0.0025) for _ in range(LAYERS)]
    twist = [jit(rng, 0.06) for _ in range(2 * LAYERS + 1)]

    grid, ring_layer, ring_role = [], [], []  # ring-major: grid[ring][sector] = vertex index
    for ring in range(2 * LAYERS + 1):
        k, bulge = ring // 2, ring % 2
        row = []
        for s in range(SECTORS):
            a = (s + 0.5 * (ring % 2)) * 2 * math.pi / SECTORS + twist[ring] + jit(rng, 0.03)
            if bulge:  # middle of layer k: pushed out, overlapping the layer below
                h0, h1 = bounds[k] + wave(k, a), bounds[k + 1] + wave(k + 1, a)
                h = h0 + (h1 - h0) * 0.55 + jit(rng, 0.0012)
                t = (h - MEAT_BOTTOM) / MEAT_HEIGHT
                lump = 0.003 * math.sin(3 * a + k * 1.7) + jit(rng, 0.002)
                r = base_radius(t) + 0.0025 + layer_out[k] + lump
            else:  # crease between two layers
                h = bounds[k] + wave(k, a) + (jit(rng, 0.0010) if 0 < k < LAYERS else 0)
                t = (h - MEAT_BOTTOM) / MEAT_HEIGHT
                r = base_radius(t) - 0.0015 + jit(rng, 0.0012)
                if k == 0:
                    r -= 0.006  # tucked bottom edge
            row.append(p.vert((math.cos(a) * r, math.sin(a) * r, h)))
        grid.append(row)
        ring_layer.append(min(k, LAYERS - 1))
        ring_role.append("bulge" if bulge else "crease")

    # Layer materials: mostly reddish / toasted, some dark, never three alike in a row.
    layer_mat = []
    for k in range(LAYERS):
        while True:
            m = rng.choices((RED, ROAST, DARK), weights=(0.42, 0.36, 0.22))[0]
            if len(layer_mat) < 2 or not (layer_mat[-1] == layer_mat[-2] == m):
                break
        layer_mat.append(m)

    axis_c = lambda z: Vector((0, 0, z))
    cell_material = []
    for band in range(2 * LAYERS):
        k, upper = band // 2, band % 2
        lo, hi = grid[band], grid[band + 1]
        offset_up = (band + 1) % 2  # ring band+1 is shifted by half a sector when it is odd
        for s in range(SECTORS):
            n = (s + 1) % SECTORS
            mat = layer_mat[k]
            # Smooth noise around the roll: patches several facets wide instead of confetti.
            patch = 0.6 * math.sin(s * 0.8 + k * 2.1) + 0.5 * math.sin(s * 0.35 - k * 1.3) + jit(rng, 0.25)
            if patch > 0.75:
                mat = ROAST  # crisp crust patches
            elif patch < -0.8 or (not upper and rng.random() < 0.25):
                mat = DARK  # charred spots and shadowed creases under overlapping layers
            cell_material.append(mat)
            if offset_up:  # hi[s] sits between lo[s] and lo[n]
                tris = ((lo[s], lo[n], hi[s]), (hi[s], lo[n], hi[n]))
            else:  # lo[s] sits between hi[s] and hi[n]
                tris = ((hi[s], hi[n], lo[s]), (lo[s], hi[n], lo[n]))
            for tri in tris:
                c = p.centroid(*tri)
                p.tri(*tri, rng.choice(FAMILY[mat]), mat, c - axis_c(c.z))

    # Domed top: one inner ring and a centre slightly above the shoulder (crust on top).
    top = grid[-1]
    inner = []
    for s in range(SECTORS):
        v = p.verts[top[s]]
        a = math.atan2(v.y, v.x) + math.pi / SECTORS
        r = math.hypot(v.x, v.y) * 0.62
        inner.append(p.vert((math.cos(a) * r, math.sin(a) * r, MEAT_TOP + 0.012 + jit(rng, 0.002))))
    top_center = p.vert((0, 0, MEAT_TOP + 0.017))
    for s in range(SECTORS):
        n = (s + 1) % SECTORS
        for tri in ((top[s], top[n], inner[s]), (inner[s], top[n], inner[n])):
            c = p.centroid(*tri)
            m = ROAST if rng.random() < 0.6 else RED
            p.tri(*tri, rng.choice(FAMILY[m]), m, c - Vector((0, 0, MEAT_TOP - 0.05)))
        m = RED if s % 3 else DARK
        p.tri(top_center, inner[s], inner[n], rng.choice(FAMILY[m]), m, Vector((0, 0, 1)))

    # Flat bottom resting on the plate.
    bottom_center = p.vert((0, 0, MEAT_BOTTOM))
    for s in range(SECTORS):
        n = (s + 1) % SECTORS
        p.tri(bottom_center, grid[0][s], grid[0][n], rng.choice(FAMILY[DARK]), DARK, Vector((0, 0, -1)))

    layout = {
        "grid": grid, "ring_layer": ring_layer, "ring_role": ring_role, "cell_material": cell_material,
        "layer_material": layer_mat, "layer_bounds": bounds, "top_center": MEAT_TOP + 0.017,
    }
    return p, layout


def box_prism(p, sides, radius, z0, z1, angle0, mat, cells, center_xy=(0, 0), cap_cells=None):
    """Closed n-sided prism around the Z axis (rod, plate)."""
    cx, cy = center_xy
    lo, hi = [], []
    for i in range(sides):
        a = angle0 + i * 2 * math.pi / sides
        lo.append(p.vert((cx + math.cos(a) * radius, cy + math.sin(a) * radius, z0)))
        hi.append(p.vert((cx + math.cos(a) * radius, cy + math.sin(a) * radius, z1)))
    mid = Vector((cx, cy, (z0 + z1) / 2))
    for i in range(sides):
        k = (i + 1) % sides
        cell = cells[i % len(cells)]
        for tri in ((lo[i], lo[k], hi[k]), (lo[i], hi[k], hi[i])):
            p.tri(*tri, cell, mat, p.centroid(*tri) - mid)
    cap_cells = cap_cells or (cells[0], cells[-1])
    for i in range(1, sides - 1):
        p.tri(lo[0], lo[i], lo[i + 1], cap_cells[0], mat, Vector((0, 0, -1)))
        p.tri(hi[0], hi[i], hi[i + 1], cap_cells[1], mat, Vector((0, 0, 1)))


def build_skewer():
    """Square steel rod through the whole roll (visible above and below) and an octagonal drip plate."""
    p = Part()
    box_prism(p, 4, ROD_HALF * math.sqrt(2), 0.0, ROD_TOP, math.pi / 4, METAL, (9, 10, 11, 10), cap_cells=(12, 11))
    box_prism(p, 8, PLATE_R, PLATE_Z, PLATE_Z + PLATE_T, math.pi / 8, METAL, (10, 9), cap_cells=(12, 11))
    return p


def build_collision(meat_part):
    """12-sided convex frustum around the meat only (static: it does not need to turn with the meat)."""
    sides = 12
    circum = 1 / math.cos(math.pi / sides)
    pts = meat_part.verts
    heights = [MEAT_BOTTOM, MEAT_BOTTOM + MEAT_HEIGHT * 0.35, MEAT_BOTTOM + MEAT_HEIGHT * 0.7, MEAT_TOP - 0.02]
    profile = []
    for i, h in enumerate(heights):
        lo = heights[i - 1] if i else MEAT_BOTTOM
        hi = heights[i + 1] if i + 1 < len(heights) else MEAT_TOP
        r = max(math.hypot(v.x, v.y) for v in pts if lo - 1e-6 <= v.z <= hi + 1e-6)
        profile.append((r * circum, h))
    profile.append((profile[-1][0] * 0.62, MEAT_TOP + 0.017))
    p = Part()
    rings = [[p.vert((math.cos(i * 2 * math.pi / sides) * r, math.sin(i * 2 * math.pi / sides) * r, h))
              for i in range(sides)] for r, h in profile]
    center = Vector((0, 0, MEAT_BOTTOM + MEAT_HEIGHT / 2))
    for j in range(len(profile) - 1):
        for i in range(sides):
            k = (i + 1) % sides
            a, b, c, d = rings[j][i], rings[j][k], rings[j + 1][k], rings[j + 1][i]
            for tri in ((a, b, c), (a, c, d)):
                p.tri(*tri, 4, RED, p.centroid(*tri) - center)
    for i in range(1, sides - 1):
        p.tri(rings[0][0], rings[0][i], rings[0][i + 1], 4, RED, Vector((0, 0, -1)))
        p.tri(rings[-1][0], rings[-1][i], rings[-1][i + 1], 4, RED, Vector((0, 0, 1)))
    return p


def cell_uv(cell):
    return ((cell % 4 + 0.5) * CELL / TEX, (cell // 4 + 0.5) * CELL / TEX)


def to_object(name, part, collection, materials, remap=None):
    """remap: part material id -> slot index in `materials`."""
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in part.verts], [], part.faces)
    assert not mesh.validate(clean_customdata=False) and len(mesh.polygons) == len(part.faces), name
    for m in materials:
        mesh.materials.append(m)
    uv = mesh.uv_layers.new(name="UVMap")
    for poly, cell, mat in zip(mesh.polygons, part.cells, part.mats):
        poly.use_smooth = False  # faceted low-poly shading
        poly.material_index = remap[mat] if remap else 0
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
    img = bpy.data.images.new("KebabMeatPalette", TEX, TEX, alpha=False)
    img.pixels = px.ravel().tolist()
    img.filepath_raw = PNG_PATH
    img.file_format = "PNG"
    img.save()
    return img


def build_material(name, img, swatch):
    """Flat, matte material: palette texture sampled with Closest, no realistic gloss."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    bsdf = nodes.get("Principled BSDF")
    tex = nodes.new("ShaderNodeTexImage")
    tex.image, tex.interpolation = img, "Closest"
    tex.location = (-320, 260)
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.9 if name.startswith("Meat") else 0.6
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.2
    mat.diffuse_color = (*hex_color(PALETTE[swatch]), 1)  # viewport solid colour
    return mat


# ---------------------------------------------------------------- layout for the cutting system


def to_unity(v):
    """Blender (x, y, z) -> Unity (-x, z, -y) for an FBX exported with -Z forward / Y up and baked space transform."""
    return (-v.x, v.z, -v.y)


def write_layout(meat_part, info):
    grid = info["grid"]
    angle, radius, height = [], [], []
    for row in grid:
        for vi in row:
            x, y, z = to_unity(meat_part.verts[vi])
            angle.append(round(math.degrees(math.atan2(z, x)) % 360, 4))
            radius.append(round(math.hypot(x, z), 5))
            height.append(round(y, 5))
    data = {
        "version": 1,
        "space": "Unity local space of KebabMeat_Meat (= prefab root). Axis = +Y through the origin. Metres, degrees.",
        "rings": len(grid),
        "sectors": SECTORS,
        "layers": LAYERS,
        "meatBottom": round(MEAT_BOTTOM, 5),
        "meatTop": round(MEAT_TOP, 5),
        "topCenter": round(info["top_center"], 5),
        "rodHalfWidth": ROD_HALF,
        "minCutRadius": round(MIN_CUT_RADIUS, 5),
        "materials": MATERIALS[:3],
        "angleDeg": angle,      # [ring * sectors + sector]
        "radius": radius,       # [ring * sectors + sector]
        "height": height,       # [ring * sectors + sector]
        "ringLayer": info["ring_layer"],
        "ringIsBulge": [1 if r == "bulge" else 0 for r in info["ring_role"]],
        "layerMaterial": info["layer_material"],
        "cellMaterial": info["cell_material"],  # [band * sectors + sector], band = ring .. ring + 1
        "layerBounds": [round(b, 5) for b in info["layer_bounds"]],
    }
    with open(LAYOUT_PATH, "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, separators=(",", ":"))
    return data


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
    center = Vector((0, 0, 0.39))
    shots = []
    for elev, az, dist in [(6, 0, 2.15), (25, 45, 2.15), (89, 0, 1.6), (-70, 20, 1.6)]:  # front, 3/4, top, bottom
        e, a = math.radians(elev), math.radians(az)
        cam.location = center + dist * Vector((math.cos(e) * math.sin(a), -math.cos(e) * math.cos(a), math.sin(e)))
        cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
        path = os.path.join(tempfile.gettempdir(), f"kebab_meat_view_{len(shots)}.png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(path)
        shots.append(np.array(img.pixels[:]).reshape(img.size[1], img.size[0], 4))
        bpy.data.images.remove(img)
        os.remove(path)
    sheet = np.concatenate(shots, axis=1)
    out = bpy.data.images.new("KebabMeatPreview", sheet.shape[1], sheet.shape[0], alpha=False)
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
    bpy.context.preferences.filepaths.save_version = 0  # no KebabMeat.blend1 inside Assets/
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.cursor.location = (0, 0, 0)

    export_col = bpy.data.collections.new("KebabMeat_Export")
    scene.collection.children.link(export_col)

    img = build_texture()
    mats = [build_material(n, img, s) for n, s in zip(MATERIALS, (1, 4, 7, 10))]

    rng = random.Random(SEED)
    meat_part, info = build_meat(rng)
    skewer_part = build_skewer()
    collision_part = build_collision(meat_part)

    root = bpy.data.objects.new("KebabMeat", None)  # empty: spit axis, bottom tip of the rod
    root.empty_display_type = "SINGLE_ARROW"
    root.empty_display_size = 0.25
    export_col.objects.link(root)
    meat = to_object("KebabMeat_Meat", meat_part, export_col, mats[:3], remap={DARK: 0, RED: 1, ROAST: 2})
    skewer = to_object("KebabMeat_Skewer", skewer_part, export_col, mats[3:])
    collision = to_object("KebabMeat_Collision", collision_part, export_col, ())
    collision.display_type = "WIRE"
    collision.hide_render = True
    for o in (meat, skewer, collision):
        assert signed_volume(o) > 0, "inverted normals: " + o.name
        o.parent = root

    # Every pivot on the spit axis at z = 0; bake transforms so Unity gets identity transforms.
    bpy.ops.object.select_all(action="DESELECT")
    for o in (root, meat, skewer, collision):
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for o in (meat, skewer, collision):
        assert o.location.length < 1e-9 and o.matrix_world.is_identity, o.name

    os.makedirs(OUT_DIR, exist_ok=True)
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection.children["KebabMeat_Export"]
    bpy.ops.export_scene.fbx(
        filepath=FBX_PATH, use_active_collection=True, object_types={"EMPTY", "MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", bake_space_transform=True,
        mesh_smooth_type="FACE", use_tspace=False, use_custom_props=False,
        add_leaf_bones=False, bake_anim=False, path_mode="STRIP",
    )
    layout = write_layout(meat_part, info)

    os.makedirs(os.path.dirname(PREVIEW_PATH), exist_ok=True)
    render_preview(PREVIEW_PATH)
    img.filepath = PNG_PATH
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH, relative_remap=True, compress=True)

    zs = [v.co.z for v in meat.data.vertices]
    rs = [math.hypot(v.co.x, v.co.y) for v in meat.data.vertices]
    per_mat = [sum(1 for p in meat.data.polygons if p.material_index == i) for i in range(3)]
    print(f"BRASA_KEBABMEAT_BLENDER_OK meatTris={len(meat.data.polygons)} meatVerts={len(zs)} "
          f"darkRedRoast={per_mat} skewerTris={len(skewer.data.polygons)} collisionTris={len(collision.data.polygons)} "
          f"meatZ={min(zs):.3f}-{max(zs):.3f} maxRadius={max(rs):.3f} rodTop={ROD_TOP} "
          f"grid={layout['rings']}x{layout['sectors']} objects={[o.name for o in export_col.objects]}")


main()
