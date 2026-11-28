# Draws the angler's animations with the research catalogue's renderer: keys UeExport decoded (`anims`) or
# make_fishing.py's `authored` folder, on the clay figure with a rod on Weapon_Socket (the fish for A_Fishing_Show).
# Writes a contact sheet a sequence and view, OUT_DIR/<name>_<view>.png, frames left to right and top to bottom.
# usage: blender -b --factory-startup -P preview_fishing.py -- CATALOG_TOOLS UE_DIR ROD_FBX FISH_GLB OUT_DIR
#            [--figure FIGURE_DIR] [--only NAME,NAME] [--views behind,front,side] [--frames 8] [--from 0] [--to END]
#            [--size 512] [--samples 12]
#   --views        of behind, front, side (the figure's right), left, reel_front, reel_left (close on the reel)
#   --from, --to   seconds of the sequence the frames are spread over
#   CATALOG_TOOLS  the research repo's tools/catalog
#   UE_DIR         `UeExport anims` output, or make_fishing.py's `authored` folder
#   FIGURE_DIR     where `UeExport anims` wrote the figure, when UE_DIR has none
#   ROD_FBX        a rod export_rods.py made, its colour texture beside it
#   FISH_GLB       the game's SM_Fish as glTF
import csv
import math
import os
import sys

import bpy
import numpy
from mathutils import Matrix, Vector

ARGS = sys.argv[sys.argv.index("--") + 1:]
NAMED = {"frames": "8", "size": "512", "samples": "12", "views": "behind,front,side", "only": ""}
PLACED = []
while ARGS:
    value = ARGS.pop(0)
    if value.startswith("--"):
        NAMED[value[2:]] = ARGS.pop(0)
    else:
        PLACED.append(value)
CATALOG_TOOLS, UE_DIR, ROD_FBX, FISH_GLB, OUT = PLACED
UE_DIR, OUT = os.path.abspath(UE_DIR), os.path.abspath(OUT)
FIGURE = os.path.abspath(NAMED.get("figure", UE_DIR))
FRAMES, SIZE, SAMPLES = int(NAMED["frames"]), int(NAMED["size"]), int(NAMED["samples"])
ONLY = [name for name in NAMED["only"].split(",") if name]
os.makedirs(os.path.join(OUT, "frames"), exist_ok=True)

sys.path.insert(0, os.path.abspath(CATALOG_TOOLS))
import render_animations as catalog
import render_props as props

FOLDER = "/Game/CyrodiilRP/Fishing/"
# Where the client hangs the rod and the catch (AnglerLooks): bone, offset in cm, pitch, yaw and roll in degrees.
ROD_SOCKET = {"bone": "Weapon_Anchor", "offset": [0.0, -10.0, 0.0], "rotation": [180.0, 0.0, 0.0]}
FISH_SOCKET = {"bone": "Weapon_Anchor", "offset": [0.0, 0.0, 0.0], "rotation": [0.0, 0.0, 0.0]}
SHOWS_FISH = ("A_Fishing_Show",)
# The game's fish is 65.6 cm long: a catch of 45 cm.
FISH_SCALE = 45.0 / 65.6
# Each view: the camera's place, what it looks at (Blender metres, +X the figure's left, -Y its front) and the lens.
VIEWS = {"behind": ((-1.0, 3.1, 2.1), (-0.3, -0.6, 1.25), 40), "front": ((0.5, -3.3, 1.5), (0.0, 0.0, 1.25), 45),
         "side": ((-3.4, -0.35, 1.4), (0.0, -0.35, 1.25), 45), "left": ((3.4, -0.35, 1.4), (0.0, -0.35, 1.25), 45)}
# Close views look at the reel's axle, on the rod's mesh in metres, from this far off it in the figure's space.
REEL = (0.0, -0.24, -0.07)
CLOSE = {"reel_front": (0.12, -0.6, 0.2), "reel_left": (0.6, -0.12, 0.2)}


