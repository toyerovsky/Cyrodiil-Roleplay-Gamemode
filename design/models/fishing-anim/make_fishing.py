# Makes the angler's animations from code. Blender 4.2: its Python has numpy, and it writes the stand-in skeleton's FBX.
# usage: blender -b --factory-startup -P make_fishing.py -- SKELETON_JSON UE_DIR RIG_NPZ OUT_DIR [--no-skeleton] [--only NAME...]
#        ... --sweep     how far each key pose bends the wrists, for other choices of its numbers
#        ... --comfort   the same for the left hand on the reel
#   SKELETON_JSON  the game's SKEL_HumanoidSkeleton from UeExport `json` (research repo)
#   UE_DIR         UeExport `anims` output with the sequences of SOURCES
#   RIG_NPZ        fit_rig.py's table of the helper bones
# Writes fishing.json (the animations, their joins and events, the game's skeleton), <name>.json (an animation's
# keys), authored/ (the same keys as UeExport decodes cooked ones) and SKEL_HumanoidSkeleton_<n>.fbx.
#
# A pose says where the right fist is and where the rod points (the client hangs the rod on the right hand's
# Weapon_Socket), how the trunk leans, where the head looks and what the left hand holds. The spine, the arms
# (two-bone IK), the fists (the game's staff grip) and the arms' helper bones follow. Legs and pelvis are the
# standing idle. An animation is key poses with smooth curves between them.
import csv
import json
import math
import os
import sys

import numpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import rigmath
from rigmath import axis_quat, matrix_quat, quat_inverse, quat_matrix, quat_multiply, shortest_arc, unit

ARGS = sys.argv[sys.argv.index("--") + 1:]
SKELETON_JSON, UE_DIR, RIG_NPZ, OUT = (os.path.abspath(path) for path in ARGS[:4])
ONLY = ARGS[ARGS.index("--only") + 1:] if "--only" in ARGS else []
ONLY = [name for name in ONLY if not name.startswith("--")]
os.makedirs(OUT, exist_ok=True)

FOLDER = "/Game/CyrodiilRP/Fishing"
SKELETON = "/Game/Art/Character/Humanoid/SKEL_HumanoidSkeleton"
RATE = 30
THIRD = "/Game/Art/Animation/Humanoid/ThirdPerson/"
SOURCES = {
    # The standing idle: legs, pelvis, every bone a pose does not set, an open hand's fingers.
    "body": THIRD + "Passive/Locomotion/Normal/A_Humanoid_Passive_Idle_01.A_Humanoid_Passive_Idle_01",
    # The game's grip on a staff: both fists, and where Weapon_Anchor sits in the right one.
    "grip": THIRD + "Staff/Locomotion/Normal/A_Humanoid_Staff_Idle.A_Humanoid_Staff_Idle",
    # The bones a sequence keys, as the game's staff block idle keys them.
    "tracks": THIRD + "Staff/Combat/Block/A_Humanoid_Staff_Block_Idle.A_Humanoid_Staff_Block_Idle",
}

# The client hangs the rod on Weapon_Socket (the bone Weapon_Anchor), half a turn about its length and 10 cm toward
# the tip (AnglerLooks). On the rod's mesh the tip is at -Y, the reel at -Z, the reel's handle on the -X face.
ROD_OFFSET = (0.0, -10.0, 0.0)
# Along the mesh's Y, cm: the right fist, the reel's axle, the butt's end, the handle's top.
FIST_Y, AXLE_Y, BUTT_Y, HANDLE_TOP_Y = 10.0, 24.0, 44.0, -7.0
# The axle under the rod, the knob's distance from it, and how far out along it the index knuckle is held.
AXLE_Z, CRANK_RADIUS, KNUCKLE_X = -7.0, 2.75, 3.3
# The reel's handle face: the mesh's -X, the angler's left with the reel under the rod.
REEL_FACE = -1

# Degrees the rod is turned about its length in the right fist from the game's staff, so the reel hangs under the
# rod with the wrist straight (--sweep). Keyed on Weapon_Anchor, the same in every key.
GRIP_ROLL = 30.0

SPINE = ("spine_01", "spine_02", "spine_03", "spine_04", "spine_05")
# How the trunk's turn is shared out from the pelvis up, and the neck's from the chest to the head.
SPINE_SHARE = (0.12, 0.2, 0.26, 0.22, 0.2)
NECK = (("neck_01", 0.3), ("neck_02", 0.65), ("head", 1.0))
# An arm never straightens further than this share of its length.
LONGEST_REACH = 0.97
# How far the collar bone follows a reaching hand, and how far at most (degrees).
COLLAR_SHARE, COLLAR_MOST = 0.16, 14.0
FINGERS = ("index_", "middle_", "ring_", "pinky_", "thumb_")


# --- the game's skeleton and its sequences ---------------------------------------------------------------------------

class Skeleton:
    def __init__(self, path):
        with open(path, encoding="utf-8") as source:
            exports = json.load(source)
        asset = next(export for export in exports if export["Type"] == "Skeleton")
        reference = asset["ReferenceSkeleton"]
        self.names = [bone["Name"] for bone in reference["FinalRefBoneInfo"]]
        self.parents = [bone["ParentIndex"] for bone in reference["FinalRefBoneInfo"]]
        self.index = {name: i for i, name in enumerate(self.names)}
        self.rest = numpy.array([[pose["Rotation"][k] for k in "XYZW"] + [pose["Translation"][k] for k in "XYZ"]
                                 + [pose["Scale3D"][k] for k in "XYZ"] for pose in reference["FinalRefBonePose"]])
        self.guid = asset["Guid"].replace("-", "")
        self.virtual = [[bone["SourceBoneName"], bone["TargetBoneName"], bone["VirtualBoneName"]]
                        for bone in asset["Properties"].get("VirtualBones", [])]
        # Each socket's name and bone. A reference's path ends in its export's index.
        self.sockets = [[exports[int(socket["ObjectPath"].rsplit(".", 1)[1])]["Properties"][key] for key in ("SocketName", "BoneName")]
                        for socket in asset["Properties"].get("Sockets", [])]
        self.children = {}
        for bone, parent in enumerate(self.parents):
            self.children.setdefault(parent, []).append(bone)

    def under(self, name):
        # A bone and every bone below it.
        found, todo = [], [self.index[name]]
        while todo:
            bone = todo.pop()
            found.append(bone)
            todo += self.children.get(bone, [])
        return found

    def world(self, local):
        # local: (bones, 10). Parents come before children.
        m = rigmath.compose(local)
        out = numpy.empty_like(m)
        for bone, parent in enumerate(self.parents):
            out[bone] = m[bone] if parent < 0 else out[parent] @ m[bone]
        return out


