import importlib.util
from pathlib import Path
import unittest


SPEC = importlib.util.spec_from_file_location("generate_zone_lists", Path(__file__).with_name("generate-zone-lists.py"))
generator = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(generator)


def record(form, editor, entries, flags=(), template=None):
    return {"formId": form, "editorId": editor, "recordType": "LVLC", "chanceNone": 25, "flags": list(flags),
            "creatureTemplate": template, "entries": entries}


def entry(kind, form, level=1, name=None):
    return {"level": level, "count": 1, "form": {"formId": form}, "recordType": kind, "editorId": f"Editor{form}", "name": name}


CATALOG = [
    record("000000A1", "Outer", [entry("CREA", "00000C01", 3, "Troll"), entry("LVLC", "000000a2", 5)], ["calculate from all levels"]),
    record("000000A2", "Inner", [entry("NPC_", "00000C02")], ["calculate for each item"]),
    record("000000A3", "Unused", [entry("CREA", "00000C03")]),
    {"formId": "000000A4", "recordType": "LVLI"},
]


class GenerateZoneListsTests(unittest.TestCase):
    def test_roots_are_swap_targets_the_refill_list_and_nested_game_lists(self):
        zones = {
            "lists": [{"to": "000000a1"}],
            "refill": {"list": "000000A2", "tries": 3},
            "ownLists": [{"id": "FF000001", "entries": [
                {"form": "000000A3", "list": True}, {"form": "00000C01"}, {"form": "FF000002", "list": True}]}],
        }
        self.assertEqual(["000000A1", "000000A2", "000000A3"], generator.roots(zones))

    def test_a_refill_without_tries_names_no_list(self):
        self.assertEqual([], generator.roots({"refill": {"list": "000000A2", "tries": 0}}))

    def test_a_list_brings_the_lists_it_nests(self):
        lists = generator.game_lists(CATALOG, ["000000A1"])
        self.assertEqual(["000000A1", "000000A2"], [one["id"] for one in lists])
        outer, inner = lists
        self.assertEqual((25, True, False), (outer["chanceNone"], outer["allLevels"], outer["eachCount"]))
        self.assertEqual((False, True), (inner["allLevels"], inner["eachCount"]))
        self.assertEqual(
            [{"level": 3, "count": 1, "form": "00000C01", "kind": "creature", "name": "Troll"},
             {"level": 5, "count": 1, "form": "000000A2", "kind": "list", "name": "Editor000000a2"}],
            outer["entries"])
        self.assertEqual("npc", inner["entries"][0]["kind"])

    def test_a_list_the_catalog_lacks_is_refused(self):
        with self.assertRaises(ValueError):
            generator.game_lists(CATALOG, ["000000FF"])

    def test_a_list_with_a_creature_template_is_refused(self):
        with self.assertRaises(ValueError):
            generator.game_lists([record("000000A5", "Templated", [], template={"formId": "00000C09"})], ["000000A5"])

    def test_the_file_ends_with_one_line_feed(self):
        rendered = generator.render([{"id": "000000A1"}])
        self.assertTrue(rendered.endswith(b"}\n]\n"))
        self.assertNotIn(b"\r", rendered)


if __name__ == "__main__":
    unittest.main()
