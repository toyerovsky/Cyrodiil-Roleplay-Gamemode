# Holds the cooked animations to the game's own without the game: each sequence against a game sequence, the keys
# written and the poses it joins, from what UeExport read of a folder with the game's containers and the mode's.
# usage: python -I check_fishing.py MADE_DIR JSON_DIR DECODED_DIR     (needs numpy)
#   MADE_DIR     make_fishing.py's output
#   JSON_DIR     UeExport `json` for OblivionRemastered/Content/CyrodiilRP/, Engine/Content/Animation/, the
#                game's SKEL_HumanoidSkeleton and the package of fishing.json's sources.tracks
#   DECODED_DIR  UeExport `anims` for every sequence of the mode and fishing.json's sources.body
# A pass does not show that the game plays them: only the game does.
import csv
import json
import math
import pathlib
import sys

import numpy

MADE_DIR, JSON_DIR, DECODED_DIR = (pathlib.Path(path) for path in sys.argv[1:4])
LISTED = json.loads((MADE_DIR / "fishing.json").read_text())
FOLDER = LISTED["folder"]
ENGINE_SETTINGS = "/Engine/Animation/"
SETTINGS = ("DefaultAnimBoneCompressionSettings", "DefaultAnimCurveCompressionSettings", "DefaultVariableFrameStrippingSettings")
# What compression may cost: degrees, cm and scale a decoded key may be off, and cm a hand may be off.
NEAR_DEGREES, NEAR_CM, NEAR_SCALE, NEAR_HAND_CM = 1.0, 0.1, 0.01, 0.3
# How far two cooked keys that should be one pose may differ, in the character's space.
JOIN_CM = 0.3
# The stock cook drops the small constant twist of a helper bone that moves no bone under it: allowed in the legs only.
DROPPED_UNDER = ("thigh_l", "thigh_r")
DROPPED_DEGREES = 7.0
failed = False


def report(name, notes, text):
    global failed
    failed |= bool(notes)
    print(name, "OK" if not notes else "FAILED " + str(notes), "|", text)


def content(game_path):
    root, rest = game_path.lstrip("/").split("/", 1)
    return ("OblivionRemastered/Content/" if root == "Game" else f"{root}/Content/") + rest


def exports(game_path):
    path = JSON_DIR / (content(game_path) + ".json")
    if not path.exists():
        raise SystemExit(f"No {path}: UeExport json must cover {game_path}")
    return json.loads(path.read_text())


# Every path to a leaf with the leaf's type: two assets of one structure give the same set.
def shape(value, path=""):
    if isinstance(value, dict):
        out = set()
        for key, item in value.items():
            out |= shape(item, f"{path}/{key}")
        return out or {path + "{}"}
    if isinstance(value, list):
        out = set()
        for index, item in enumerate(value):
            out |= shape(item, f"{path}[{index}]")
        return out or {path + "[]"}
    return {f"{path}:{type(value).__name__ if value is not None else 'null'}"}


def object_paths(value):
    if isinstance(value, dict):
        for key, item in value.items():
            if key == "ObjectPath":
                yield item
            else:
                yield from object_paths(item)
    elif isinstance(value, list):
        for item in value:
            yield from object_paths(item)


# --- the assets as the game's reader sees them -----------------------------------------------------------------------