def read_sequence(path):
    with open(os.path.join(UE_DIR, "sequences.tsv"), encoding="utf-8") as listing:
        rows = [row for row in csv.DictReader(listing, delimiter="\t") if row["sequence"] == path and not row["error"]]
    if not rows:
        raise SystemExit(f"{path} is not decoded in {UE_DIR}: run UeExport anims on it.")
    row = rows[-1]
    bones = row["bones"].split(",")
    data = numpy.fromfile(os.path.join(UE_DIR, row["anim"]), dtype="<f4").reshape(int(row["keys"]), len(bones), 10).astype(numpy.float64)
    # UeExport leaves some quaternions 0.17% short of unit length, which Unreal reads as another rotation.
    data[..., :4] /= numpy.linalg.norm(data[..., :4], axis=-1, keepdims=True)
    return bones, data


# --- the body --------------------------------------------------------------------------------------------------------

def axes(matrix):
    # A transform's rotation without its scale.
    turn = matrix[:3, :3]
    return turn / numpy.linalg.norm(turn, axis=0, keepdims=True)


class Arm:
    # One arm for the IK: the long bones run along X, the elbow hinges about one axis.
    def __init__(self, skeleton, side):
        index, rest = skeleton.index, skeleton.rest
        self.side = side
        self.collar, self.upper, self.fore, self.hand = (index[f"{bone}_{side}"] for bone in ("clavicle", "upperarm", "lowerarm", "hand"))
        self.upper_length = float(numpy.linalg.norm(rest[self.fore, 4:7]))
        self.fore_length = float(numpy.linalg.norm(rest[self.hand, 4:7]))
        self.along = unit(rest[self.fore, 4:7])
        if abs(unit(rest[self.hand, 4:7]) @ self.along) < 0.999:
            raise SystemExit(f"The {side} arm's bones do not run along one axis.")
        self.hinge = unit(rigmath.rotation_vector(rest[self.fore, :4]))
        if abs(self.hinge @ self.along) > 0.02:
            raise SystemExit(f"The {side} elbow does not hinge across the arm.")
        self.frame = numpy.stack([self.along, self.hinge, numpy.cross(self.along, self.hinge)], axis=1)
        # Outward for this arm: +X is the character's left.
        self.out = 1.0 if side == "l" else -1.0

    def solve(self, shoulder, wrist, swing):
        # Rotation matrices of the upper arm and the forearm for a wrist at `wrist`, the elbow `swing` degrees out.
        reach = numpy.linalg.norm(wrist - shoulder)
        to_wrist = (wrist - shoulder) / reach
        down = numpy.array([0.0, 0.0, -1.0])
        low = down - to_wrist * (down @ to_wrist)
        if numpy.linalg.norm(low) < 1e-3:
            low = numpy.array([0.0, -1.0, 0.0])
        low = unit(low)
        side = numpy.cross(to_wrist, low)
        if side[0] * self.out < 0:
            side = -side
        angle = math.radians(swing)
        outward = low * math.cos(angle) + side * math.sin(angle)
        near = (self.upper_length ** 2 - self.fore_length ** 2 + reach ** 2) / (2 * reach)
        elbow = shoulder + to_wrist * near + outward * math.sqrt(max(self.upper_length ** 2 - near ** 2, 0.0))
        upper_way = (elbow - shoulder) / self.upper_length
        fore_way = unit(wrist - elbow)
        hinge = unit(numpy.cross(upper_way, fore_way))
        upper = numpy.stack([upper_way, hinge, numpy.cross(upper_way, hinge)], axis=1) @ self.frame.T
        bend = math.atan2(numpy.linalg.norm(numpy.cross(upper_way, fore_way)), upper_way @ fore_way)
        fore = upper @ quat_matrix(rigmath.vector_quat(self.hinge * bend))
        return upper, fore, elbow


class Grip:
    # A fist of the game's staff grip, in the hand's space: a point of the staff's axis in the fist, the axis from the
    # little finger to the index, and the side the wrist is on.
    def __init__(self, skeleton, world, hand, origin, along):
        index = skeleton.index
        knuckles = numpy.mean([world[index[f"{finger}_01_{hand}"], :3, 3] for finger in ("index", "middle", "ring", "pinky")], axis=0)
        point = origin + along * ((knuckles - origin) @ along)
        if (world[index[f"index_01_{hand}"], :3, 3] - world[index[f"pinky_01_{hand}"], :3, 3]) @ along < 0:
            along = -along
        matrix = world[index[f"hand_{hand}"]]
        inverse = numpy.linalg.inv(matrix)
        self.point = (inverse @ numpy.append(point, 1.0))[:3]
        self.along = unit(inverse[:3, :3] @ along)
        wrist = matrix[:3, 3] - point
        self.wrist = unit(inverse[:3, :3] @ (wrist - along * (wrist @ along)))
        self.frame = numpy.stack([self.along, self.wrist, numpy.cross(self.along, self.wrist)], axis=1)
        self.wrist_away = float(numpy.linalg.norm(wrist - along * (wrist @ along)))
        index_knuckle = world[index[f"index_01_{hand}"], :3, 3]
        self.index_point = (inverse @ numpy.append(origin + along * ((index_knuckle - origin) @ along), 1.0))[:3]

    def hand(self, along, wrist_side):
        # The hand's rotation with the fist's axis along `along` and the wrist on `wrist_side` of what it holds.
        wrist_side = unit(wrist_side - along * (wrist_side @ along))
        return numpy.stack([along, wrist_side, numpy.cross(along, wrist_side)], axis=1) @ self.frame.T


