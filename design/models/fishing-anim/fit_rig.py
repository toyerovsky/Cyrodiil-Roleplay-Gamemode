# Learns from the game's sequences how its rig keys the arms' and shoulders' helper bones (twist, corrective and
# bulge bones) from the main bones, for make_fishing.py: the game bakes them into every sequence.
# usage: python -I fit_rig.py SKELETON_JSON UE_DIR OUT_NPZ     (needs numpy)
#   SKELETON_JSON  the game's SKEL_HumanoidSkeleton from UeExport `json` (research repo)
#   UE_DIR         UeExport `anims` output of many humanoid sequences (the research's out/catalog/animations/ue)
# Each helper is fitted as a polynomial of its driving bones' twist and swing (rigmath.features). Drivers and degree
# are chosen on sequences the fit has not seen, and the error there is printed.
import csv
import json
import os
import sys

import numpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import rigmath

SKELETON_JSON, UE_DIR, OUT = sys.argv[1:4]
# Every how many keys of a sequence a pose is taken, and how many sequences in a hundred are kept for the test.
EVERY, TESTED = 2, 15
RIDGE = 1e-4

SHOULDER = (("upperarm",), ("clavicle", "upperarm"))
ELBOW = (("lowerarm",), ("upperarm", "lowerarm"), ("lowerarm", "hand"))
WRIST = (("hand",), ("lowerarm", "hand"))
SIDE_DRIVERS = {
    "clavicle_out": SHOULDER, "clavicle_scap": SHOULDER, "clavicle_pec": SHOULDER, "spine_04_latissimus": SHOULDER,
    "upperarm_twist_01": SHOULDER, "upperarm_twistCor_01": SHOULDER, "upperarm_twist_02": SHOULDER, "upperarm_twistCor_02": SHOULDER,
    "upperarm_correctiveRoot": SHOULDER, "upperarm_bck": SHOULDER, "upperarm_fwd": SHOULDER, "upperarm_in": SHOULDER, "upperarm_out": SHOULDER,
    "upperarm_tricep": ELBOW, "upperarm_bicep": ELBOW,
    "lowerarm_correctiveRoot": ELBOW, "lowerarm_in": ELBOW, "lowerarm_out": ELBOW, "lowerarm_fwd": ELBOW, "lowerarm_bck": ELBOW,
    "lowerarm_twist_01": WRIST, "lowerarm_twist_02": WRIST, "wrist_inner": WRIST, "wrist_outer": WRIST,
}
MAIN = [f"{bone}_{side}" for side in "lr" for bone in ("clavicle", "upperarm", "lowerarm", "hand")]
DRIVERS = {f"{helper}_{side}": tuple(tuple(f"{bone}_{side}" for bone in choice) for choice in choices)
           for side in "lr" for helper, choices in SIDE_DRIVERS.items()}

with open(SKELETON_JSON, encoding="utf-8") as source:
    reference = next(export for export in json.load(source) if export["Type"] == "Skeleton")["ReferenceSkeleton"]
REST = {bone["Name"]: numpy.array([pose["Rotation"][k] for k in "XYZW"] + [pose["Translation"][k] for k in "XYZ"] + [pose["Scale3D"][k] for k in "XYZ"])
        for bone, pose in zip(reference["FinalRefBoneInfo"], reference["FinalRefBonePose"])}


def read_poses():
    with open(os.path.join(UE_DIR, "sequences.tsv"), encoding="utf-8") as listing:
        rows = [row for row in csv.DictReader(listing, delimiter="\t")
                if not row["error"] and not row["additive"] and row["skeleton"].endswith("SKEL_HumanoidSkeleton") and "/ThirdPerson/" in row["sequence"]]
    wanted = MAIN + list(DRIVERS)
    taken, groups = [], []
    for number, row in enumerate(rows):
        bones = row["bones"].split(",")
        if any(bone not in bones for bone in wanted):
            continue
        keys = int(row["keys"])
        data = numpy.fromfile(os.path.join(UE_DIR, row["anim"]), dtype="<f4").reshape(keys, len(bones), 10)
        picked = data[::EVERY][:, [bones.index(bone) for bone in wanted]].astype(numpy.float64)
        picked[..., :4] /= numpy.linalg.norm(picked[..., :4], axis=-1, keepdims=True)
        taken.append(picked)
        groups.append(numpy.full(len(picked), number))
    poses = numpy.concatenate(taken)
    print(f"{len(poses)} poses of {len(taken)} sequences")
    return {bone: poses[:, i] for i, bone in enumerate(wanted)}, numpy.concatenate(groups)


