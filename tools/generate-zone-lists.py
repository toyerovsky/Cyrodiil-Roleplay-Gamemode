"""Write the game's leveled creature lists the zones roll, from a local CC0 catalog export (loot.json.gz)."""

import argparse
import gzip
import json
from pathlib import Path
import re


ROOT = Path(__file__).resolve().parents[1]
CONFIG = ROOT / "src/CyrodiilRP.Server/config.json"
LISTS = ROOT / "src/CyrodiilRP.Server/Zones/game-lists.json"
LEVELED_CREATURES = "LVLC"
ENTRY_KINDS = {"CREA": "creature", "NPC_": "npc", LEVELED_CREATURES: "list"}
ALL_LEVELS = "calculate from all levels"
EACH_COUNT = "calculate for each item"
# Form ids of the FF file never belong to a game file: the mode's own lists (ZoneOwnList.FirstId).
FIRST_OWN_ID = 0xFF000000


def read_config(path):
    text = path.read_bytes().decode("utf-8-sig")
    return json.loads(re.sub(r"^\s*//.*$", "", text, flags=re.MULTILINE))


def is_own(form):
    return int(form, 16) >= FIRST_OWN_ID


def roots(zones):
    """The game lists the zones send a spawner to: swap targets, the refill list and what the own lists nest."""
    found = {swap["to"].upper() for swap in zones.get("lists", [])}
    refill = zones.get("refill", {})
    if refill.get("tries", 0) > 0:
        found.add(refill["list"].upper())
    for own in zones.get("ownLists", []):
        found.update(entry["form"].upper() for entry in own["entries"] if entry.get("list", False))
    return sorted(form for form in found if not is_own(form))


def game_lists(catalog, wanted):
    """The wanted lists and every list they nest, in the shape of ZoneCreatureList."""
    records = {record["formId"].upper(): record for record in catalog if record["recordType"] == LEVELED_CREATURES}
    result = {}
    open_forms = list(wanted)
    while open_forms:
        form = open_forms.pop()
        if form in result:
            continue
        if form not in records:
            raise ValueError(f"leveled creature list {form} is not in the catalog")
        record = records[form]
        if record.get("creatureTemplate"):
            raise ValueError(f"{record['editorId']} has a creature template, which the server's lists do not carry yet")
        entries = []
        for entry in record["entries"]:
            kind = ENTRY_KINDS[entry["recordType"]]
            entry_form = entry["form"]["formId"].upper()
            entries.append({"level": entry["level"], "count": entry["count"], "form": entry_form, "kind": kind,
                            "name": entry.get("name") or entry.get("editorId")})
            if kind == "list":
                open_forms.append(entry_form)
        result[form] = {
            "id": form,
            "editorId": record["editorId"],
            "chanceNone": record["chanceNone"],
            "allLevels": ALL_LEVELS in record["flags"],
            "eachCount": EACH_COUNT in record["flags"],
            "entries": entries,
        }
    return [result[form] for form in sorted(result)]


def render(lists):
    return (json.dumps(lists, indent=2, ensure_ascii=False) + "\n").encode("utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("loot", type=Path, help="loot.json.gz of the OB:MP asset catalog")
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--check", action="store_true", help="fail when game-lists.json differs from the catalog")
    mode.add_argument("--write", action="store_true", help="write game-lists.json")
    arguments = parser.parse_args()

    with gzip.open(arguments.loot, "rt", encoding="utf-8") as stream:
        catalog = json.load(stream)["loot"]
    rendered = render(game_lists(catalog, roots(read_config(CONFIG)["zones"])))
    if arguments.write:
        LISTS.write_bytes(rendered)
        print(f"wrote {LISTS.relative_to(ROOT)}")
    elif not LISTS.exists() or LISTS.read_bytes() != rendered:
        raise SystemExit(f"{LISTS.relative_to(ROOT)} differs from the catalog: run with --write")
    else:
        print("game-lists.json matches the catalog")


if __name__ == "__main__":
    main()
