"""Low-poly gastronorm ingredient containers (cubetes) for BRASA Kebab VR, modelled in Blender.

Run (from the project folder):
    blender --background --factory-startup --python Tools/Blender/build_ingredient_containers.py

Outputs (all inside the project):
    Assets/Models/Environment/IngredientContainers/IngredientContainers.blend          editable Blender source
    Assets/Models/Environment/IngredientContainers/IngredientContainer_Small.fbx       GN 1/9  (108 x 176 x 100 mm)
    Assets/Models/Environment/IngredientContainers/IngredientContainer_Medium.fbx      GN 1/3  (176 x 325 x 100 mm)
    Assets/Models/Environment/IngredientContainers/IngredientContainer_Large.fbx       GN 1/2  (265 x 325 x 100 mm)
    Assets/Models/Environment/IngredientContainers/IngredientContainers_Layout.json    dimensions + interior reference points
    Assets/Models/Environment/IngredientContainers/Textures/ContainerSteelPalette.png  32 px flat-colour palette
    Documentation/Previews/11_Cubetes.png                                               Blender preview sheet

One design, three sizes: open-top rectangular pan with tapered walls, a hollow interior, chamfered corners
and a thick bevelled rim (the flange protrudes outwards like a real gastronorm pan). No lid, no label and no
ingredients inside. Every size is a single closed mesh (outer skin + rim + inner skin), one material.

Units are metres. Pivot at the centre of the base (z = 0 in Blender, y = 0 in Unity). The long side runs
along Blender Y, which is Unity Z after export. The pans are symmetric, so the axis flips do not matter.
Then run BRASA/11 in Unity to build the material, the prefabs and the counter station.

Blender scene layout:
    Containers_Export     IngredientContainer_Small / _Medium / _Large (each exported to its own FBX)
    Reference points      children of every container (not exported; the same points are in the JSON):
        <name>_IngredientAnchor   centre of the inner floor: ingredients will be placed from here
        <name>_FillTop            top of a normal ingredient fill (25 mm under the rim)
        <name>_GrabZone           cube empty = interior volume, future VR pick-up trigger
"""
import json
import math
import os
import tempfile

import bmesh
import bpy
import numpy as np
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "Models", "Environment", "IngredientContainers")
BLEND_PATH = os.path.join(OUT_DIR, "IngredientContainers.blend")
LAYOUT_PATH = os.path.join(OUT_DIR, "IngredientContainers_Layout.json")
PNG_PATH = os.path.join(OUT_DIR, "Textures", "ContainerSteelPalette.png")
PREVIEW_PATH = os.path.join(ROOT, "Documentation", "Previews", "11_Cubetes.png")
MATERIAL_NAME = "Container_SteelMatte"

# Gastronorm footprints (outer rim), metres: width (X) x length (Y in Blender / Z in Unity).
SIZES = [
    ("Small", "GN 1/9", 0.108, 0.176),
    ("Medium", "GN 1/3", 0.176, 0.325),
    ("Large", "GN 1/2", 0.265, 0.325),
]

# Shared design parameters (the same pan, only the footprint changes).
HEIGHT = 0.100        # base to top of the rim
FLANGE = 0.010        # rim lip protruding outwards from the top of the outer wall
LIP_H = 0.011         # thickness of the rim lip
WALL = 0.005          # wall thickness (thicker than real steel: reads well in VR and stays low-poly)
BEVEL = 0.0035        # bevel on both top edges of the rim
TAPER = 0.007         # the base is this much smaller than the top of the wall, per side (stackable draft)
BOTTOM_BEVEL = 0.004  # outer bottom edge
FLOOR = 0.006         # height of the inner floor above the base
FLOOR_FILLET = 0.004  # chamfer between the inner walls and the inner floor
CORNER = 0.016        # corner chamfer leg at the rim (octagonal corners)
CORNER_IN = 0.013     # corner chamfer leg of the walls and floor
FILL_BELOW_RIM = 0.025

