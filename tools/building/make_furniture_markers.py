"""Where the game docks a character on each piece of furniture: the furniture markers of its mesh, as the Construction Set
shows them. Each FURN of the masters names a model; the model is read out of the shipped mesh archives, and its FRN extra
data (BSFurnitureMarker) holds the positions: an offset in the mesh's units, a heading and the animation it is for.

The game's own frame is turned into the mode's as tools/building/make_house_shells.py does it, which stood right in game:
(x, y, z) is (x, -y, z) in Unreal's centimetres, and a heading in the game's radians is the same yaw in degrees. A marker
is written along its furniture's own axes, so the client stands it at the piece turned by the piece's yaw. Only the
markers the furniture uses (its MNAM) are written: the game docks no one at the others.

Usage: python -I tools/building/make_furniture_markers.py <OblivionRemastered/Content/Dev/ObvData/Data>
       src/CyrodiilRP.Server/Building/furniture-markers.json
"""
import json
import math
import struct
import sys
import zlib
from pathlib import Path

# The game's units to the centimetres the mode works in (a 128-unit cell side is a 182.857 cm tile).
CENTIMETRES_PER_UNIT = 100.0 / 70.0
# A marker's heading is in thousandths of a radian.
HEADING_PER_RADIAN = 1000.0
MASTERS = ["Oblivion.esm", "Knights.esp"]
ARCHIVES = ["Oblivion - Meshes.bsa", "DLCShiveringIsles - Meshes.bsa", "Knights.bsa"]


def fields_of(body):
    at, out = 0, {}
    while at + 6 <= len(body):
        kind = body[at:at + 4].decode("latin-1")
        (size,) = struct.unpack_from("<H", body, at + 4)
        out.setdefault(kind, body[at + 6:at + 6 + size])
        at += 6 + size
    return out


def read_furniture(path, load_index):
    data = path.read_bytes()
    found = {}

    def walk(start, end):
        at = start
        while at < end:
            kind = data[at:at + 4].decode("latin-1")
            size, flags, form = struct.unpack_from("<III", data, at + 4)
            if kind == "GRUP":
                walk(at + 20, at + size)
                at += size
                continue
            if kind == "FURN":
                body = data[at + 20:at + 20 + size]
                if flags & 0x00040000:
                    body = zlib.decompress(body[4:])
                f = fields_of(body)
                text = lambda k: f.get(k, b"").split(b"\0", 1)[0].decode("latin-1")
                active = struct.unpack_from("<I", f["MNAM"], 0)[0] if len(f.get("MNAM", b"")) >= 4 else 0
                # A record of a plugin's own forms carries the plugin's load index in its top byte
                full_form = (form & 0x00FFFFFF) | (load_index << 24) if (form >> 24) >= load_index else form
                found[full_form] = (text("EDID"), text("MODL").replace("\\", "/").lower(), active)
            at += 20 + size

    walk(0, len(data))
    return found


def read_bsa(path):
    data = path.read_bytes()
    magic, version, folders_at, archive_flags, folder_count, file_count, folder_names, file_names, _ = struct.unpack_from("<4sIIIIIIII", data, 0)
    assert magic == b"BSA\0" and version == 103, (path, magic, version)
    compressed_default = bool(archive_flags & 0x4)
    at = folders_at
    folders = []
    for _ in range(folder_count):
        _, count, offset = struct.unpack_from("<QII", data, at)
        folders.append(count)
        at += 16
    entries = []
    for count in folders:
        length = data[at]
        name = data[at + 1:at + length].decode("latin-1").rstrip("\0")
        at += 1 + length
        for _ in range(count):
            _, size, offset = struct.unpack_from("<QII", data, at)
            entries.append((name, size, offset))
            at += 16
    names = data[at:at + file_names].split(b"\0")
    files = {}
    for (folder, size, offset), name in zip(entries, names):
        files[f"{folder}/{name.decode('latin-1')}".replace("\\", "/").lower()] = (size, offset)

    def read(key):
        size, offset = files[key]
        compressed = compressed_default != bool(size & 0x40000000)
        size &= 0x3FFFFFFF
        blob = data[offset:offset + size]
        return zlib.decompress(blob[4:]) if compressed else blob

    return files, read


def markers_of(nif):
    # In these meshes (NIF 20.0.0.5) an extra data block's name is a length and its characters; the furniture marker's
    # is "FRN", then a count and that many positions: an offset, an orientation, two position refs.
    at = nif.find(b"\x03\x00\x00\x00FRN")
    if at < 0:
        return None
    at += 7
    (count,) = struct.unpack_from("<I", nif, at)
    if not 0 < count <= 16:
        raise ValueError(f"FRN with {count} positions")
    at += 4
    out = []
    for _ in range(count):
        x, y, z, orientation, ref1, ref2 = struct.unpack_from("<fffHBB", nif, at)
        out.append((x, y, z, orientation, ref1, ref2))
        at += 16
    return out


def main():
    data_dir, out_path = Path(sys.argv[1]), Path(sys.argv[2])
    furniture = {}
    for index, master in enumerate(MASTERS):
        furniture.update(read_furniture(data_dir / master, index))
    archives = [read_bsa(data_dir / name) for name in ARCHIVES]
    table, missing, without = {}, [], []
    for form, (edid, model, active) in sorted(furniture.items()):
        key = "meshes/" + model
        reader = next((read for files, read in archives if key in files), None)
        if reader is None:
            missing.append((form, edid, model))
            continue
        markers = markers_of(reader(key))
        if not markers:
            without.append((form, edid, model))
            continue
        used = [
            {
                "x": round(x * CENTIMETRES_PER_UNIT, 1),
                "y": round(-y * CENTIMETRES_PER_UNIT, 1),
                "z": round(z * CENTIMETRES_PER_UNIT, 1),
                "yaw": round(math.degrees(orientation / HEADING_PER_RADIAN), 1),
                "kind": ref1,
            }
            for index, (x, y, z, orientation, ref1, ref2) in enumerate(markers)
            if active & (1 << index)
        ]
        if used:
            table[f"{form:08X}"] = {"editorId": edid, "markers": used}
    lines = [f'  "{form}": {json.dumps(entry, separators=(", ", ": "))}' for form, entry in table.items()]
    out_path.write_bytes(("{\n" + ",\n".join(lines) + "\n}\n").encode())
    print(f"{len(table)} furniture with markers, {len(without)} without, {len(missing)} models not found", file=sys.stderr)
    for row in missing[:10]:
        print("missing", row, file=sys.stderr)


main()
