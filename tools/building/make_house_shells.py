"""Writes src/CyrodiilRP.Server/ShippedHouseShells.cs: for each building of the game that has a door into an interior, the
shell of that interior (the house's own interior meshes, its walls and floors without furniture), so a plot's home is the
inside of the house standing nearest its door. The building is the static nearest to an interior's first town door in its
worldspace (within 12 m, clutter left out by its name); of the interiors behind such doors the one with the most doors
in, then whose first room holds the most shell meshes the asset catalog has, is kept. Each mesh stands where it stands
from the spot the first town door puts the player, in Unreal's centimetres and yaw. The doorways are the doors of every
interior built on the same main shell mesh, each with where one arrives by it and where its town door stands on the
building, so a home is entered by the doorway on the side of the house its door stands.

Usage: python -I tools/building/make_house_shells.py <Oblivion.esm> <props.json> src/CyrodiilRP.Server/ShippedHouseShells.cs
(Oblivion.esm in OblivionRemastered/Content/Dev/ObvData/Data, props.json the server's asset catalog)
"""
import math
import re
import struct
import sys
import zlib

MOST_ROOMS = 4
MOST_DOOR_DISTANCE = 1200.0
GRID = 1024
# Statics that stand by a door but are no building
NOT_BUILDINGS = re.compile(r"(door|sign|rock|tree|fence|stair|step|lamp|barrel|crate|wall|road|banner|plant|bush|statue|well|cart|post|light|rug|blood|decal|sidewalk|marker|collision|landscape|flamenode|rope|plank|ivy|porch|firefly|log|leaves|table|rivet|window|tapestry)", re.I)

import json

data = open(sys.argv[1], "rb").read()
catalog = json.load(open(sys.argv[2], encoding="utf-8"))
catalog = {prop["key"] for prop in (catalog["props"] if isinstance(catalog, dict) else catalog)}
SHELL = re.compile(r"(interior|Int\d|Int0|Int[BT]\b|\dInt|IntB|IntT)", re.I)
CENTIMETRES_PER_UNIT = 100.0 / 70.0
# Clutter whose name has "Int" in it
NOT_SHELLS = re.compile(r"(robe|rug|painting|tapestry|banner|curtain|door)", re.I)

edids, cells, refs = {}, {}, {}


def fields_of(body):
    at, out = 0, {}
    while at + 6 <= len(body):
        kind = body[at:at + 4].decode("latin-1")
        (size,) = struct.unpack_from("<H", body, at + 4)
        out.setdefault(kind, body[at + 6:at + 6 + size])
        at += 6 + size
    return out


def text(f, key):
    return f.get(key, b"").split(b"\0", 1)[0].decode("latin-1")


def walk(start, end, cell, world):
    at = start
    while at < end:
        kind = data[at:at + 4].decode("latin-1")
        size, flags, form = struct.unpack_from("<III", data, at + 4)
        if kind == "GRUP":
            label, group = struct.unpack_from("<Ii", data, at + 8)
            walk(at + 20, at + size, label if group in (6, 8, 9, 10) else cell, label if group == 1 else world)
            at += size
            continue
        body = data[at + 20:at + 20 + size]
        if flags & 0x00040000:
            body = zlib.decompress(body[4:])
        if kind in ("STAT", "DOOR"):
            edids[form] = (kind, text(fields_of(body), "EDID"))
        elif kind == "CELL":
            f = fields_of(body)
            interior = "DATA" in f and (f["DATA"][0] & 1) and "XCLC" not in f
            cells[form] = dict(edid=text(f, "EDID"), name=text(f, "FULL"), interior=bool(interior), refs=0, people=0)
        elif kind in ("REFR", "ACHR", "ACRE") and cell is not None:
            f = fields_of(body)
            if cell in cells:
                cells[cell]["refs"] += 1
                if kind != "REFR":
                    cells[cell]["people"] += 1
            if kind == "REFR" and "NAME" in f and "DATA" in f:
                refs[form] = dict(base=struct.unpack_from("<I", f["NAME"], 0)[0], pos=struct.unpack_from("<3f", f["DATA"], 0),
                                  rot=struct.unpack_from("<3f", f["DATA"], 12), cell=cell, world=world,
                                  xtel=struct.unpack_from("<I6f", f["XTEL"], 0) if "XTEL" in f else None)
        at += 20 + size


walk(0, len(data), None, None)
is_interior = lambda cell: cell in cells and cells[cell]["interior"]