# Palette texture: 4 x 4 cells of 8 px. Every face samples the centre of one cell (flat colour per facet).
TEX, CELL = 32, 8
PALETTE = [
    "#4E4C4A",  # 0  base underside
    "#5F5C59",  # 1  base bevel
    "#7C7874",  # 2  outer wall
    "#86827E",  # 3  outer wall, corner facets
    "#5A5754",  # 4  lip underside
    "#8E8A86",  # 5  lip outer face
    "#A29E99",  # 6  rim top
    "#B2AEA9",  # 7  rim bevels (catch the light)
    "#6D6A66",  # 8  inner wall
    "#75716D",  # 9  inner wall, corner facets
    "#625F5B",  # 10 inner fillet
    "#67645F",  # 11 inner floor
    "#7C7874", "#7C7874", "#7C7874", "#7C7874",  # 12..15 spare
]


def wall_offset(z):
    """Offset of the outer wall at height z (negative = inwards from the rim's outer edge)."""
    z0, z1 = BOTTOM_BEVEL, HEIGHT - LIP_H
    return -FLANGE - TAPER * (z1 - z) / (z1 - z0)


def profile():
    """Cross-section swept around the chamfered rectangle: (offset, z, corner leg, cell straight, cell corner).
    The cells colour the band between this loop and the next one."""
    inner_top = HEIGHT - BEVEL
    inner_bottom = FLOOR + FLOOR_FILLET
    slope = TAPER / ((HEIGHT - LIP_H) - BOTTOM_BEVEL)
    inner = -FLANGE - WALL
    return [
        (wall_offset(BOTTOM_BEVEL) + BOTTOM_BEVEL, 0.0, CORNER_IN, 1, 1),          # 0 base edge
        (wall_offset(BOTTOM_BEVEL), BOTTOM_BEVEL, CORNER_IN, 2, 3),                 # 1 outer wall
        (wall_offset(HEIGHT - LIP_H), HEIGHT - LIP_H, CORNER_IN, 4, 4),            # 2 under the lip
        (-0.0022, HEIGHT - LIP_H, CORNER, 4, 4),                                    # 3 small bevel
        (0.0, HEIGHT - LIP_H + 0.0022, CORNER, 5, 5),                               # 4 lip outer face
        (0.0, HEIGHT - BEVEL, CORNER, 7, 7),                                        # 5 outer bevel
        (-BEVEL, HEIGHT, CORNER, 6, 6),                                             # 6 rim top
        (inner + BEVEL, HEIGHT, CORNER_IN, 7, 7),                                   # 7 inner bevel
        (inner, inner_top, CORNER_IN, 8, 9),                                        # 8 inner wall
        (inner - slope * (inner_top - inner_bottom), inner_bottom, CORNER_IN, 10, 10),  # 9 fillet
        (inner - slope * (inner_top - inner_bottom) - FLOOR_FILLET, FLOOR, CORNER_IN, 11, 11),  # 10 floor
    ]


def loop_points(hx, hy, leg, z):
    """Chamfered rectangle, 8 points counter-clockwise seen from above."""
    pts = [(hx, -(hy - leg)), (hx, hy - leg), (hx - leg, hy), (-(hx - leg), hy),
           (-hx, hy - leg), (-hx, -(hy - leg)), (-(hx - leg), -hy), (hx - leg, -hy)]
    return [Vector((x, y, z)) for x, y in pts]


