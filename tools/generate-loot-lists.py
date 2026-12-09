"""Write the game's leveled item lists a loot line may roll, from a local CC0 catalog export (loot.json.gz)."""

import argparse
import gzip
import json
from pathlib import Path
import re


ROOT = Path(__file__).resolve().parents[1]
LISTS = ROOT / "src/CyrodiilRP.Server/Goodies/loot-lists.json"
LEVELED_ITEMS = "LVLI"
# The game's loot lists: what its chests, corpses and merchants roll.
ROOT_NAME = re.compile(r"^LL[01]Loot")
ALL_LEVELS = "calculate from all levels"


def loot_lists(catalog):
    """Every loot list and every list they nest, in the shape of LootList."""
    records = {record["editorId"]: record for record in catalog if record["recordType"] == LEVELED_ITEMS}
    result = {}
    open_names = [name for name in records if ROOT_NAME.match(name)]
    while open_names:
        name = open_names.pop()
        if name in result:
            continue
        if name not in records:
            raise ValueError(f"leveled item list {name} is not in the catalog")
        record = records[name]
        entries = []
        for entry in record["entries"]:
            nested = entry["recordType"] == LEVELED_ITEMS
            entries.append({"level": entry["level"], "count": entry["count"], "kind": "list" if nested else "item",
                            "form": entry["editorId"]})
            if nested:
                open_names.append(entry["editorId"])
        result[name] = {
            "editorId": name,
            "chanceNone": record["chanceNone"],
            "allLevels": ALL_LEVELS in record["flags"],
            "entries": entries,
        }
    return [result[name] for name in sorted(result)]


def render(lists):
    lines = ["["]
    for index, loot_list in enumerate(lists):
        head = {key: value for key, value in loot_list.items() if key != "entries"}
        lines.append("  " + json.dumps(head, ensure_ascii=False)[:-1] + ', "entries": [')
        entries = loot_list["entries"]
        for at, entry in enumerate(entries):
            lines.append("    " + json.dumps(entry, ensure_ascii=False) + ("," if at < len(entries) - 1 else ""))
        lines.append("  ]}" + ("," if index < len(lists) - 1 else ""))
    lines.append("]")
    return ("\n".join(lines) + "\n").encode("utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("loot", type=Path, help="loot.json.gz of the OB:MP asset catalog")
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--check", action="store_true", help="fail when loot-lists.json differs from the catalog")
    mode.add_argument("--write", action="store_true", help="write loot-lists.json")
    arguments = parser.parse_args()

    with gzip.open(arguments.loot, "rt", encoding="utf-8") as stream:
        catalog = json.load(stream)["loot"]
    rendered = render(loot_lists(catalog))
    if arguments.write:
        LISTS.write_bytes(rendered)
        print(f"wrote {LISTS.relative_to(ROOT)}")
    elif not LISTS.exists() or LISTS.read_bytes() != rendered:
        raise SystemExit(f"{LISTS.relative_to(ROOT)} differs from the catalog: run with --write")
    else:
        print("loot-lists.json matches the catalog")


if __name__ == "__main__":
    main()