class Body:
    def __init__(self, skeleton, rig):
        self.skeleton, self.rig = skeleton, rig
        index = skeleton.index
        self.tracks, _ = read_sequence(SOURCES["tracks"])
        body_bones, body = read_sequence(SOURCES["body"])
        grip_bones, grip = read_sequence(SOURCES["grip"])
        missing = [bone for bone in self.tracks if bone not in body_bones or bone not in grip_bones]
        if missing:
            raise SystemExit(f"The body's or the grip's sequence has no track for {missing}.")
        # Local transforms: the standing idle's first key, the reference pose where it has no track.
        self.base = skeleton.rest.copy()
        self.base[[index[bone] for bone in body_bones]] = body[0]
        self.free = self.base.copy()
        held = skeleton.rest.copy()
        held[[index[bone] for bone in grip_bones]] = grip[0]
        held_world = skeleton.world(held)
        # Both fists as the staff's idle has them.
        self.fist = {}
        for side in "lr":
            for bone in skeleton.under(f"hand_{side}"):
                if skeleton.names[bone] != f"hand_{side}":
                    self.base[bone] = held[bone]
            self.fist[side] = [bone for bone in skeleton.under(f"hand_{side}") if skeleton.names[bone].startswith(FINGERS)]
        anchor = held_world[index["Weapon_Anchor"]]
        # The staff lies along the anchor's Y.
        self.grip = {side: Grip(skeleton, held_world, side, anchor[:3, 3], unit(anchor[:3, 1])) for side in "lr"}
        # The rod is turned about it in the fist.
        self.base[index["Weapon_Anchor"], :4] = quat_multiply(self.base[index["Weapon_Anchor"], :4], axis_quat([0, 1, 0], GRIP_ROLL))
        self.anchor = rigmath.compose(self.base[index["Weapon_Anchor"]])
        hang = numpy.eye(4)
        hang[:3, :3] = numpy.diag([-1.0, 1.0, -1.0])
        hang[:3, 3] = ROD_OFFSET
        # From the rod's mesh to the right hand's bone.
        self.rod_in_hand = self.anchor @ hang
        self.hand_in_rod = numpy.linalg.inv(self.rod_in_hand)
        self.arm = {side: Arm(skeleton, side) for side in "lr"}
        self.base_world = skeleton.world(self.base)
        # The idle's open right hand, in the hand's space: the palm's middle, where the fingers point, its width, its face.
        free_world = skeleton.world(self.free)
        hand = free_world[index["hand_r"]]
        inverse = numpy.linalg.inv(hand)
        knuckle, tip = free_world[index["middle_01_r"], :3, 3], free_world[index["middle_03_r"], :3, 3]
        fingers = unit(knuckle - hand[:3, 3])
        across = free_world[index["index_01_r"], :3, 3] - free_world[index["pinky_01_r"], :3, 3]
        across = unit(across - fingers * (across @ fingers))
        faces = numpy.cross(fingers, across)
        if (tip - knuckle) @ faces < 0:
            faces = -faces
        self.palm = (inverse @ numpy.append(hand[:3, 3] + (knuckle - hand[:3, 3]) * 0.62 + faces * 1.5, 1.0))[:3]
        self.palm_frame = axes(inverse) @ numpy.stack([fingers, across, faces], axis=1)
        self.spine = [index[bone] for bone in SPINE]
        self.neck = [(index[bone], share) for bone, share in NECK]
        self.helpers = {helper: (index[helper], [index[driver] for driver in drivers]) for helper, drivers in rig.helpers.items()}
        report = self.grip["r"]
        print(f"right fist: the wrist {report.wrist_away:.1f} cm off the rod's axis; left fist: {self.grip['l'].wrist_away:.1f} cm")

    def rod(self, pose):
        # The rod's mesh in the character's space: X the handle's side, Y toward the butt, Z away from the reel.
        elevation, yaw = math.radians(pose["rod_up"]), math.radians(pose["rod_left"])
        tip = numpy.array([math.cos(elevation) * math.sin(yaw), math.cos(elevation) * math.cos(yaw), math.sin(elevation)])
        # The reel's side faces the water: under a level rod, ahead of an upright one. rod_roll turns it about the rod.
        under = numpy.array([math.sin(elevation) * math.sin(yaw), math.sin(elevation) * math.cos(yaw), -math.cos(elevation)])
        under = quat_matrix(axis_quat(tip, pose["rod_roll"])) @ under
        to_butt, from_reel = -tip, -under
        axes = numpy.stack([numpy.cross(to_butt, from_reel), to_butt, from_reel], axis=1)
        matrix = numpy.eye(4)
        matrix[:3, :3] = axes
        matrix[:3, 3] = numpy.array(pose["fist"]) - axes @ numpy.array([0.0, FIST_Y, 0.0])
        return matrix

    def solve(self, pose, report=None):
        # Every bone's local transform for a pose.
        skeleton, index = self.skeleton, self.skeleton.index
        local = self.base.copy()
        base_world = self.base_world
        # Each spine bone takes its share of the lean, the turn and the tilt, counted up from the pelvis.
        rotations = {}
        parent = axes(base_world[skeleton.parents[self.spine[0]]])
        so_far = 0.0
        for bone, share in zip(self.spine, SPINE_SHARE):
            so_far += share
            # About +Z a turn goes to the right, about +Y a tilt to the left, about +X a lean back.
            turned = quat_matrix(quat_multiply(axis_quat([0, 0, 1], -pose["trunk_turn"] * so_far),
                                               quat_multiply(axis_quat([0, 1, 0], pose["trunk_tilt"] * so_far),
                                                             axis_quat([1, 0, 0], pose["trunk_back"] * so_far))))
            rotations[bone] = turned @ axes(base_world[bone])
            local[bone, :4] = matrix_quat(parent.T @ rotations[bone])
            parent = rotations[bone]
        chest = turned
        # The head looks where the pose says whatever the trunk does. The neck goes part of the way.
        look = quat_matrix(quat_multiply(axis_quat([0, 0, 1], -pose["head_left"]),
                                         quat_multiply(axis_quat([0, 1, 0], pose["head_tilt"]), axis_quat([1, 0, 0], pose["head_up"]))))
        chest_turn, look_turn = matrix_quat(chest), matrix_quat(look)
        for bone, share in self.neck:
            rotations[bone] = quat_matrix(rigmath.slerp(chest_turn, look_turn, share)) @ axes(base_world[bone])
            local[bone, :4] = matrix_quat(parent.T @ rotations[bone])
            parent = rotations[bone]
        world = skeleton.world(local)
        rod = self.rod(pose)
        wrists, hands = {}, {}
        if pose["right"] == "rod":
            hand = rod @ self.hand_in_rod
            wrists["r"], hands["r"] = hand[:3, 3], hand[:3, :3]
        else:
            # An open palm under the catch. The client hangs the catch on Weapon_Anchor, which is keyed over the palm.
            heading, pitch = math.radians(pose["palm_left"]), math.radians(pose["palm_up"])
            fingers = numpy.array([math.cos(pitch) * math.sin(heading), math.cos(pitch) * math.cos(heading), math.sin(pitch)])
            faces = quat_matrix(axis_quat(fingers, pose["palm_roll"])) @ unit(numpy.array([0.0, 0.0, 1.0]) - fingers * fingers[2])
            across = numpy.cross(faces, fingers)
            if numpy.linalg.det(self.palm_frame) < 0:
                across = -across
            hands["r"] = numpy.stack([fingers, across, faces], axis=1) @ self.palm_frame.T
            wrists["r"] = pose["palm_at"] - hands["r"] @ self.palm
            socket = numpy.eye(4)
            socket[:3, :3] = numpy.stack([numpy.cross(across, faces), across, faces], axis=1)
            socket[:3, 3] = pose["palm_at"] + faces * pose["fish_lift"]
            hand = numpy.eye(4)
            hand[:3, :3], hand[:3, 3] = hands["r"], wrists["r"]
            anchor = numpy.linalg.inv(hand) @ socket
            local[index["Weapon_Anchor"]] = numpy.concatenate([matrix_quat(anchor[:3, :3]), anchor[:3, 3], [1.0, 1.0, 1.0]])
        shoulder = world[self.arm["l"].upper, :3, 3]
        if pose["left"] != "idle":
            wrists["l"], hands["l"] = self.left_hand(pose, pose["left"], pose["left_at"], pose["left_wrist"], rod, shoulder, world)
        if pose["left"] != "idle" and pose["left_change"] > 0:
            # Between two holds the hand is off the rod, by left_lift at half way.
            share = pose["left_change"]
            wrist, hand = self.left_hand(pose, pose["left_to"], pose["left_to_at"], pose["left_to_wrist"], rod, shoulder, world)
            middle = (wrists["l"] + wrist) / 2
            off = shoulder + numpy.array([0.0, -8.0, -30.0]) - middle
            off = unit(off - rod[:3, 1] * (off @ rod[:3, 1]))
            wrists["l"] = wrists["l"] * (1 - share) + wrist * share + off * pose["left_lift"] * math.sin(math.pi * share)
            hands["l"] = quat_matrix(rigmath.slerp(matrix_quat(hands["l"]), matrix_quat(hand), share))
        for side in "lr":
            arm = self.arm[side]
            if side not in wrists:
                # An arm left as the standing idle has it.
                continue
            # The collar bone goes a little of the way the hand reaches from where it hangs.
            collar, shoulder = world[arm.collar].copy(), world[arm.upper, :3, 3]
            collar[:3, :3] = axes(collar)
            hangs = shoulder + numpy.array([0.0, 0.0, -1.0]) * (arm.upper_length + arm.fore_length) * 0.8
            reach = rigmath.rotation_vector(matrix_quat(shortest_arc(unit(hangs - collar[:3, 3]), unit(wrists[side] - collar[:3, 3]))))
            angle = numpy.linalg.norm(reach)
            if angle > 1e-6:
                reach *= min(angle * COLLAR_SHARE, math.radians(COLLAR_MOST)) / angle
            parent = axes(world[skeleton.parents[arm.collar]])
            collar_turn = quat_matrix(rigmath.vector_quat(reach)) @ collar[:3, :3]
            local[arm.collar, :4] = matrix_quat(parent.T @ collar_turn)
            shoulder = collar[:3, 3] + collar_turn @ self.base[arm.upper, 4:7]
            away = numpy.linalg.norm(wrists[side] - shoulder) / (arm.upper_length + arm.fore_length)
            if away > LONGEST_REACH:
                raise SystemExit(f"{pose['name']}: the {side} hand is out of reach ({away:.3f} of the arm) at {numpy.round(wrists[side], 1)}")
            upper, fore, elbow = arm.solve(shoulder, wrists[side], pose[f"elbow_{side}"])
            local[arm.upper, :4] = matrix_quat(collar_turn.T @ upper)
            local[arm.fore, :4] = matrix_quat(upper.T @ fore)
            local[arm.hand, :4] = matrix_quat(fore.T @ hands[side])
            if report is not None:
                bent = rigmath.features(quat_multiply(quat_inverse(skeleton.rest[arm.hand, :4]), local[arm.hand, :4])[None])[0]
                report[side] = {"reach": away, "wrist_twist": math.degrees(bent[0]), "wrist_bend": math.degrees(math.hypot(bent[1], bent[2])),
                                "elbow": numpy.round(elbow, 1), "wrist": numpy.round(wrists[side], 1),
                                "elbow_bend": math.degrees(math.acos(numpy.clip((upper @ arm.along) @ (fore @ arm.along), -1, 1)))}
        # An open hand's fingers are the standing idle's, a fist's the staff grip's.
        for side, hold in (("l", pose["left"]), ("r", pose["right"])):
            if hold in ("idle", "palm"):
                local[self.fist[side]] = self.free[self.fist[side]]
        # The helper bones, as the game's rig keys them from the bones set above.
        for helper, (bone, drivers) in self.helpers.items():
            deltas = [quat_multiply(quat_inverse(skeleton.rest[driver, :4]), local[driver, :4])[None] for driver in drivers]
            local[bone] = self.rig.solve(helper, deltas, skeleton.rest[bone])[0]
        if report is not None:
            report["rod"] = rod
        return local

    def left_hand(self, pose, hold, at, wrist_turn, rod, shoulder, world):
        # The left wrist's place and the left hand's rotation matrix for one way of holding.
        grip = self.grip["l"]
        if hold == "rod":
            # Round the rod at a place along it, the index finger toward the tip.
            target = (rod @ numpy.array([0.0, at, 0.0, 1.0]))[:3]
            along, held = -rod[:3, 1], grip.point
        else:
            # On the reel's handle: the fist's axis along the axle, the grip going round it.
            angle = math.radians(pose["crank"])
            target = (rod @ numpy.array([REEL_FACE * KNUCKLE_X, AXLE_Y + CRANK_RADIUS * math.cos(angle), AXLE_Z + CRANK_RADIUS * math.sin(angle), 1.0]))[:3]
            along, held = -REEL_FACE * rod[:3, 0], grip.index_point
        # The wrist on the side of what is held that faces where the elbow hangs, turned on by wrist_turn.
        toward = shoulder + numpy.array([4.0, -6.0, -24.0]) - target
        side = quat_matrix(axis_quat(along, wrist_turn)) @ unit(toward - along * (toward @ along))
        hand = grip.hand(along, side)
        return target - hand @ held, hand