def cell_uv(cell):
    return ((cell % 4 + 0.5) * CELL / TEX, (cell // 4 + 0.5) * CELL / TEX)


def build_container(name, width, length, material, collection):
    hx, hy = width / 2, length / 2
    prof = profile()
    bm = bmesh.new()
    loops = [[bm.verts.new(p) for p in loop_points(hx + d, hy + d, leg, z)] for d, z, leg, _, _ in prof]
    face_cells = []
    for j in range(len(loops) - 1):
        a, b = loops[j], loops[j + 1]
        straight, corner = prof[j][3], prof[j][4]
        for i in range(8):
            k = (i + 1) % 8
            f = bm.faces.new((a[i], a[k], b[k], b[i]))
            face_cells.append((f, corner if i % 2 == 1 else straight))  # odd edges are the chamfers
    bottom = bm.faces.new(list(reversed(loops[0])))
    face_cells.append((bottom, 0))
    floor = bm.faces.new(loops[-1])
    face_cells.append((floor, prof[-1][3]))
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)  # closed manifold: outward normals everywhere
    assert bottom.normal.z < -0.99 and floor.normal.z > 0.99, "unexpected cap orientation"

    uv = bm.loops.layers.uv.new("UVMap")
    for f, cell in face_cells:
        f.smooth = False  # faceted low-poly shading
        for lp in f.loops:
            lp[uv].uv = cell_uv(cell)

    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    vol = bm.calc_volume(signed=True)
    bm.free()
    assert vol > 0, "inverted normals"
    mesh.materials.append(material)
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    return obj


def interior(width, length):
    """Interior dimensions in Unity terms (x = width, z = length), measured at the rim and at the floor."""
    prof = profile()
    inner_top_d = -FLANGE - WALL
    inner_floor_d = prof[-1][0]
    return {
        "innerTop": {"x": round(width + 2 * inner_top_d, 5), "y": HEIGHT, "z": round(length + 2 * inner_top_d, 5)},
        "innerFloor": {"x": round(width + 2 * inner_floor_d, 5), "y": FLOOR, "z": round(length + 2 * inner_floor_d, 5)},
    }


def add_reference_points(obj, width, length, collection):
    inside = interior(width, length)
    points = {
        "IngredientAnchor": ((0, 0, FLOOR), "PLAIN_AXES", (0.02, 0.02, 0.02)),
        "FillTop": ((0, 0, HEIGHT - FILL_BELOW_RIM), "ARROWS", (0.03, 0.03, 0.03)),
        "GrabZone": ((0, 0, (FLOOR + HEIGHT) / 2), "CUBE",
                     (inside["innerTop"]["x"] / 2, inside["innerTop"]["z"] / 2, (HEIGHT - FLOOR) / 2)),
    }
    for key, (loc, kind, scale) in points.items():
        e = bpy.data.objects.new(f"{obj.name}_{key}", None)
        e.empty_display_type = kind
        e.empty_display_size = 1.0
        e.location, e.scale = loc, scale
        e.parent = obj
        collection.objects.link(e)


# ---------------------------------------------------------------- texture and material


def hex_color(h):
    return np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])