def errors(found, wanted):
    # Degrees, centimetres and scale each prediction (N, 9) is off by.
    return (numpy.degrees(numpy.linalg.norm(found[:, :3] - wanted[:, :3], axis=1)), numpy.linalg.norm(found[:, 3:6] - wanted[:, 3:6], axis=1),
            numpy.abs(found[:, 6:] - wanted[:, 6:]).max(axis=1))


def off(found, wanted):
    # The same as what nine in ten stay within: a few sequences key a helper by hand, which a mean would overcount.
    return tuple(numpy.percentile(error, 90) for error in errors(found, wanted))


def fit(products, wanted):
    # Least squares, fitted again without the twentieth of the poses it fits worst.
    kept = numpy.ones(len(products), dtype=bool)
    for _ in range(2):
        seen = products[kept]
        weights = numpy.linalg.solve(seen.T @ seen + RIDGE * len(seen) * numpy.eye(seen.shape[1]), seen.T @ wanted[kept])
        degrees, cm, scale = errors(products @ weights, wanted)
        score = degrees + 10 * cm + 100 * scale
        kept = score <= numpy.percentile(score, 95)
    return weights


poses, groups = read_poses()
tested = (groups * 7919) % 100 < TESTED
driven = {bone: rigmath.features(rigmath.quat_multiply(rigmath.quat_inverse(REST[bone][None, :4]), poses[bone][:, :4])) for bone in MAIN}
table = {}
for helper, choices in DRIVERS.items():
    wanted = rigmath.helper_outputs(poses[helper], REST[helper])
    tried = []
    for choice in choices:
        rows = numpy.concatenate([driven[bone] for bone in choice], axis=1)
        low, high = numpy.percentile(rows[~tested], 0.5, axis=0), numpy.percentile(rows[~tested], 99.5, axis=0)
        rows = numpy.clip(rows, low, high)
        for degree in (1, 2, 3) if len(choice) == 1 else (1, 2):
            products = rigmath.terms(rows, degree)
            weights = fit(products[~tested], wanted[~tested])
            degrees, cm, scale = off(products[tested] @ weights, wanted[tested])
            # One number to compare by: a degree counts as a millimetre and as a hundredth of scale.
            tried.append((degrees + 10 * cm + 100 * scale, len(choice), degree, choice, weights, low, high, degrees, cm, scale))
    best = min(score[0] for score in tried)
    # The simplest model within a twentieth of the best.
    score, _, degree, choice, weights, low, high, degrees, cm, scale = min((t for t in tried if t[0] <= best * 1.05 + 0.02), key=lambda t: (t[1], t[2]))
    still = off(numpy.zeros_like(wanted[tested]), wanted[tested])
    print(f"{helper:26s} follows {'+'.join(choice):22s} degree {degree}: nine unseen poses in ten within {degrees:5.2f} degrees, {cm:5.3f} cm, {scale:6.4f} scale"
          f"   (left in the reference pose: {still[0]:5.1f} degrees, {still[1]:5.2f} cm, {still[2]:6.4f})")
    table[f"drivers:{helper}"] = numpy.array(choice)
    table[f"degree:{helper}"] = numpy.array(degree)
    table[f"weights:{helper}"] = weights
    table[f"low:{helper}"] = low
    table[f"high:{helper}"] = high
numpy.savez_compressed(OUT, **table)
print(f"{OUT}: {len(DRIVERS)} helpers from {len(groups)} poses")