# --- curves ----------------------------------------------------------------------------------------------------------

def spline(times, values, at):
    # A smooth curve through keys (a Catmull-Rom spline, at rest at both ends), read at time `at`.
    values = numpy.asarray(values, dtype=float)
    if at <= times[0]:
        return values[0]
    if at >= times[-1]:
        return values[-1]
    k = max(i for i in range(len(times) - 1) if times[i] <= at)
    span = times[k + 1] - times[k]
    u = (at - times[k]) / span

    def slope(i):
        if i == 0 or i == len(times) - 1:
            return values[i] * 0.0
        return (values[i + 1] - values[i - 1]) / (times[i + 1] - times[i - 1])

    a, b = values[k], values[k + 1]
    return ((2 * u ** 3 - 3 * u ** 2 + 1) * a + (u ** 3 - 2 * u ** 2 + u) * span * slope(k)
            + (-2 * u ** 3 + 3 * u ** 2) * b + (u ** 3 - u ** 2) * span * slope(k + 1))


def swell(at, length, rest=0.4):
    # A slow breath over a loop, done `rest` seconds before its end: the client plays a loop again before it ends.
    span = length - rest
    return 0.5 - 0.5 * math.cos(2 * math.pi * min(at, span) / span)


def tremble(at, strength):
    # A shiver of 5 and 10 turns a second: whole after the 0.2 s the client cuts off.
    return strength * (math.sin(2 * math.pi * 5 * at) * 0.6 + math.sin(2 * math.pi * 10 * at + 1.3) * 0.4)


# What of a pose runs ahead of the rest and what behind, in seconds: the trunk leads, the rod's angles trail the fist.
AHEAD = {"trunk_back": 0.05, "trunk_turn": 0.05, "trunk_tilt": 0.05, "rod_up": -0.035, "rod_left": -0.035, "head_left": -0.05, "head_up": -0.05}
WORDS = ("name", "left", "left_to", "right")