def build_texture():
    px = np.ones((TEX, TEX, 4))
    for y in range(TEX):  # Blender rows start at the bottom, like UV v = 0
        for x in range(TEX):
            px[y, x, :3] = hex_color(PALETTE[(y // CELL) * 4 + x // CELL])
    os.makedirs(os.path.dirname(PNG_PATH), exist_ok=True)
    img = bpy.data.images.new("ContainerSteelPalette", TEX, TEX, alpha=False)
    img.pixels = px.ravel().tolist()
    img.filepath_raw = PNG_PATH
    img.file_format = "PNG"
    img.save()
    return img


def build_material(img):
    """Matte stainless steel: palette texture sampled with Closest, low gloss."""
    mat = bpy.data.materials.new(MATERIAL_NAME)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    bsdf = nodes.get("Principled BSDF")
    tex = nodes.new("ShaderNodeTexImage")
    tex.image, tex.interpolation = img, "Closest"
    tex.location = (-320, 260)
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Metallic"].default_value = 0.4
    bsdf.inputs["Roughness"].default_value = 0.65
    mat.diffuse_color = (*hex_color(PALETTE[2]), 1)  # viewport solid colour
    return mat


# ---------------------------------------------------------------- preview


def render_preview(objects, target):
    """Sheet of four views: the three sizes in a row (3/4), top, side, and a close look inside the medium pan."""
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x = scene.render.resolution_y = 512
    scene.render.resolution_percentage = 100
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.show_cavity = False
    scene.view_settings.view_transform = "Standard"
    scene.world = bpy.data.worlds.new("Preview")
    scene.world.color = (0.034, 0.031, 0.027)
    cam = bpy.data.objects.new("PreviewCamera", bpy.data.cameras.new("PreviewCamera"))
    cam.data.angle = math.radians(25)
    cam.data.clip_start = 0.01
    scene.collection.objects.link(cam)
    scene.camera = cam
    row_center = Vector((0, 0, 0.05))
    medium = objects["Medium"].location + Vector((0, 0, 0.04))
    shots = []
    for center, dist, elev, az in [(row_center, 1.25, 30, 35), (row_center, 1.35, 89, 0),
                                   (row_center, 1.35, 4, 0), (medium, 1.05, 55, 25)]:
        e, a = math.radians(elev), math.radians(az)
        cam.location = center + dist * Vector((math.cos(e) * math.sin(a), -math.cos(e) * math.cos(a), math.sin(e)))
        cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
        path = os.path.join(tempfile.gettempdir(), f"containers_view_{len(shots)}.png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(path)
        shots.append(np.array(img.pixels[:]).reshape(img.size[1], img.size[0], 4))
        bpy.data.images.remove(img)
        os.remove(path)
    sheet = np.concatenate(shots, axis=1)
    out = bpy.data.images.new("ContainersPreview", sheet.shape[1], sheet.shape[0], alpha=False)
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


def export_fbx(obj, path):
    """Exports one container on its own, at the origin (it is spread out along X in the .blend for viewing)."""
    saved = obj.location.copy()
    obj.location = (0, 0, 0)
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", bake_space_transform=True,
        mesh_smooth_type="FACE", use_tspace=False, use_custom_props=False,
        add_leaf_bones=False, bake_anim=False, path_mode="STRIP",
    )
    obj.location = saved
    bpy.context.view_layer.update()


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0  # no .blend1 inside Assets/
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0

    export_col = bpy.data.collections.new("Containers_Export")
    refs_col = bpy.data.collections.new("Reference points")
    scene.collection.children.link(export_col)
    scene.collection.children.link(refs_col)

    img = build_texture()
    material = build_material(img)

    os.makedirs(OUT_DIR, exist_ok=True)
    layout = {
        "version": 1,
        "space": "Unity local space of each container prefab root. Pivot = centre of the base, +Y up, "
                 "width along X, length along Z. Metres.",
        "material": MATERIAL_NAME,
        "height": HEIGHT, "rimWidth": FLANGE + WALL, "flange": FLANGE, "wall": WALL,
        "floorY": FLOOR, "fillTopY": HEIGHT - FILL_BELOW_RIM,
        "sizes": [],
    }
    objects, x = {}, 0.0
    for key, gn, width, length in SIZES:
        name = f"IngredientContainer_{key}"
        obj = build_container(name, width, length, material, export_col)
        add_reference_points(obj, width, length, refs_col)
        export_fbx(obj, os.path.join(OUT_DIR, name + ".fbx"))
        x += width / 2
        obj.location = (x, 0, 0)  # side by side in the .blend
        x += width / 2 + 0.06
        objects[key] = obj
        co = [v.co for v in obj.data.vertices]
        entry = {
            "name": key, "gastronorm": gn, "width": width, "length": length,
            "tris": sum(len(p.vertices) - 2 for p in obj.data.polygons), "verts": len(co),
            "anchor": {"x": 0, "y": FLOOR, "z": 0},
            "fillTop": {"x": 0, "y": HEIGHT - FILL_BELOW_RIM, "z": 0},
        }
        entry.update(interior(width, length))
        layout["sizes"].append(entry)
        xs, ys, zs = [c.x for c in co], [c.y for c in co], [c.z for c in co]
        print(f"BRASA_CONTAINER {key}: tris={entry['tris']} verts={len(co)} "
              f"size={max(xs) - min(xs):.4f}x{max(ys) - min(ys):.4f}x{max(zs) - min(zs):.4f} minZ={min(zs):.4f} "
              f"innerTop={entry['innerTop']['x']}x{entry['innerTop']['z']} innerFloor={entry['innerFloor']['x']}x{entry['innerFloor']['z']}")
    # Centre the row on the origin for viewing.
    shift = -(x - 0.06) / 2
    for o in objects.values():
        o.location.x += shift
    bpy.context.view_layer.update()

    with open(LAYOUT_PATH, "w", encoding="utf-8") as fh:
        json.dump(layout, fh, indent=1)

    os.makedirs(os.path.dirname(PREVIEW_PATH), exist_ok=True)
    refs_col.hide_render = True
    render_preview(objects, PREVIEW_PATH)
    img.filepath = PNG_PATH
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH, relative_remap=True, compress=True)
    print("BRASA_CONTAINERS_BLENDER_OK " + " ".join(f"{s['name']}={s['tris']}tris" for s in layout["sizes"]))


main()
