import { describe, expect, it } from "vitest";
import { keyGroups, legendOf } from "../architect/legend.js";
import en from "../../locales/en/ui.architect.json";
import pl from "../../locales/pl/ui.architect.json";

const MODES = [
  { building: true, editing: false, playerView: false, lookingAround: false, canTurnFront: true },
  { building: true, editing: true, playerView: false, lookingAround: false, canTurnFront: false },
  { building: true, editing: false, playerView: true, lookingAround: false, canTurnFront: false },
  { building: true, editing: false, playerView: false, lookingAround: true, canTurnFront: false },
  { building: false, editing: false, playerView: false, lookingAround: false, canTurnFront: false },
];

describe("the architect's key legend", () => {
  it("names every key it shows in both languages, the mouse's too", () => {
    for (const mode of MODES) {
      for (const entry of legendOf(mode)) {
        for (const texts of [en, pl]) {
          expect(texts[`ui.architect.legend.${entry.text}`]).toBeTruthy();
          for (const key of keyGroups(entry.keys).flat().filter((each) => each.startsWith("mouse"))) {
            expect(texts[`ui.architect.legend.${key.replace("-", "_")}`]).toBeTruthy();
          }
        }
      }
    }
  });

  it("shows the plot's keys while building, the front's to the staff, and the picked piece's alone while one is picked", () => {
    const texts = (mode) => legendOf(mode).map((entry) => entry.text);
    expect(texts(MODES[0])).toEqual(expect.arrayContaining(["move_view", "pieces", "undo", "front", "leave"]));
    expect(texts({ ...MODES[0], canTurnFront: false })).not.toContain("front");
    expect(texts(MODES[1])).toContain("let_go");
    expect(texts(MODES[1])).not.toContain("pieces");
    expect(texts(MODES[2])).toEqual(["pick_crosshair", "pieces", "hide", "plot_view"]);
    expect(texts(MODES[3])).toContain("orbit");
    expect(texts(MODES[4])).toEqual(["move_view", "turn_view", "zoom", "hide"]);
  });

  it("splits alternatives by spaces and held keys by plus", () => {
    expect(keyGroups("Z+W Z+S")).toEqual([["Z", "W"], ["Z", "S"]]);
    expect(keyGroups("Ctrl+mouse-left")).toEqual([["Ctrl", "mouse-left"]]);
  });
});