def between(keys, at, length):
    # The pose at a time of an animation given as keys (time, pose): every number on its own curve through the keys.
    times = [time for time, _ in keys]
    pose = {}
    for field, first in keys[0][1].items():
        if field in WORDS:
            earlier = [key for time, key in keys if time <= at + 1e-9]
            pose[field] = earlier[-1][field]
            continue
        # Ahead or behind in the middle, on time at both ends, which are other animations' keys.
        when = at + AHEAD.get(field, 0.0) * math.sin(math.pi * at / length) ** 2
        value = spline(times, [key[field] for _, key in keys], when)
        pose[field] = value if numpy.ndim(first) else float(value)
    return pose


# --- the poses -------------------------------------------------------------------------------------------------------

def pose(**fields):
    made = dict(name="", fist=(0.0, 30.0, 110.0), rod_up=35.0, rod_left=0.0, rod_roll=0.0, trunk_back=0.0, trunk_turn=0.0, trunk_tilt=0.0,
                head_left=0.0, head_up=0.0, head_tilt=0.0, right="rod", left="rod", left_at=21.0, left_wrist=0.0, crank=0.0,
                left_to="rod", left_to_at=36.0, left_to_wrist=0.0, left_change=0.0, left_lift=6.0, elbow_l=25.0, elbow_r=25.0,
                palm_at=(-8.0, 40.0, 135.0), palm_left=20.0, palm_up=5.0, palm_roll=0.0, fish_lift=7.5)
    unknown = set(fields) - set(made)
    if unknown:
        raise SystemExit(f"A pose has no {unknown}.")
    made.update(fields)
    for field in ("fist", "palm_at"):
        made[field] = numpy.array(made[field], dtype=float)
    return made


def moved(base, **fields):
    made = dict(base)
    for field, value in fields.items():
        if field not in made:
            raise SystemExit(f"A pose has no {field}.")
        made[field] = numpy.array(value, dtype=float) if numpy.ndim(made[field]) else value
    return made


skeleton = Skeleton(SKELETON_JSON)
body = Body(skeleton, rigmath.Rig(RIG_NPZ))
# Where an elbow rests, degrees out from under the arm, and its cost against a degree of wrist bend.
ELBOW_REST, ELBOW_COST = 28.0, 0.6


SETTLED_PATH = os.path.join(OUT, "settled.json")
SETTLED = json.load(open(SETTLED_PATH)) if os.path.exists(SETTLED_PATH) else {}


def settled(made):
    # A key pose with the elbows and the left wrist that bend the wrists least and keep the elbows in.
    known = json.dumps([{k: (numpy.round(v, 4).tolist() if numpy.ndim(v) else v) for k, v in sorted(made.items()) if k not in ("elbow_l", "elbow_r", "left_wrist")},
                        ELBOW_REST, ELBOW_COST, GRIP_ROLL, REEL_FACE])
    if known in SETTLED:
        return moved(made, **SETTLED[known])
    def cost(side, **fields):
        report = {}
        try:
            body.solve(moved(made, name="settling", **fields), report)
        except SystemExit:
            return None
        if side not in report:
            return None
        elbow = fields[f"elbow_{side}"]
        return report[side]["wrist_bend"] + ELBOW_COST * abs(elbow - ELBOW_REST) + (200.0 if report[side]["reach"] > 0.95 else 0.0)

    best = {}
    tried = [(cost("r", elbow_r=float(elbow), left="idle"), elbow) for elbow in range(0, 91, 5)]
    tried = [t for t in tried if t[0] is not None]
    if tried:
        best["elbow_r"] = float(min(tried)[1])
    if made["left"] != "idle":
        tried = [(cost("l", elbow_l=float(elbow), left_wrist=float(turn)), elbow, turn) for elbow in range(0, 91, 10) for turn in range(-30, 91, 10)]
        tried = [t for t in tried if t[0] is not None]
        if not tried:
            raise SystemExit("A key pose leaves the left hand out of reach.")
        _, elbow, turn = min(tried)
        best["elbow_l"], best["left_wrist"] = float(elbow), float(turn)
    SETTLED[known] = best
    with open(SETTLED_PATH, "w", newline="\n") as kept:
        json.dump(SETTLED, kept)
    return moved(made, **best)


def ease(share):
    # From 0 to 1 with a soft start and a soft end.
    share = min(max(share, 0.0), 1.0)
    return share * share * (3 - 2 * share)


# Waiting: the rod across the body, butt at the left hip, right fist before the belly, left hand on the rod at the reel.
HOLD = settled(pose(fist=(-2.0, 30.0, 108.0), rod_up=33.0, rod_left=-35.0, trunk_turn=-3.0, head_up=-3.0, left_at=21.0))
# The fish is on: the rod up, butt braced on the belly, left hand on the butt, the trunk leaning back.
FIGHT = settled(pose(fist=(-3.0, 33.0, 127.0), rod_up=60.0, rod_left=-5.0, trunk_back=12.0, head_up=6.0, left_at=36.0))
# The rod leant to a side against a fish that runs to the other, the trunk turned with it.
FIGHT_LEFT = settled(pose(fist=(4.0, 36.0, 121.0), rod_up=40.0, rod_left=38.0, rod_roll=48.0, trunk_back=8.0, trunk_turn=24.0, trunk_tilt=10.0,
                          head_left=-16.0, head_up=2.0, left_at=30.0))
FIGHT_RIGHT = settled(pose(fist=(-11.0, 33.0, 121.0), rod_up=40.0, rod_left=-48.0, rod_roll=-15.0, trunk_back=8.0, trunk_turn=-22.0, trunk_tilt=-10.0,
                           head_left=16.0, head_up=2.0, left_at=36.0))
# The cast's back end: the rod over the right shoulder, the left hand on the butt before the chest.
BACK = settled(pose(fist=(-22.0, 2.0, 158.0), rod_up=134.0, rod_left=-14.0, rod_roll=15.0, trunk_back=9.0, trunk_turn=-27.0, trunk_tilt=-4.0,
                    head_left=18.0, head_up=3.0, left_at=36.0))
# Where the float leaves: the right fist pushing up and out, the left pulling the butt in.
# The elbow is kept under the hand: a straight wrist would put it out at shoulder height.
RELEASE = moved(settled(pose(fist=(-14.0, 33.0, 151.0), rod_up=62.0, rod_left=-5.0, trunk_back=-5.0, trunk_turn=6.0, head_up=0.0, left_at=36.0)), elbow_r=55.0)
# The cast's end: the rod down to a little over level, the trunk forward after it.
FOLLOW = moved(settled(pose(fist=(-9.0, 38.0, 120.0), rod_up=20.0, rod_left=-8.0, trunk_back=-11.0, trunk_turn=11.0, head_up=-4.0, left_at=36.0)), elbow_r=42.0)
# The catch on the right palm before the right shoulder, where the camera behind it sees it past the body.
SHOW = settled(pose(right="palm", left="idle", palm_at=(-17.0, 40.0, 136.0), palm_left=22.0, palm_up=8.0, palm_roll=0.0, head_left=-20.0, head_up=-20.0,
                    trunk_back=2.0))


