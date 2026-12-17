import { flushPromises } from "@vue/test-utils";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import App from "../architect/App.vue";
import { createBridge } from "../architect/bridge.js";
import { mountPage } from "./readym.js";

const FORM = { kind: "Residential", price: 5000, weeklyTax: 100, heightMetres: 15, mostTiles: 64, mostGold: 1000000, mostHeightMetres: 100, tileCentimetres: 182.857 };
const PLOT = { id: 3, kind: "Residential", width: 12, depth: 8, heightMetres: 15, price: 5000, weeklyTax: 100, pieces: 4 };
const PIECES = [
  { key: "furniture.table", name: "Table", category: "Furniture", use: "Any" },
  { key: "light.chandelier", name: "Chandelier", category: "Lights", use: "Any" },
  { key: "prop.lcbed03l", name: "Bed", category: "Props", use: "Any" },
];
const ON_PLOT = [
  { id: 11, key: "light.chandelier", collides: true },
  { id: 12, key: "furniture.table", collides: true },
  { id: 13, key: "prop.lcbed03l", collides: false },
  { id: 14, key: "furniture.table", collides: true },
];

describe("the architect's pieces on the plot", () => {
  let game;
  let page;

  beforeEach(async () => {
    vi.stubGlobal("ResizeObserver", class { observe() {} disconnect() {} });
    ({ game, page } = await mountPage(App, createBridge));
    await game.emit("Pieces", JSON.stringify(PIECES), true);
    await game.emit("State", JSON.stringify({ tool: "Build", plot: PLOT, plots: [], kits: [], categories: ["Furniture", "Lights", "Props"], form: FORM }));
    await game.emit("PlotPieces", JSON.stringify(ON_PLOT));
  });

  afterEach(() => {
    page.unmount();
    vi.unstubAllGlobals();
  });

  const openList = async () => {
    await page.find('[data-action="plot-list"]').trigger("click");
    await flushPromises();
  };
  const rows = () => page.findAll("[data-list-piece]");
  const picks = () => game.readSent("ArchitectPickPieces").map(([ids]) => ids);

  it("starts over the plot with the catalogue shut, and opens it with Pieces", async () => {
    expect(page.find("[data-catalogue]").exists()).toBe(false);
    await page.find('[data-action="catalogue"]').trigger("click");
    expect(page.find("[data-catalogue]").exists()).toBe(true);
  });

  it("lists every piece of the plot by name, lights and props too, and narrows it by the words typed", async () => {
    await openList();

    expect(rows().map((row) => row.find(".architect__list-name").text())).toEqual(["Bed", "Chandelier", "Table", "Table"]);
    expect(page.find("[data-plot-list] .architect__setting-name").text()).toBe("Pieces on the plot: 4");
    await page.find('[data-field="list-filter"]').setValue("tab");
    expect(rows().map((row) => row.attributes("data-list-piece"))).toEqual(["12", "14"]);
    await page.find('[data-field="list-filter"]').setValue("throne");
    expect(page.find("[data-list-empty]").text()).toBe("No piece of the plot matches.");
  });

  it("picks a row alone, adds one with Ctrl, a run with Shift, and every row shown at once", async () => {
    await openList();
    await page.find('[data-list-piece="11"]').trigger("click");
    await game.emit("Picked", "11");
    await page.find('[data-list-piece="12"]').trigger("click", { ctrlKey: true });
    await page.find('[data-list-piece="14"]').trigger("click", { shiftKey: true });
    await page.find('[data-action="pick-all"]').trigger("click");

    expect(picks()).toEqual(["11", "11,12", "11,12,14", "13,11,12,14"]);
  });

  it("looks at a piece double clicked in the list", async () => {
    await openList();
    await page.find('[data-list-piece="13"]').trigger("dblclick");

    expect(game.readSent("ArchitectShowPiece")).toEqual([[13]]);
  });

  it("shows the game's box while a drag over the ground picks, and tells the game which of Ctrl and Shift is held", async () => {
    await page.find("[data-world]").trigger("pointerdown", { button: 0, clientX: 100, clientY: 100, shiftKey: true });
    expect(game.readSent("ArchitectGrab").at(-1).slice(2)).toEqual(["", false, true]);

    await game.emit("Box", "0.1,0.2,0.4,0.6");
    const box = page.find("[data-box]").attributes("style");
    expect(box).toContain("left: 10%");
    expect(box).toContain("height: 40%");
    await game.emit("Box", "");
    expect(page.find("[data-box]").exists()).toBe(false);
  });

  it("shows how many are picked and the buttons pieces moved together have, and lights them in the list", async () => {
    await openList();
    await game.emit("Selected", "furniture.table");
    await game.emit("Picked", "12,11,14");

    const panel = page.find("[data-group]");
    expect(panel.find(".architect__picked-name").text()).toBe("Picked: 3 pieces");
    expect(panel.find('[data-action="duplicate"]').exists()).toBe(false);
    expect(panel.find('[data-action="break-apart"]').exists()).toBe(false);
    expect(panel.find('[data-action="remove"]').text()).toBe("Remove all 3");
    expect(rows().filter((row) => row.attributes("aria-pressed") === "true").map((row) => row.attributes("data-list-piece"))).toEqual(["11", "12", "14"]);

    await panel.find('[data-action="move-left"]').trigger("click");
    expect(game.readSent("ArchitectNudge")).toEqual([[0, -1]]);
  });

  it("shows Collision pressed while every picked piece collides, and asks for the other", async () => {
    await game.emit("Selected", "furniture.table");
    await game.emit("Picked", "12");
    expect(page.find('[data-action="collision"]').attributes("aria-pressed")).toBe("true");
    await page.find('[data-action="collision"]').trigger("click");

    await game.emit("Picked", "12,13");
    expect(page.find('[data-action="collision"]').attributes("aria-pressed")).toBe("false");
    await page.find('[data-action="collision"]').trigger("click");
    expect(game.readSent("ArchitectSetCollision")).toEqual([[false], [true]]);
  });

  it("asks the game to look around with V or the button, and shows what the game says it does", async () => {
    window.dispatchEvent(new KeyboardEvent("keydown", { key: "v", code: "KeyV" }));
    await flushPromises();
    expect(game.readSent("ArchitectLookAround").at(-1)).toEqual([true]);

    await game.emit("LooksAround", true);
    expect(page.find('[data-action="look-around"]').attributes("aria-pressed")).toBe("true");
    expect(page.find("[data-keys]").text()).toContain("Round the plot");
    expect(page.find("[data-keys]").text()).not.toContain("Nearer");
    await page.find('[data-action="look-around"]').trigger("click");
    expect(game.readSent("ArchitectLookAround").at(-1)).toEqual([false]);
  });

  it("tells the game which way the gizmo goes, the world's from the start", async () => {
    expect(game.readSent("ArchitectSetGizmoSpace")).toEqual([["World"]]);
    await page.find('[data-gizmo-space="PieceSize"]').trigger("click");

    expect(game.readSent("ArchitectSetGizmoSpace").at(-1)).toEqual(["PieceSize"]);
    expect(page.find('[data-gizmo-space="PieceSize"]').attributes("aria-pressed")).toBe("true");
  });

  it("swaps the arrows for rings with T or the panel, draws the rings the game sends and lights the one under the mouse", async () => {
    expect(game.readSent("ArchitectSetGizmoTool")).toEqual([["Move"]]);
    window.dispatchEvent(new KeyboardEvent("keydown", { key: "t", code: "KeyT" }));
    await flushPromises();
    expect(game.readSent("ArchitectSetGizmoTool").at(-1)).toEqual(["Turn"]);
    expect(page.find('[data-gizmo-tool="Turn"]').attributes("aria-pressed")).toBe("true");

    const round = (x, y, radius) => Array.from({ length: 8 }, (_, at) => [x + Math.cos((at / 8) * 2 * Math.PI) * radius, y + Math.sin((at / 8) * 2 * Math.PI) * radius]).flat();
    await game.emit("Gizmo", JSON.stringify({ origin: [0.5, 0.5], x: null, y: null, z: null, rings: [[], [], round(0.5, 0.5, 0.1)] }));
    expect(page.findAll("[data-ring]").map((ring) => ring.attributes("data-ring"))).toEqual(["z"]);
    expect(page.find("[data-axis]").exists()).toBe(false);

    await page.find("[data-world]").trigger("pointermove", { clientX: window.innerWidth * 0.6, clientY: window.innerHeight * 0.5 });
    expect(page.find('[data-ring="z"]').classes()).toContain("is-hot");

    await page.find('[data-gizmo-tool="Move"]').trigger("click");
    expect(game.readSent("ArchitectSetGizmoTool").at(-1)).toEqual(["Move"]);
  });

  it("forgets the gizmo, the box and the pieces picked when architect mode closes, so none shows when it opens again", async () => {
    await game.emit("Gizmo", JSON.stringify({ origin: [0.5, 0.5], x: [0.6, 0.5], y: [0.5, 0.4], z: [0.5, 0.3] }));
    await game.emit("Picked", "12");
    expect(page.find("[data-gizmo]").exists()).toBe(true);

    await game.emit("Closed");
    await game.emit("State", JSON.stringify({ tool: "Build", plot: PLOT, plots: [], kits: [], categories: ["Furniture"], form: FORM }));
    expect(page.find("[data-gizmo]").exists()).toBe(false);
    expect(page.find("[data-group]").exists()).toBe(false);
  });
});