def check_assets():
    game = exports(LISTED["sources"]["tracks"].split(".")[0])[0]
    skeleton = next(export for export in exports(LISTED["skeleton"]["path"]) if export["Type"] == "Skeleton")
    bones = [bone["Name"] for bone in skeleton["ReferenceSkeleton"]["FinalRefBoneInfo"]]
    virtual = [bone["VirtualBoneName"] for bone in skeleton["Properties"].get("VirtualBones", [])]
    notes = []
    if skeleton["Guid"].replace("-", "") != LISTED["skeleton"]["guid"] or [[b["Name"], b["ParentIndex"]] for b in skeleton["ReferenceSkeleton"]["FinalRefBoneInfo"]] != LISTED["skeleton"]["bones"]:
        notes.append("the game's skeleton is not the one make_fishing.py read")
    packages = sorted(str(path.relative_to(JSON_DIR)).replace("\\", "/") for path in (JSON_DIR / "OblivionRemastered/Content/CyrodiilRP").rglob("*.json"))
    wanted = sorted(content(f"{FOLDER}/{name}") + ".json" for name in LISTED["animations"])
    if packages != wanted:
        notes.append(f"the container's packages are {packages}")
    report("FILES", notes, f"{len(packages)} packages under /Game/CyrodiilRP, the {len(wanted)} animations of fishing.json")
    codecs = [export["Name"] for export in exports(ENGINE_SETTINGS + SETTINGS[0]) if export["Type"].startswith("AnimCompress")]
    keyed = sorted(bones.index(bone) for bone in LISTED["tracks"])
    baked = list(range(len(bones), len(bones) + len(virtual)))
    for name, listed in LISTED["animations"].items():
        notes = []
        found = exports(f"{FOLDER}/{name}")
        if [export["Type"] for export in found] != ["AnimSequence"]:
            report(name, [f"exports {[export['Type'] for export in found]}"], "")
            continue
        mine = found[0]
        if mine["Name"] != name or mine["Package"] != f"{FOLDER}/{name}" or mine["Flags"] != game["Flags"] or mine["Class"] != game["Class"]:
            notes.append(f"name {mine['Name']} package {mine['Package']} flags {mine['Flags']}")
        different = shape(mine) ^ shape(game)
        if different:
            notes.append("SHAPE DIFFERS from the game's sequence: " + str(sorted(different)))
        # Every property but the length is the game sequence's, so the references resolve to the game's own objects.
        properties = mine["Properties"]
        if list(properties) != list(game["Properties"]):
            notes.append(f"properties {list(properties)}, the game sequence's {list(game['Properties'])}")
        for key, value in game["Properties"].items():
            if key == "SequenceLength":
                if abs(properties.get(key, 0.0) - listed["length"]) > 1e-4:
                    notes.append(f"{key} is {properties.get(key)}")
            elif properties.get(key) != value:
                notes.append(f"{key} is {properties.get(key)}")
        if mine["SkeletonGuid"] != skeleton["Guid"]:
            notes.append(f"skeleton guid {mine['SkeletonGuid']}, the game skeleton's {skeleton['Guid']}")
        for key in ("BoneCompressionSettings", "CurveCompressionSettings", "VariableFrameStrippingSettings"):
            path = properties[key]["ObjectPath"].rsplit(".", 1)[0]
            if not path.startswith(ENGINE_SETTINGS) or not (JSON_DIR / (content(path) + ".json")).exists():
                notes.append(f"{key} names {path}, which the game's containers do not hold")
        # UeExport writes this only when the codec the sequence names is in the game's settings asset.
        data = mine.get("CompressedDataStructure")
        if not data:
            notes.append("the bone codec the sequence names is not in the game's settings asset")
        elif data["CompressedNumberOfFrames"] != listed["keys"]:
            notes.append(f"{data['CompressedNumberOfFrames']} keys cooked for {listed['keys']} written")
        table = mine["CompressedTrackToSkeletonMapTable"]
        if sorted(table) != keyed + baked or len(set(table)) != len(table) or sorted(table) != sorted(game["CompressedTrackToSkeletonMapTable"]):
            notes.append("the tracks are not the bones keyed and the virtual bones, as the game's sequence has them")
        foreign = sorted({path.rsplit(".", 1)[0] for path in object_paths(found)} - {LISTED["skeleton"]["path"]} - {ENGINE_SETTINGS + setting for setting in SETTINGS})
        if foreign:
            notes.append("refers to " + str(foreign))
        report(name, notes, f"{len(properties)} properties as the game's sequence, {listed['length']} s, skeleton guid {mine['SkeletonGuid']}, "
               f"{len(table)} tracks ({len(keyed)} bones, {len(baked)} virtual), {data and data['KeyEncodingFormat']} of {data and data['CompressedNumberOfFrames']} keys, "
               f"one of the game's {len(codecs)} codecs")
    return skeleton


# --- the keys as the game's reader decodes them ----------------------------------------------------------------------