def hold(at, length=4.0):
    breath = swell(at, length)
    late = swell(max(at - 0.25, 0.0), length)
    return moved(HOLD, fist=HOLD["fist"] + numpy.array([0.0, 0.15, 0.7]) * breath, rod_up=HOLD["rod_up"] + 1.3 * late,
                 trunk_back=0.9 * breath, head_up=HOLD["head_up"] + 0.6 * late)


def strained(base, at, length, rest):
    # A pose of the fight under load: a slow heave back and a shiver.
    strain = swell(at, length, rest=rest)
    return moved(base, fist=base["fist"] + numpy.array([0.0, -0.5, 0.5]) * strain + numpy.array([tremble(at, 0.1), 0.0, tremble(at + 0.03, 0.08)]),
                 rod_up=base["rod_up"] + 1.5 * strain + tremble(at + 0.05, 0.25), trunk_back=base["trunk_back"] + 1.2 * strain)


def fight(at):
    return strained(FIGHT, at, 2.0, 0.3)


def fight_left(at):
    return strained(FIGHT_LEFT, at, 2.0, 0.3)


def fight_right(at):
    return strained(FIGHT_RIGHT, at, 2.0, 0.3)


def reel(at, length=3.0, turns=6):
    # The fight with the left hand on the handle. The strain rests for the 0.5 s the client cuts off, one turn.
    return moved(strained(FIGHT, at, length, 0.6), left="reel", left_wrist=REEL_WRIST, crank=90.0 + 360.0 * turns * at / length)


def windup(at):
    sway = swell(at, 2.0, rest=0.3)
    return moved(BACK, fist=BACK["fist"] + numpy.array([-0.4, -0.8, 0.5]) * sway, rod_up=BACK["rod_up"] + 2.0 * sway, trunk_turn=BACK["trunk_turn"] - 1.5 * sway)


# The hands and the trunk start forward while the rod still lies back, so the tip is fastest at the release.
LOAD = settled(moved(BACK, fist=BACK["fist"] * 0.45 + RELEASE["fist"] * 0.55, rod_up=122.0, rod_left=-10.0, rod_roll=8.0,
                     trunk_back=1.0, trunk_turn=-8.0, trunk_tilt=-1.0, head_left=6.0))
CAST_KEYS = [(0.0, hold(0.0)), (0.45, BACK), (0.57, LOAD), (0.68, RELEASE), (0.92, FOLLOW), (1.4, hold(0.0))]
WINDUP_CAST_KEYS = [(0.0, windup(0.0)), (0.12, LOAD), (0.23, RELEASE), (0.47, FOLLOW), (0.9, hold(0.0))]


def cast(at):
    # The left hand goes to the butt as the rod goes back and returns to the reel after the cast.
    made = between(CAST_KEYS, at, 1.4)
    return moved(made, left_at=HOLD["left_at"], left_wrist=HOLD["left_wrist"], left_to_at=36.0, left_to_wrist=made["left_wrist"],
                 left_change=ease(at / 0.24) - ease((at - 1.0) / 0.34))


def windup_cast(at):
    made = between(WINDUP_CAST_KEYS, at, 0.9)
    return moved(made, left_at=36.0, left_to_at=HOLD["left_at"], left_to_wrist=HOLD["left_wrist"], left_change=ease((at - 0.5) / 0.34))


STRIKE_KEYS = [(0.0, hold(0.0)),
               (0.2, moved(FIGHT, fist=(-3.5, 30.0, 126.0), rod_up=74.0, rod_left=-12.0, trunk_back=15.0, head_up=8.0, left_at=30.0, elbow_r=45.0)),
               (0.5, fight(0.0))]
TWITCH_KEYS = [(0.0, hold(0.0)),
               (0.13, moved(hold(0.0), fist=HOLD["fist"] + numpy.array([0.0, -1.0, 2.2]), rod_up=HOLD["rod_up"] + 12.0, trunk_back=1.5)),
               (0.3, moved(hold(0.0), fist=HOLD["fist"] + numpy.array([0.0, 0.3, -0.4]), rod_up=HOLD["rod_up"] - 1.5)),
               (0.5, hold(0.0))]


def strike(at):
    return between(STRIKE_KEYS, at, 0.5)


def twitch(at):
    return between(TWITCH_KEYS, at, 0.5)


def show(at, length=6.0):
    # The catch turned a little toward the eye and back, twice, and a breath under it all.
    breath = swell(at, length)
    turn = math.sin(2 * math.pi * 2 * min(at, length - 0.4) / (length - 0.4)) * (0.5 - 0.5 * math.cos(2 * math.pi * min(at, length - 0.4) / (length - 0.4)))
    return moved(SHOW, palm_at=SHOW["palm_at"] + numpy.array([0.0, 0.0, 0.8]) * breath, palm_roll=SHOW["palm_roll"] + 14.0 * turn,
                 palm_left=SHOW["palm_left"] + 5.0 * turn, head_up=SHOW["head_up"] + 1.5 * breath, trunk_back=SHOW["trunk_back"] + 0.6 * breath)


# How far the left wrist is turned about the axle on the reel.
REEL_WRIST = 15.0

# Each animation: seconds, loop or not, the pose at a time, the animations whose first key it starts and ends on, events.
ANIMATIONS = {
    "A_Fishing_Hold": dict(length=4.0, loop=True, pose=hold, starts="A_Fishing_Hold", ends="A_Fishing_Hold", events={}),
    "A_Fishing_Fight": dict(length=2.0, loop=True, pose=fight, starts="A_Fishing_Fight", ends="A_Fishing_Fight", events={}),
    "A_Fishing_Reel": dict(length=3.0, loop=True, pose=reel, starts="A_Fishing_Fight", ends="A_Fishing_Fight", events={"turns": 6, "turn_seconds": 0.5}),
    "A_Fishing_Fight_Left": dict(length=2.0, loop=True, pose=fight_left, starts="A_Fishing_Fight_Left", ends="A_Fishing_Fight_Left", events={}),
    "A_Fishing_Fight_Right": dict(length=2.0, loop=True, pose=fight_right, starts="A_Fishing_Fight_Right", ends="A_Fishing_Fight_Right", events={}),
    "A_Fishing_Cast": dict(length=1.4, loop=False, pose=cast, starts="A_Fishing_Hold", ends="A_Fishing_Hold", events={"back_at": 0.45, "release_at": 0.65}),
    "A_Fishing_Windup": dict(length=2.0, loop=True, pose=windup, starts="A_Fishing_Windup", ends="A_Fishing_Windup", events={}),
    "A_Fishing_Windup_Cast": dict(length=0.9, loop=False, pose=windup_cast, starts="A_Fishing_Windup", ends="A_Fishing_Hold", events={"release_at": 0.18}),
    "A_Fishing_Strike": dict(length=0.5, loop=False, pose=strike, starts="A_Fishing_Hold", ends="A_Fishing_Fight", events={}),
    "A_Fishing_Twitch": dict(length=0.5, loop=False, pose=twitch, starts="A_Fishing_Hold", ends="A_Fishing_Hold", events={}),
    "A_Fishing_Show": dict(length=6.0, loop=True, pose=show, starts="A_Fishing_Show", ends="A_Fishing_Show", events={}, holds="catch"),
}


