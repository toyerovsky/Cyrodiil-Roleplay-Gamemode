"""Write the race and sex of the people the game's leveled lists roll, from a local CC0 catalog export."""

import argparse
import gzip
import json
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
PEOPLE = ROOT / "src/CyrodiilRP.Server/Zones/game-people.json"
LEVELED_CREATURES = "LVLC"
PERSON = "NPC_"
FEMALE = "female"


def people(loot, npcs):
    """Everyone a leveled creature list holds, in the shape of ZonePerson."""
    known = {npc["formId"].upper(): npc for npc in npcs}
    rolled = {entry["form"]["formId"].upper() for record in loot if record["recordType"] == LEVELED_CREATURES
              for entry in record["entries"] if entry["recordType"] == PERSON}
    missing = sorted(rolled - known.keys())
    if missing:
        raise ValueError(f"people of the leveled lists are not in the catalog: {', '.join(missing)}")
    return [{"form": form, "race": known[form]["race"]["editorId"], "female": known[form]["sex"] == FEMALE,
             "name": known[form]["editorId"]} for form in sorted(rolled)]


def render(entries):
    lines = ",\n".join(" " + json.dumps(entry, ensure_ascii=False) for entry in entries)
    return ("[\n" + lines + "\n]\n").encode("utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("loot", type=Path, help="loot.json.gz of the OB:MP asset catalog")
    parser.add_argument("npcs", type=Path, help="npcs.json.gz of the OB:MP asset catalog")
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--check", action="store_true", help="fail when game-people.json differs from the catalog")
    mode.add_argument("--write", action="store_true", help="write game-people.json")
    arguments = parser.parse_args()

    with gzip.open(arguments.loot, "rt", encoding="utf-8") as stream:
        loot = json.load(stream)["loot"]
    with gzip.open(arguments.npcs, "rt", encoding="utf-8") as stream:
        npcs = json.load(stream)["npcs"]
    rendered = render(people(loot, npcs))
    if arguments.write:
        PEOPLE.write_bytes(rendered)
        print(f"wrote {PEOPLE.relative_to(ROOT)}")
    elif not PEOPLE.exists() or PEOPLE.read_bytes() != rendered:
        raise SystemExit(f"{PEOPLE.relative_to(ROOT)} differs from the catalog: run with --write")
    else:
        print("game-people.json matches the catalog")


if __name__ == "__main__":
    main()