def quat_matrix(q):
    x, y, z, w = q[..., 0], q[..., 1], q[..., 2], q[..., 3]
    m = numpy.empty(q.shape[:-1] + (3, 3))
    m[..., 0, 0] = 1 - 2 * (y * y + z * z)
    m[..., 0, 1] = 2 * (x * y - z * w)
    m[..., 0, 2] = 2 * (x * z + y * w)
    m[..., 1, 0] = 2 * (x * y + z * w)
    m[..., 1, 1] = 1 - 2 * (x * x + z * z)
    m[..., 1, 2] = 2 * (y * z - x * w)
    m[..., 2, 0] = 2 * (x * z - y * w)
    m[..., 2, 1] = 2 * (y * z + x * w)
    m[..., 2, 2] = 1 - 2 * (x * x + y * y)
    return m


def decoded(sequence):
    with open(DECODED_DIR / "sequences.tsv", encoding="utf-8") as listing:
        rows = [row for row in csv.DictReader(listing, delimiter="\t") if row["sequence"] == sequence]
    if not rows or rows[-1]["error"]:
        raise SystemExit(f"{sequence} is not decoded in {DECODED_DIR}: {rows[-1]['error'] if rows else 'no row'}")
    row = rows[-1]
    bones = row["bones"].split(",")
    data = numpy.fromfile(DECODED_DIR / row["anim"], dtype="<f4").reshape(int(row["keys"]), len(bones), 10).astype(numpy.float64)
    # The reader leaves some quaternions 0.17% short of unit length.
    data[..., :4] /= numpy.linalg.norm(data[..., :4], axis=-1, keepdims=True)
    return bones, data, row


def apart(found, wanted):
    # Degrees between rotations, centimetres between translations, the largest difference in scale: per key and bone.
    dot = numpy.abs(numpy.sum(found[..., :4] * wanted[..., :4], axis=-1))
    return (numpy.degrees(2 * numpy.arccos(numpy.clip(dot, 0.0, 1.0))), numpy.linalg.norm(found[..., 4:7] - wanted[..., 4:7], axis=-1),
            numpy.abs(found[..., 7:] - wanted[..., 7:]).max(axis=-1))