# --- keys and files --------------------------------------------------------------------------------------------------

def keyed(body, name, animation):
    # Every key of an animation: local transforms (keys, bones, 10), and what the arms did at each.
    count = int(round(animation["length"] * RATE)) + 1
    if abs((count - 1) / RATE - animation["length"]) > 1e-9:
        raise SystemExit(f"{name}: {animation['length']} s is not a whole number of keys.")
    local, reports = [], []
    for key in range(count):
        report = {}
        made = dict(animation["pose"](key / RATE))
        made["name"] = f"{name} at {key / RATE:.3f} s"
        local.append(body.solve(made, report))
        reports.append(report)
    local = numpy.array(local)
    # One hemisphere from key to key.
    for key in range(1, count):
        flip = numpy.sum(local[key, :, :4] * local[key - 1, :, :4], axis=1) < 0
        local[key, flip, :4] *= -1
    return local, reports


def describe(body, name, local, reports):
    sides = [side for side in "rl" if side in reports[0]]
    worst = {side: max(report[side]["wrist_bend"] for report in reports) for side in sides}
    twist = {side: (min(report[side]["wrist_twist"] for report in reports), max(report[side]["wrist_twist"] for report in reports)) for side in sides}
    reach = {side: max(report[side]["reach"] for report in reports) for side in sides}
    bend = {side: (min(report[side]["elbow_bend"] for report in reports), max(report[side]["elbow_bend"] for report in reports)) for side in sides}
    first = reports[0]
    tips = numpy.array([(report["rod"] @ numpy.array([0.0, -170.0, 0.0, 1.0]))[:3] for report in reports])
    speed = numpy.linalg.norm(numpy.diff(tips, axis=0), axis=1) * RATE
    print(f"{name}: {len(local)} keys")
    for side in sides:
        print(f"  {side}: wrist bent up to {worst[side]:.0f} degrees, turned {twist[side][0]:.0f} to {twist[side][1]:.0f}, elbow {bend[side][0]:.0f} to {bend[side][1]:.0f}, "
              f"reach up to {reach[side]:.2f}; first key: wrist {first[side]['wrist']}, elbow {first[side]['elbow']}")
    butt = (first["rod"] @ numpy.array([0.0, BUTT_Y, 0.0, 1.0]))[:3]
    reel_at = (first["rod"] @ numpy.array([0.0, AXLE_Y, AXLE_Z, 1.0]))[:3]
    print(f"  first key: butt {numpy.round(butt, 1)}, reel {numpy.round(reel_at, 1)}, tip {numpy.round(tips[0], 1)}; the tip moves {numpy.ptp(tips, axis=0).round(1)} cm, "
          f"fastest {speed.max():.0f} cm/s at {(numpy.argmax(speed) + 0.5) / RATE:.3f} s")
    return {"tip_fastest_at": round((int(numpy.argmax(speed)) + 0.5) / RATE, 4), "tip_fastest_cm_s": round(float(speed.max()), 1)}


def write(skeleton, body, made):
    listing = {"folder": FOLDER, "rate": RATE, "sources": SOURCES, "tracks": body.tracks,
               "rod": {"socket": "Weapon_Anchor", "offset": list(ROD_OFFSET), "fist_y": FIST_Y, "axle": [REEL_FACE * KNUCKLE_X, AXLE_Y, AXLE_Z],
                       "radius": CRANK_RADIUS, "grip": body.grip["l"].index_point.tolist()},
               "skeleton": {"path": SKELETON, "guid": skeleton.guid, "bones": [[name, parent] for name, parent in zip(skeleton.names, skeleton.parents)],
                            "virtual": skeleton.virtual, "sockets": skeleton.sockets},
               "without_rod": [name for name, animation in ANIMATIONS.items() if animation.get("holds") == "catch"],
               "animations": {}}
    authored = os.path.join(OUT, "authored")
    os.makedirs(authored, exist_ok=True)
    rows = []
    for name, (animation, local, facts) in made.items():
        tracks = local[:, [skeleton.index[bone] for bone in body.tracks]]
        keys = len(tracks)
        listing["animations"][name] = {"keys": keys, "length": animation["length"], "loop": animation["loop"], "starts": animation["starts"],
                                       "ends": animation["ends"], "events": dict(animation["events"], **facts)}
        with open(os.path.join(OUT, f"{name}.json"), "w", encoding="utf-8", newline="\n") as target:
            json.dump({"name": name, "keys": keys, "length": animation["length"],
                       "tracks": [{"bone": bone, "rotation": numpy.round(tracks[:, i, :4], 7).tolist(), "translation": numpy.round(tracks[:, i, 4:7], 5).tolist(),
                                   "scale": numpy.round(tracks[:, i, 7:], 6).tolist()} for i, bone in enumerate(body.tracks)]}, target, separators=(",", ":"))
        tracks.astype("<f4").tofile(os.path.join(authored, f"{name}.anim.bin"))
        rows.append([f"{FOLDER}/{name}.{name}", f"{SKELETON}.{SKELETON.split('/')[-1]}", keys, RATE, animation["length"], "", f"{name}.anim.bin", ",".join(body.tracks), ""])
    # With --only, the list keeps the other animations of an earlier run.
    path = os.path.join(OUT, "fishing.json")
    if ONLY and os.path.exists(path):
        with open(path, encoding="utf-8") as earlier:
            kept = json.load(earlier)["animations"]
        listing["animations"] = dict(kept, **listing["animations"])
    with open(path, "w", encoding="utf-8", newline="\n") as target:
        json.dump(listing, target, indent=1)
    table = os.path.join(authored, "sequences.tsv")
    earlier = []
    if ONLY and os.path.exists(table):
        with open(table, encoding="utf-8") as source:
            earlier = [line.rstrip("\n").split("\t") for line in source][1:]
        earlier = [row for row in earlier if row[0] not in {new[0] for new in rows}]
    with open(table, "w", encoding="utf-8", newline="\n") as target:
        target.write("\t".join(("sequence", "skeleton", "keys", "fps", "length", "additive", "anim", "bones", "error")) + "\n")
        for row in earlier + rows:
            target.write("\t".join(str(value) for value in row) + "\n")