def rod_look():
    made = bpy.data.materials.new("Rod")
    made.use_nodes = True
    bsdf = made.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Roughness"].default_value = 0.5
    grade = os.path.basename(ROD_FBX).split("_")[2].split(".")[0]
    texture = os.path.join(os.path.dirname(ROD_FBX), f"T_FishingRod_{grade}_BaseColor.png")
    if os.path.exists(texture):
        image = made.node_tree.nodes.new("ShaderNodeTexImage")
        image.image = bpy.data.images.load(texture)
        made.node_tree.links.new(image.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = (0.3, 0.2, 0.12, 1.0)
    return made


def read_rod():
    bpy.ops.import_scene.fbx(filepath=ROD_FBX)
    rod = next(obj for obj in bpy.context.selected_objects if obj.type == "MESH")
    rod.data.transform(rod.matrix_world)
    rod.matrix_world = Matrix.Identity(4)
    rod.data.materials.clear()
    rod.data.materials.append(rod_look())
    return rod


def read_fish():
    _, meshes = catalog.import_gltf(FISH_GLB)
    fish = meshes[0]
    fish.data.transform(fish.matrix_world @ Matrix.Scale(FISH_SCALE, 4))
    fish.matrix_world = Matrix.Identity(4)
    catalog.paint([fish], catalog.material("Fish", (0.32, 0.4, 0.42), 0.35))
    return fish


def look_from(camera, at, target, lens):
    camera.data.lens = lens
    camera.location = Vector(at)
    camera.rotation_mode = "QUATERNION"
    camera.rotation_quaternion = (Vector(target) - camera.location).to_track_quat("-Z", "Y")
    camera.data.clip_start, camera.data.clip_end = 0.05, 60.0


def sheet(paths, target):
    columns = min(4, len(paths))
    rows = math.ceil(len(paths) / columns)
    whole = numpy.zeros((rows * SIZE, columns * SIZE, 4), dtype=numpy.float32)
    whole[..., 3] = 1.0
    for place, path in enumerate(paths):
        image = bpy.data.images.load(path, check_existing=False)
        pixels = numpy.empty(SIZE * SIZE * 4, dtype=numpy.float32)
        image.pixels.foreach_get(pixels)
        bpy.data.images.remove(image)
        row, column = divmod(place, columns)
        top = (rows - 1 - row) * SIZE
        whole[top:top + SIZE, column * SIZE:(column + 1) * SIZE] = pixels.reshape(SIZE, SIZE, 4)
    made = bpy.data.images.new("sheet", columns * SIZE, rows * SIZE, alpha=False)
    made.pixels.foreach_set(whole.ravel())
    made.filepath_raw = target
    made.file_format = "PNG"
    made.save()
    bpy.data.images.remove(made)


with open(os.path.join(UE_DIR, "sequences.tsv"), encoding="utf-8") as listing:
    found = {row["sequence"].split(".")[-1]: row for row in csv.DictReader(listing, delimiter="\t") if row["sequence"].startswith(FOLDER) and not row["error"]}
names = [name for name in found if not ONLY or name in ONLY]
if not names:
    raise SystemExit(f"No sequence of {FOLDER} in {UE_DIR}/sequences.tsv" + (f" among {ONLY}" if ONLY else ""))

scene, camera, floor, device = props.setup(SIZE, SAMPLES)
scene.render.film_transparent = False
scene.render.image_settings.color_mode = "RGB"
scene.render.fps = catalog.FPS
floor.scale = (60, 60, 1)
floor.is_shadow_catcher = False
floor.data.materials.append(catalog.material("Floor", (0.33, 0.35, 0.38), 0.9))
scene.objects["Sun"].rotation_euler = (math.radians(40), 0, math.radians(-25))
with open(os.path.join(FIGURE, "mesh.tsv"), encoding="utf-8") as listing:
    mesh_row = next(csv.DictReader(listing, delimiter="\t"))
armature, figure = catalog.import_gltf(os.path.join(FIGURE, mesh_row["gltf"]))
catalog.paint(figure, catalog.material("Clay", catalog.CLAY, 0.6))
rig = catalog.Rig(FIGURE, armature)
# The rig reads the keys from UE_DIR.
rig.ue_dir = UE_DIR
rod, fish = read_rod(), read_fish()

for name in names:
    row = found[name]
    length, keys = float(row["length"]), int(row["keys"])
    catalog.clear_animation([armature, rod, fish])
    segment = {"anim": row["anim"], "keys": keys, "length": length, "bones": row["bones"].split(","), "start": 0.0, "animStart": 0.0,
               "animEnd": length, "rate": 1.0, "loops": 1}
    # The sequence's own keys, one a frame.
    count = int(round(length * catalog.FPS)) + 1
    world = rig.world(rig.timeline([segment], count))
    rig.keyframe(rig.pose_matrices(world))
    held, socket = (fish, FISH_SOCKET) if name in SHOWS_FISH else (rod, ROD_SOCKET)
    rod.hide_render, fish.hide_render = held is not rod, held is not fish
    catalog.animate_object(held, catalog.socket_matrices(world, rig, socket))
    scene.frame_start, scene.frame_end = 0, count - 1
    first = int(round(float(NAMED.get("from", 0)) * catalog.FPS))
    last = min(count - 1, int(round(float(NAMED.get("to", length)) * catalog.FPS)))
    shown = [int(round(first + i * (last - first) / (FRAMES - 1))) for i in range(FRAMES)]
    print(f"{name}: {keys} keys, {length} s, frames {shown} on {device}")
    for view in NAMED["views"].split(","):
        paths = []
        for frame in shown:
            scene.frame_set(frame)
            if view in CLOSE:
                reel = rod.matrix_world @ Vector(REEL)
                look_from(camera, reel + Vector(CLOSE[view]), reel, 50)
            else:
                look_from(camera, *VIEWS[view])
            path = os.path.join(OUT, "frames", f"{name}_{view}_{frame:04d}.png")
            scene.render.filepath = path
            bpy.ops.render.render(write_still=True)
            paths.append(path)
        sheet(paths, os.path.join(OUT, f"{name}_{view}.png"))
