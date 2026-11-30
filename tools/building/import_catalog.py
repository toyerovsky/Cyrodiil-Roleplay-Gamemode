"""Writes src/CyrodiilRP.Server/Building/props.json: every prop of the OB:MP asset catalog the game draws, as architect
mode's search lists them. The catalog is the team's (https://catalog.obmp.readym.io, CC0), read from its download of all
props, catalog.json.gz, a file or its address. The server never asks the site: run this again for a newer game build.

Usage: python -I tools/building/import_catalog.py [catalog.json.gz or its URL] src/CyrodiilRP.Server/Building/props.json
"""
import gzip
import io
import json
import re
import sys
import urllib.request

DOWNLOAD = "https://catalog.obmp.readym.io/downloads/catalog.json.gz"
TYPES = {"STAT", "ACTI", "CONT", "DOOR", "FURN", "LIGH", "FLOR", "TREE"}
# The longest key a placed piece keeps (ColumnLengths.PieceKey), less the prefix CatalogueProps.KeyPrefix adds.
MOST_KEY = 64 - len("prop.")
WORD = re.compile(r"[A-Z]+(?=[A-Z][a-z])|[A-Z]?[a-z]+|[A-Z]+|\d+")


def read(source):
    if source.startswith("https://"):
        with urllib.request.urlopen(source) as response:
            data = response.read()
    else:
        with open(source, "rb") as file:
            data = file.read()
    return json.loads(gzip.GzipFile(fileobj=io.BytesIO(data)).read())


def title(prop):
    if prop.get("name"):
        return prop["name"]
    return " ".join(WORD.findall(prop["editorId"])) or prop["editorId"]


def size(bounds):
    return [round(high - low) for low, high in zip(bounds["min"], bounds["max"])]


# A light is placed as its form, whose blueprint draws its mesh, light and flame and whose TES record gives the light its
# colour: the catalog names the bare mesh when the form's blueprint takes it from a parent's variable.
LIGHT_FORMS = "/Game/Forms/worldobjects/light/"


def asset_of(prop):
    if prop["recordType"] == "LIGH" and not prop["asset"].startswith("/Game/Forms/"):
        return f"{LIGHT_FORMS}{prop['editorId']}.{prop['editorId']}"
    return prop["asset"]


def entry(prop):
    out = {
        "key": prop["slug"],
        "editorId": prop["editorId"],
        "name": title(prop),
        "form": prop["formId"],
        "plugin": prop["plugin"],
        "type": prop["recordType"],
        "asset": asset_of(prop),
        "category": "/".join(prop["category"]),
        "size": size(prop["mesh"]["bounds"]),
        "placements": prop["placements"]["count"],
        "picture": prop["thumbnail"],
        "keywords": prop.get("keywords") or [],
        "description": prop.get("description") or "",
        "script": (prop.get("details") or {}).get("script") or "",
    }
    if prop["recordType"] == "CONT":
        out["contents"] = prop["details"]["container"]["items"]
    return out


# A fire form is left out: the game shows it with a prefab of the remaster's, and its own 2006 effect draws plain squares.
def drawn(prop):
    return (prop.get("mesh") and not prop.get("noVisibleMesh") and not prop.get("effect")
            and prop["recordType"] in TYPES and prop.get("thumbnail"))


def main():
    source, target = (DOWNLOAD, sys.argv[1]) if len(sys.argv) == 2 else (sys.argv[1], sys.argv[2])
    catalog = read(source)
    props = sorted((entry(p) for p in catalog["props"] if drawn(p)), key=lambda p: p["key"])
    keys = [p["key"] for p in props]
    if len(set(keys)) != len(keys):
        sys.exit("two props share a key")
    longest = max(len(k) for k in keys)
    if longest > MOST_KEY:
        sys.exit(f"a key of {longest} letters is longer than a placed piece keeps")

    lines = [json.dumps(p, ensure_ascii=False, separators=(",", ":")) for p in props]
    head = {"game": catalog["game"]["steamBuild"], "generatedAt": catalog["generatedAt"]}
    text = ("{" + json.dumps(head, separators=(",", ":"))[1:-1] + ',"props":[\n' + ",\n".join(lines) + "\n]}\n")
    with open(target, "wb") as file:
        file.write(text.encode("utf-8"))
    print(f"{len(props)} props of game build {head['game']} ({head['generatedAt']}), longest key {longest}")


if __name__ == "__main__":
    main()