def joins(made):
    # A loop's last key is its first, and an animation starts and ends on the first key of the pose it names.
    worst = 0.0
    for name, (animation, local, _) in made.items():
        for end, other in ((0, animation["starts"]), (-1, animation["ends"])):
            if other not in made:
                continue
            gap = numpy.abs(local[end] - made[other][1][0])
            flip = numpy.abs(local[end, :, :4] + made[other][1][0][:, :4]).max(axis=1) < numpy.abs(local[end, :, :4] - made[other][1][0][:, :4]).max(axis=1)
            gap[flip, :4] = numpy.abs(local[end, flip, :4] + made[other][1][0][flip, :4])
            if name == "A_Fishing_Reel":
                # The reel's loop is the fight's pose in everything but the left arm.
                arm = [i for i in range(local.shape[1]) if i in LEFT_ARM]
                gap[arm] = 0.0
            worst = max(worst, gap.max())
            if gap.max() > 1e-6:
                raise SystemExit(f"{name}: its {'first' if end == 0 else 'last'} key is {gap.max():.6f} off the first key of {other}.")
    print(f"every animation starts and ends on the key it names (largest difference {worst:.2g})")


def write_skeletons(skeleton):
    # The game's skeleton is a depth-first walk of 371 bones and four later additions. Unreal's FBX import orders bones
    # the same way and adds a later mesh's new bones at the end, so five meshes in turn give the game's order.
    import bpy
    from mathutils import Matrix

    batches = (371, 380, 389, 394, 401)
    if len(skeleton.names) != batches[-1]:
        raise SystemExit(f"The skeleton has {len(skeleton.names)} bones, the batches end at {batches[-1]}: the game's skeleton changed.")
    world = skeleton.world(skeleton.rest)
    # Unreal's (x, y, z) is Blender's (x, -y, z). The scene's unit is the centimetre, so the FBX carries no scale.
    mirror = numpy.diag([1.0, -1.0, 1.0, 1.0])
    for number, count in enumerate(batches, start=1):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        scene = bpy.context.scene
        scene.unit_settings.system = "METRIC"
        scene.unit_settings.scale_length = 0.01
        # Unreal's importer drops a root node of this name, which Blender's exporter puts over the bones.
        armature = bpy.data.objects.new("Armature", bpy.data.armatures.new("Armature"))
        scene.collection.objects.link(armature)
        bpy.context.view_layer.objects.active = armature
        bpy.ops.object.mode_set(mode="EDIT")
        made = []
        # In the skeleton's order, so a parent's children are walked in it.
        for bone in range(count):
            edit = armature.data.edit_bones.new(skeleton.names[bone])
            edit.head, edit.tail = (0.0, 0.0, 0.0), (0.0, 1.0, 0.0)
            matrix = mirror @ world[bone] @ mirror
            # A bone's rest carries no scale: the keys bring it.
            matrix[:3, :3] /= numpy.linalg.norm(matrix[:3, :3], axis=0, keepdims=True)
            edit.matrix = Matrix(matrix.tolist())
            edit.length = 1.0
            if skeleton.parents[bone] >= 0:
                edit.parent = made[skeleton.parents[bone]]
            edit.use_connect = False
            made.append(edit)
        bpy.ops.object.mode_set(mode="OBJECT")
        mesh = bpy.data.meshes.new("Stand")
        mesh.from_pydata([(-5.0, 0.0, 0.0), (5.0, 0.0, 0.0), (0.0, 0.0, 10.0)], [], [(0, 1, 2)])
        stand = bpy.data.objects.new("Stand", mesh)
        scene.collection.objects.link(stand)
        stand.vertex_groups.new(name=skeleton.names[0]).add([0, 1, 2], 1.0, "REPLACE")
        stand.parent = armature
        stand.modifiers.new("Armature", "ARMATURE").object = armature
        path = os.path.join(OUT, f"SKEL_HumanoidSkeleton_{number}.fbx")
        bpy.ops.export_scene.fbx(filepath=path, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False, use_armature_deform_only=False,
                                 primary_bone_axis="Y", secondary_bone_axis="X", bake_anim=False, apply_unit_scale=True,
                                 apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE")
        print(f"{path}: {count} bones")


def comfort(body):
    # --comfort: for each face of the reel and turn of the left wrist, the wrist's bend and the arm's reach over a turn.
    global REEL_FACE, REEL_WRIST
    for REEL_FACE in (1, -1):
        for REEL_WRIST in range(-180, 180, 15):
            bends, reaches, twists = [], [], []
            try:
                for step in range(8):
                    report = {}
                    body.solve(dict(reel(step / 16.0), name="comfort"), report)
                    bends.append(report["l"]["wrist_bend"])
                    reaches.append(report["l"]["reach"])
                    twists.append(report["l"]["wrist_twist"])
                print(f"face {REEL_FACE:+d} wrist turn {REEL_WRIST:4d}: bend up to {max(bends):5.1f}, twist {min(twists):6.1f} to {max(twists):6.1f}, reach up to {max(reaches):.2f}")
            except SystemExit as error:
                print(f"face {REEL_FACE:+d} wrist turn {REEL_WRIST:4d}: {error}")


if "--comfort" in ARGS:
    comfort(body)
    raise SystemExit(0)
if "--sweep" in ARGS:
    # --sweep: for each key pose, the wrists' bend for other rod rolls, elbows and left wrist turns.
    for name in ("HOLD", "FIGHT", "FIGHT_LEFT", "FIGHT_RIGHT", "BACK", "RELEASE", "FOLLOW"):
        base = globals()[name]
        rows = []
        for roll in range(-60, 61, 15):
            for elbow in range(10, 91, 20):
                report = {}
                try:
                    body.solve(moved(base, name=name, rod_roll=float(roll), elbow_r=float(elbow)), report)
                except SystemExit:
                    continue
                if "r" in report:
                    rows.append((report["r"]["wrist_bend"], roll, elbow, report["r"]["reach"], report["r"]["elbow"]))
        print(name, "right: " + "; ".join(f"roll {roll} elbow {elbow}: bend {bend:.0f} reach {reach:.2f} elbow at {at}" for bend, roll, elbow, reach, at in sorted(rows, key=lambda r: r[0])[:6]))
        rows = []
        for turn in range(-60, 61, 15):
            for elbow in range(10, 91, 20):
                report = {}
                try:
                    body.solve(moved(base, name=name, left_wrist=float(turn), elbow_l=float(elbow)), report)
                except SystemExit:
                    continue
                if "l" in report:
                    rows.append((report["l"]["wrist_bend"], turn, elbow, report["l"]["reach"], report["l"]["elbow"]))
        print(name, "left: " + "; ".join(f"wrist {turn} elbow {elbow}: bend {bend:.0f} reach {reach:.2f} elbow at {at}" for bend, turn, elbow, reach, at in sorted(rows, key=lambda r: r[0])[:6]))
    raise SystemExit(0)
LEFT_ARM = set(skeleton.under("clavicle_l")) | {skeleton.index[bone] for bone in ("clavicle_pec_l", "spine_04_latissimus_l")}
made = {}
for name, animation in ANIMATIONS.items():
    if ONLY and name not in ONLY:
        continue
    local, reports = keyed(body, name, animation)
    made[name] = (animation, local, describe(body, name, local, reports))
joins(made)
write(skeleton, body, made)
if "--no-skeleton" not in ARGS:
    write_skeletons(skeleton)
