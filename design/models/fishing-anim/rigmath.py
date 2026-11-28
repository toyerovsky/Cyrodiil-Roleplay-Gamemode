# Shared by this folder's scripts: quaternions (x y z w) and transforms as Unreal has them, fit_rig.py's models.
import math

import numpy

IDENTITY = numpy.array([0.0, 0.0, 0.0, 1.0])


def quat_multiply(a, b):
    # b turned first, then a.
    ax, ay, az, aw = a[..., 0], a[..., 1], a[..., 2], a[..., 3]
    bx, by, bz, bw = b[..., 0], b[..., 1], b[..., 2], b[..., 3]
    return numpy.stack([aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx,
                        aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz], axis=-1)


def quat_inverse(q):
    return q * numpy.array([-1.0, -1.0, -1.0, 1.0])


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


def matrix_quat(m):
    # One rotation matrix to a quaternion.
    trace = m[0, 0] + m[1, 1] + m[2, 2]
    if trace > 0:
        s = math.sqrt(trace + 1.0) * 2
        q = [(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, 0.25 * s]
    elif m[0, 0] > m[1, 1] and m[0, 0] > m[2, 2]:
        s = math.sqrt(1.0 + m[0, 0] - m[1, 1] - m[2, 2]) * 2
        q = [0.25 * s, (m[0, 1] + m[1, 0]) / s, (m[0, 2] + m[2, 0]) / s, (m[2, 1] - m[1, 2]) / s]
    elif m[1, 1] > m[2, 2]:
        s = math.sqrt(1.0 + m[1, 1] - m[0, 0] - m[2, 2]) * 2
        q = [(m[0, 1] + m[1, 0]) / s, 0.25 * s, (m[1, 2] + m[2, 1]) / s, (m[0, 2] - m[2, 0]) / s]
    else:
        s = math.sqrt(1.0 + m[2, 2] - m[0, 0] - m[1, 1]) * 2
        q = [(m[0, 2] + m[2, 0]) / s, (m[1, 2] + m[2, 1]) / s, 0.25 * s, (m[1, 0] - m[0, 1]) / s]
    q = numpy.array(q)
    return q / numpy.linalg.norm(q)


def rotation_vector(q):
    # (..., 4) to (..., 3): the axis times the angle in radians, the short way round.
    q = q * numpy.where(q[..., 3:] < 0, -1.0, 1.0)
    half = numpy.arccos(numpy.clip(q[..., 3], -1.0, 1.0))
    s = numpy.sin(half)
    return q[..., :3] / numpy.where(s < 1e-9, 1.0, s)[..., None] * (2 * half)[..., None]


def vector_quat(v):
    # (..., 3) to (..., 4).
    angle = numpy.linalg.norm(v, axis=-1)
    safe = numpy.where(angle < 1e-12, 1.0, angle)
    return numpy.concatenate([v / safe[..., None] * numpy.sin(angle / 2)[..., None], numpy.cos(angle / 2)[..., None]], axis=-1)


def axis_quat(axis, degrees):
    return vector_quat(numpy.asarray(axis, dtype=float) / numpy.linalg.norm(axis) * math.radians(degrees))


def slerp(a, b, share):
    if a @ b < 0:
        b = -b
    return quat_multiply(a, vector_quat(rotation_vector(quat_multiply(quat_inverse(a), b)) * share))


def compose(local):
    m = numpy.zeros(local.shape[:-1] + (4, 4))
    m[..., :3, :3] = quat_matrix(local[..., :4]) * local[..., None, 7:]
    m[..., :3, 3] = local[..., 4:7]
    m[..., 3, 3] = 1.0
    return m


def unit(v):
    return numpy.asarray(v, dtype=float) / numpy.linalg.norm(v)


def shortest_arc(a, b):
    # The rotation matrix that turns unit vector a onto unit vector b the short way.
    axis = numpy.cross(a, b)
    s, c = numpy.linalg.norm(axis), float(a @ b)
    if s < 1e-9:
        if c > 0:
            return numpy.eye(3)
        other = unit(numpy.cross(a, [1.0, 0.0, 0.0]) if abs(a[0]) < 0.9 else numpy.cross(a, [0.0, 1.0, 0.0]))
        return 2 * numpy.outer(other, other) - numpy.eye(3)
    return quat_matrix(vector_quat(axis / s * math.atan2(s, c)))


# --- the helper bones' models ----------------------------------------------------------------------------------------

def features(delta):
    # A driving bone's rotation from its reference pose: twist about its length (X) and the swing's two parts, radians.
    delta = delta * numpy.where(delta[..., 3:] < 0, -1.0, 1.0)
    twist = 2 * numpy.arctan2(delta[..., 0], delta[..., 3])
    untwist = numpy.stack([-numpy.sin(twist / 2), numpy.zeros_like(twist), numpy.zeros_like(twist), numpy.cos(twist / 2)], axis=-1)
    swing = rotation_vector(quat_multiply(delta, untwist))
    return numpy.stack([twist, swing[..., 1], swing[..., 2]], axis=-1)


def powers(count, degree):
    # The exponents of every product of `count` features up to `degree`, the constant first.
    found = [()]
    for _ in range(degree):
        found += [chosen + (feature,) for chosen in found for feature in range(count) if not chosen or feature >= chosen[-1]]
    return sorted(set(found), key=lambda chosen: (len(chosen), chosen))


def terms(feature_rows, degree):
    # (N, count) to (N, terms): every product of the features up to `degree`.
    return numpy.stack([numpy.prod(feature_rows[:, list(chosen)], axis=1) if chosen else numpy.ones(len(feature_rows))
                        for chosen in powers(feature_rows.shape[1], degree)], axis=1)


def helper_values(outputs, rest):
    # A model's outputs (N, 9: rotation vector, translation, scale, all from the reference pose) as transforms (N, 10).
    rotation = quat_multiply(rest[None, :4], vector_quat(outputs[:, :3]))
    return numpy.concatenate([rotation, rest[None, 4:7] + outputs[:, 3:6], rest[None, 7:] + outputs[:, 6:9]], axis=1)


def helper_outputs(values, rest):
    # The other way: local transforms (N, 10) as what a model is fitted to (N, 9).
    rotation = rotation_vector(quat_multiply(quat_inverse(rest[None, :4]), values[:, :4]))
    return numpy.concatenate([rotation, values[:, 4:7] - rest[None, 4:7], values[:, 7:] - rest[None, 7:]], axis=1)


class Rig:
    # fit_rig.py's table: a helper bone's drivers and a polynomial of their features, held to the range the game has.
    def __init__(self, path):
        table = numpy.load(path, allow_pickle=False)
        self.helpers = {key.split(":", 1)[1]: [str(name) for name in table[key]] for key in table.files if key.startswith("drivers:")}
        self.models = {helper: (int(table[f"degree:{helper}"]), table[f"weights:{helper}"], table[f"low:{helper}"], table[f"high:{helper}"])
                       for helper in self.helpers}

    def solve(self, helper, driver_deltas, rest):
        # driver_deltas: one (N, 4) array a driving bone, its rotations from the reference pose. Returns (N, 10).
        degree, weights, low, high = self.models[helper]
        rows = numpy.clip(numpy.concatenate([features(delta) for delta in driver_deltas], axis=1), low, high)
        return helper_values(terms(rows, degree) @ weights, rest)