grid = {}
for form, ref in refs.items():
    if ref["cell"] in cells and not cells[ref["cell"]]["interior"] and edids.get(ref["base"], ("", ""))[0] == "STAT":
        grid.setdefault((ref["world"], int(ref["pos"][0] // GRID), int(ref["pos"][1] // GRID)), []).append(form)

# Doors inside leading to other rooms inside
inner = {}
for form, ref in refs.items():
    if ref["xtel"] and is_interior(ref["cell"]) and ref["xtel"][0] in refs and is_interior(refs[ref["xtel"][0]]["cell"]):
        inner.setdefault(ref["cell"], set()).add(refs[ref["xtel"][0]]["cell"])


def rooms_of(cell):
    seen, queue = [cell], [cell]
    while queue:
        for next_cell in sorted(inner.get(queue.pop(0), ())):
            if next_cell not in seen:
                seen.append(next_cell)
                queue.append(next_cell)
    return seen


by_cell = {}
for form, ref in refs.items():
    by_cell.setdefault(ref["cell"], []).append(form)


def shells_of(cell):
    found = []
    for form in by_cell.get(cell, []):
        kind, name = edids.get(refs[form]["base"], ("", ""))
        if kind == "STAT" and SHELL.search(name) and not NOT_SHELLS.search(name) and name.lower() in catalog:
            found.append(form)
    return found


def nearest_building(door, name=None):
    """The nearest static to the door that is a building (of that editor id, when given), as (name, ref), or None."""
    best, nearest = None, MOST_DOOR_DISTANCE
    x, y = int(door["pos"][0] // GRID), int(door["pos"][1] // GRID)
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            for other in grid.get((door["world"], x + dx, y + dy), []):
                other_name = edids[refs[other]["base"]][1]
                distance = math.dist(refs[other]["pos"][:2], door["pos"][:2])
                matches = other_name == name if name else not NOT_BUILDINGS.search(other_name) and not SHELL.search(other_name)
                if distance < nearest and matches:
                    best, nearest = (other_name, other), distance
    return best


# The doors from outside into each interior
doors_into = {}
for form, ref in refs.items():
    if ref["xtel"] and ref["cell"] in cells and not cells[ref["cell"]]["interior"] and ref["xtel"][0] in refs and is_interior(refs[ref["xtel"][0]]["cell"]):
        doors_into.setdefault(refs[ref["xtel"][0]]["cell"], []).append(form)
for cell in doors_into:
    doors_into[cell].sort()

buildings = {}
for entered, doors in doors_into.items():
    shells = shells_of(entered)
    found = nearest_building(refs[doors[0]])
    if found is None or not shells:
        continue
    # The interior using most of the building's doorways, then holding most of its shell, then with the fewest people
    candidate = (len(doors), len(shells), -cells[entered]["people"], entered, shells, found[1])
    if found[0] not in buildings or candidate[:3] > buildings[found[0]][:3]:
        buildings[found[0]] = candidate


# A building no door was found on gets the shell named after it (AnvilLCHouse01: AnvilLCHouse01Interior,
# FarmHouse01: FarmHouseInterior01, SkHouseLower01: SkHouseLowerInt01), placed as in an interior of the game that has it
def named_shells(building):
    stem, digits = re.match(r"^(.*?)(\d*)$", building).groups()
    return {(building + "Interior").lower(), (stem + "Interior" + digits).lower(), (stem + "Int" + digits).lower(), (building + "Int").lower()}


shell_cells = {}
for cell in sorted(doors_into):
    for shell in shells_of(cell):
        shell_cells.setdefault(edids[refs[shell]["base"]][1].lower(), cell)
named = 0
for building in sorted({name for kind, name in edids.values() if kind == "STAT" and name.lower() in catalog}):
    if building in buildings or SHELL.search(building):
        continue
    cell = next((shell_cells[name] for name in sorted(named_shells(building)) if name in shell_cells), None)
    if cell is None:
        continue
    instance = nearest_building(refs[doors_into[cell][0]], building)
    buildings[building] = (len(doors_into[cell]), len(shells_of(cell)), -cells[cell]["people"], cell, shells_of(cell), instance[1] if instance else None)
    named += 1
print(f"{named} buildings matched by the shell's name")


def to_unreal(offset):
    return (offset[0] * CENTIMETRES_PER_UNIT, -offset[1] * CENTIMETRES_PER_UNIT, offset[2] * CENTIMETRES_PER_UNIT)


def outside_of(door, building):
    """Where the town's door stands from the building, along the building's own axes, in Unreal's centimetres."""
    dx, dy, _ = to_unreal([door["pos"][i] - building["pos"][i] for i in range(3)])
    yaw = math.radians(math.degrees(building["rot"][2]))
    return (dx * math.cos(-yaw) - dy * math.sin(-yaw), dx * math.sin(-yaw) + dy * math.cos(-yaw))


def quote(value):
    return '"' + value.replace("\\", "\\\\").replace('"', '\\"') + '"'


# Where a point stands from a shell mesh, along the mesh's own axes, and back: the same mesh stands in many interiors, each
# using some of its doorways
def shell_local(point, shell):
    x, y, z = to_unreal([point[i] - refs[shell]["pos"][i] for i in range(3)])
    yaw = refs[shell]["rot"][2]
    return (x * math.cos(-yaw) - y * math.sin(-yaw), x * math.sin(-yaw) + y * math.cos(-yaw), z)


def from_shell(local, shell, base):
    yaw = refs[shell]["rot"][2]
    x = local[0] * math.cos(yaw) - local[1] * math.sin(yaw)
    y = local[0] * math.sin(yaw) + local[1] * math.cos(yaw)
    sx, sy, sz = to_unreal([refs[shell]["pos"][i] - base[i] for i in range(3)])
    return (x + sx, y + sy, local[2] + sz)


def main_shell(shells):
    return sorted(shells, key=lambda shell: edids[refs[shell]["base"]][1].lower())[0]


cells_with_shell = {}
for cell in sorted(doors_into):
    if shells_of(cell):
        cells_with_shell.setdefault(edids[refs[main_shell(shells_of(cell))]["base"]][1].lower(), []).append(cell)

# Doorways closer than this, in centimetres, are one
SAME_DOORWAY = 120.0

lines = []
for building, (_, _, _, entered, shells, instance) in sorted(buildings.items()):
    doors = doors_into[entered]
    base = refs[doors[0]]["xtel"][1:4]
    mine = main_shell(shells)
    # Every doorway of the shell's mesh any interior uses: (inside door, its yaw, arrival, heading, outside or None)
    found = []
    for other in [entered] + [cell for cell in cells_with_shell.get(edids[refs[mine]["base"]][1].lower(), []) if cell != entered]:
        theirs = main_shell(shells_of(other))
        turn = refs[mine]["rot"][2] - refs[theirs]["rot"][2]
        for town in doors_into[other]:
            xtel = refs[town]["xtel"]
            inside = refs[xtel[0]]
            at = from_shell(shell_local(inside["pos"], theirs), mine, base)
            if any(math.dist(at[:2], way[0][:2]) < SAME_DOORWAY for way in found):
                continue
            arrive = from_shell(shell_local(xtel[1:4], theirs), mine, base)
            holder = instance if other == entered else (nearest_building(refs[town]) or (None, None))[1]
            outside = outside_of(refs[town], refs[holder]) if holder else None
            found.append((at, math.degrees(inside["rot"][2] + turn), arrive, xtel[6] + turn, outside))
    pieces = []
    for shell in sorted(shells):
        ref = refs[shell]
        x, y, z = to_unreal([ref["pos"][i] - base[i] for i in range(3)])
        pieces.append(f"Piece({quote('prop.' + edids[ref['base']][1].lower())}, {x:.1f}f, {y:.1f}f, {z:.1f}f, {math.degrees(ref['rot'][2]):.1f}f)")
    ways = []
    for (dx, dy, dz), yaw, (ax, ay, az), heading, outside in found:
        heading = math.atan2(math.sin(heading), math.cos(heading))
        yaw = (yaw + 180.0) % 360.0 - 180.0
        outside_text = f"{outside[0]:.1f}f, {outside[1]:.1f}f" if outside else "float.NaN, float.NaN"
        ways.append(f"Way({dx:.1f}f, {dy:.1f}f, {dz:.1f}f, {yaw:.1f}f, {ax:.1f}f, {ay:.1f}f, {az:.1f}f, {heading:.3f}f, {outside_text})")
    name = cells[entered]["name"] or cells[entered]["edid"]
    lines.append(f"        Shell({quote(building)}, {quote(name)},\n            [{', '.join(ways)}],\n            [{', '.join(pieces)}]),")

source = f"""namespace CyrodiilRP.Server;

// The shell of the interior behind the town's doors of each building of the game that has one: the house's own interior
// meshes, walls and floors without furniture, each where it stands from the spot the first door puts the player (Unreal's
// centimetres and yaw), and each of its doors: where the interior's door stands, where one arrives by it and with what
// heading, and where the town's door into it stands on the building, along the building's own axes (NaN where the
// building was not found). Written by tools/building/make_house_shells.py from Oblivion.esm and the asset catalog.
internal static class ShippedHouseShells
{{
    private const string Door = "door.home-imperial";

    public static List<HouseShellSettings> All() =>
    [
{chr(10).join(lines)}
    ];

    private static HouseShellSettings Shell(string building, string name, List<HouseShellDoorSettings> doors, List<HomeStartSettings> pieces) =>
        new() {{ Buildings = [building], Name = name, Doors = doors, Pieces = pieces }};

    private static HouseShellDoorSettings Way(float x, float y, float z, float yaw, float arriveX, float arriveY, float arriveZ, float heading,
        float outsideX, float outsideY) =>
        new()
        {{
            Door = new HomeStartSettings {{ Piece = Door, X = x, Y = y, Z = z, Yaw = yaw }},
            ArriveX = arriveX,
            ArriveY = arriveY,
            ArriveZ = arriveZ,
            Heading = heading,
            OutsideX = outsideX,
            OutsideY = outsideY,
        }};

    private static HomeStartSettings Piece(string piece, float x, float y, float z, float yaw) => new() {{ Piece = piece, X = x, Y = y, Z = z, Yaw = yaw }};
}}
"""
open(sys.argv[3], "wb").write(source.encode())
print(f"{len(buildings)} buildings with a shell")