def check_keys(skeleton):
    names = [bone["Name"] for bone in skeleton["ReferenceSkeleton"]["FinalRefBoneInfo"]]
    parents = [bone["ParentIndex"] for bone in skeleton["ReferenceSkeleton"]["FinalRefBoneInfo"]]
    rest = numpy.array([[pose["Rotation"][k] for k in "XYZW"] + [pose["Translation"][k] for k in "XYZ"] + [pose["Scale3D"][k] for k in "XYZ"]
                        for pose in skeleton["ReferenceSkeleton"]["FinalRefBonePose"]])
    index = {name: i for i, name in enumerate(names)}
    tracks = LISTED["tracks"]
    legs = set()
    for top in DROPPED_UNDER:
        todo = [index[top]]
        while todo:
            bone = todo.pop()
            legs.add(names[bone])
            todo += [child for child, parent in enumerate(parents) if parent == bone]
    lower = [i for i, bone in enumerate(tracks) if bone in legs or bone in ("root", "pelvis")]

    def posed(keys):
        # (keys, tracks, 10) to every bone's transform in the character's space.
        local = numpy.repeat(rest[None], len(keys), axis=0)
        local[:, [index[bone] for bone in tracks]] = keys
        m = numpy.zeros(local.shape[:-1] + (4, 4))
        m[..., :3, :3] = quat_matrix(local[..., :4]) * local[..., None, 7:]
        m[..., :3, 3] = local[..., 4:7]
        m[..., 3, 3] = 1.0
        out = numpy.empty_like(m)
        for bone, parent in enumerate(parents):
            out[:, bone] = m[:, bone] if parent < 0 else out[:, parent] @ m[:, bone]
        return out

    body_bones, body, _ = decoded(LISTED["sources"]["body"])
    idle = body[0, [body_bones.index(bone) for bone in tracks]]
    cooked, worlds = {}, {}
    for name, listed in LISTED["animations"].items():
        notes = []
        made = json.loads((MADE_DIR / f"{name}.json").read_text())
        written = numpy.array([[r + t + s for r, t, s in zip(track["rotation"], track["translation"], track["scale"])] for track in made["tracks"]]).transpose(1, 0, 2)
        bones, keys, row = decoded(f"{FOLDER}/{name}.{name}")
        if int(row["keys"]) != listed["keys"] or abs(float(row["length"]) - listed["length"]) > 1e-6 or row["skeleton"].split(".")[0] != LISTED["skeleton"]["path"]:
            notes.append(f"{row['keys']} keys over {row['length']} s on {row['skeleton']}")
        if sorted(bones) != sorted(tracks):
            report(name + " KEYS", notes + [f"decoded bones differ from the bones written: {sorted(set(bones) ^ set(tracks))}"], "")
            continue
        keys = keys[:, [bones.index(bone) for bone in tracks]]
        degrees, cm, scale = apart(keys, written)
        # A rotation the cook dropped decodes as none at every key.
        identity = numpy.array([0.0, 0.0, 0.0, 1.0])
        dropped = [i for i in range(len(tracks)) if degrees[:, i].max() > NEAR_DEGREES and numpy.abs(numpy.abs(keys[:, i, :4]) - identity).max() < 1e-6]
        wrongly = [tracks[i] for i in dropped if tracks[i] not in legs or degrees[:, i].max() > DROPPED_DEGREES]
        if wrongly:
            notes.append(f"the cook dropped the rotation of {wrongly}")
        held = [i for i in range(len(tracks)) if i not in dropped]
        worst = numpy.unravel_index(numpy.argmax(degrees[:, held]), degrees[:, held].shape)
        if degrees[:, held].max() > NEAR_DEGREES or cm.max() > NEAR_CM or scale.max() > NEAR_SCALE:
            notes.append("the decoded keys are not the keys written")
        world, meant = posed(keys), posed(written)
        ends = [index[bone] for bone in ("hand_l", "hand_r", "head", "Weapon_Anchor")]
        hands = numpy.linalg.norm(world[:, ends, :3, 3] - meant[:, ends, :3, 3], axis=-1).max()
        if hands > NEAR_HAND_CM:
            notes.append(f"a hand, the head or the socket is {hands:.2f} cm off where it was written")
        # The legs and the pelvis are the standing idle's first key in every key.
        still = [i for i in lower if i not in dropped]
        leg_degrees, leg_cm, _ = apart(keys[:, still], numpy.repeat(idle[None, still], len(keys), axis=0))
        if leg_degrees.max() > NEAR_DEGREES or leg_cm.max() > NEAR_CM:
            notes.append("the legs or the pelvis are not the standing idle's")
        report(name + " KEYS", notes, f"{len(keys)} keys of {len(tracks)} bones: against the keys written, rotations within {degrees[:, held].max():.3f} degrees "
               f"({tracks[held[worst[1]]]}), translations within {cm.max():.4f} cm, scales within {scale.max():.5f}, the hands, the head and the socket within "
               f"{hands:.3f} cm in the character's space; legs and pelvis within {leg_degrees.max():.3f} degrees of the idle's first key; "
               f"rotation dropped by the cook: {', '.join(f'{tracks[i]} ({degrees[:, i].max():.1f})' for i in dropped) or 'none'}")
        cooked[name], worlds[name] = keys, world

    # The joins, on the cooked keys: every bone's place at an end against the first key of the pose it joins.
    arm = set()
    todo = [index["clavicle_l"]]
    while todo:
        bone = todo.pop()
        arm.add(bone)
        todo += [child for child, parent in enumerate(parents) if parent == bone]
    for name, listed in LISTED["animations"].items():
        if name not in worlds:
            continue
        notes, texts = [], []
        for end, other in ((0, listed["starts"]), (-1, listed["ends"])):
            if other not in worlds:
                notes.append(f"no {other} to join")
                continue
            gap = numpy.linalg.norm(worlds[name][end, :, :3, 3] - worlds[other][0, :, :3, 3], axis=-1)
            if name == "A_Fishing_Reel":
                # The reel's loop is the fight's pose in everything but the left arm.
                gap[list(arm)] = 0.0
            texts.append(f"its {'first' if end == 0 else 'last'} key within {gap.max():.3f} cm of the first key of {other}")
            if gap.max() > JOIN_CM:
                notes.append(f"its {'first' if end == 0 else 'last'} key is {gap.max():.2f} cm ({names[int(numpy.argmax(gap))]}) off the first key of {other}")
        if listed["loop"]:
            gap = numpy.linalg.norm(worlds[name][-1, :, :3, 3] - worlds[name][0, :, :3, 3], axis=-1).max()
            texts.append(f"the loop closes within {gap:.3f} cm")
            if gap > JOIN_CM:
                notes.append(f"the loop's last key is {gap:.2f} cm off its first")
        report(name + " JOINS", notes, ("a loop" if listed["loop"] else "a one-shot") + ": " + "; ".join(texts))

    # Weapon_Anchor and the right hand's fingers keep one place in the hand through every animation with a rod.
    rod = LISTED["rod"]
    held = [i for i, bone in enumerate(tracks) if bone == rod["socket"] or (bone.endswith("_r") and bone.split("_")[0] in ("index", "middle", "ring", "pinky", "thumb"))]
    with_rod = [name for name in cooked if name not in LISTED.get("without_rod", [])]
    first = cooked[with_rod[0]][0, held]
    grip_degrees, grip_cm = 0.0, 0.0
    for name in with_rod:
        degrees, cm, _ = apart(cooked[name][:, held], numpy.repeat(first[None], len(cooked[name]), axis=0))
        grip_degrees, grip_cm = max(grip_degrees, degrees.max()), max(grip_cm, cm.max())
    report("GRIP", ["the right hand's hold on the rod changes"] if grip_degrees > NEAR_DEGREES or grip_cm > NEAR_CM else [],
           f"the socket and the right hand's {len(held) - 1} finger bones keep their place in the hand through {len(with_rod)} animations "
           f"(within {grip_degrees:.3f} degrees, {grip_cm:.4f} cm)")

    # The rod's mesh on the socket, as the client hangs it.
    hang = numpy.eye(4)
    hang[:3, :3] = numpy.diag([-1.0, 1.0, -1.0])
    hang[:3, 3] = rod["offset"]

    def tip_speed(world):
        tips = (world[:, index[rod["socket"]]] @ hang @ numpy.array([0.0, -170.0, 0.0, 1.0]))[:, :3]
        speed = numpy.linalg.norm(numpy.diff(tips, axis=0), axis=1) * LISTED["rate"]
        return (int(numpy.argmax(speed)) + 0.5) / LISTED["rate"], float(speed.max())

    for name, listed in LISTED["animations"].items():
        events = listed["events"]
        if name not in worlds:
            continue
        if "turns" in events:
            world = worlds[name]
            mesh = world[:, index[rod["socket"]]] @ hang[None]
            grip = world[:, index["hand_l"]] @ numpy.array(rod["grip"] + [1.0])
            on_rod = numpy.einsum("kij,kj->ki", numpy.linalg.inv(mesh), grip)[:, :3]
            radius = numpy.hypot(on_rod[:, 1] - rod["axle"][1], on_rod[:, 2] - rod["axle"][2])
            angle = numpy.unwrap(numpy.arctan2(on_rod[:, 2] - rod["axle"][2], on_rod[:, 1] - rod["axle"][1]))
            turns = (angle[-1] - angle[0]) / (2 * math.pi)
            notes = []
            if abs(radius - rod["radius"]).max() > NEAR_HAND_CM or abs(on_rod[:, 0] - rod["axle"][0]).max() > NEAR_HAND_CM or abs(abs(turns) - events["turns"]) > 0.02:
                notes.append("the hand does not go round the reel's axle as written")
            if (numpy.diff(angle) * numpy.sign(turns) <= 0).any():
                notes.append("the hand turns back on its way round")
            report(name + " REEL", notes, f"the left hand's grip goes round the axle {abs(turns):.3f} times at {radius.min():.2f} to {radius.max():.2f} cm "
                   f"(written {rod['radius']}), {on_rod[:, 0].min():.2f} to {on_rod[:, 0].max():.2f} cm along it (written {rod['axle'][0]})")
        if "release_at" in events:
            at, speed = tip_speed(worlds[name])
            report(name + " RELEASE", [f"the tip is fastest at {at:.3f} s, not at {events['release_at']}"] if abs(at - events["release_at"]) > 0.5 / LISTED["rate"] + 1e-6 else [],
                   f"the rod's tip is fastest at {at:.3f} s ({speed / 100:.1f} m/s), between the keys at {at - 0.5 / LISTED['rate']:.3f} and {at + 0.5 / LISTED['rate']:.3f} s; "
                   f"the float is to leave at {events['release_at']} s")


check_keys(check_assets())
print("RESULT", "FAILED" if failed else "ALL OK")
sys.exit(1 if failed else 0)
