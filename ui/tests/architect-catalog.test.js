import { flushPromises } from "@vue/test-utils";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import App from "../architect/App.vue";
import { createBridge } from "../architect/bridge.js";
import { mountPage } from "./readym.js";

const PAGE = 48;
const SEARCH_DELAY_MS = 250;

const FORM = { kind: "Residential", price: 5000, weeklyTax: 100, heightMetres: 15, mostTiles: 64, mostGold: 1000000, mostHeightMetres: 100, tileCentimetres: 182.857 };
const PLOT = { id: 3, kind: "Residential", width: 12, depth: 8, heightMetres: 15, price: 5000, weeklyTax: 100, pieces: 0 };
const state = () => JSON.stringify({ tool: "Build", plot: PLOT, plots: [], kits: [], categories: ["Furniture", "Props"], form: FORM });

const prop = (index) => ({
  key: `prop.crate${index}`,
  name: `Crate ${index}`,
  editorId: `CrateSmall${index}`,
  kind: "Other",
  size: [60, 45, 120],
  placements: 10,
  picture: `https://catalog.obmp.readym.io/images/thumbs/crate${index}.webp`,
  description: "A wooden crate.",
});
const found = (ask, { first = 0, total = 1, count = 1, ready = true } = {}) =>
  JSON.stringify({ ask, ready, total, first, props: Array.from({ length: count }, (_, index) => prop(first + index)) });

describe("the architect's catalog of props", () => {
  let game;
  let page;

  beforeEach(async () => {
    vi.useFakeTimers();
    vi.stubGlobal("ResizeObserver", class { observe() {} disconnect() {} });
    ({ game, page } = await mountPage(App, createBridge));
    await game.emit("Pieces", JSON.stringify([{ key: "furniture.table", name: "Table", category: "Furniture", use: "Any" }]), true);
    await game.emit("State", state());
    // Building starts over the plot: the catalogue opens with Pieces
    await page.find('[data-action="catalogue"]').trigger("click");
  });

  afterEach(() => {
    page.unmount();
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  const searches = () => game.readSent("ArchitectSearch").map(([json]) => JSON.parse(json));
  const openCatalog = async () => {
    await page.find('[data-tab="Props"]').trigger("click");
    await flushPromises();
  };

  it("searches every prop the first time its tab shows, and lists what came back with its picture and size", async () => {
    expect(searches()).toEqual([]);
    await openCatalog();

    expect(searches()).toEqual([{ ask: 1, tab: "Props", text: "", kind: "Any", size: "Any", first: 0 }]);
    await game.emit("Found", found(1, { total: 1 }));
    const card = page.find('[data-piece="prop.crate0"]');
    expect(card.find(".architect__piece-name").text()).toBe("Crate 0");
    expect(card.find(".architect__piece-use").text()).toBe("CrateSmall0, 0.6 by 0.5 by 1.2 m");
    expect(card.find("img").attributes("src")).toBe("https://catalog.obmp.readym.io/images/thumbs/crate0.webp");
    expect(page.find("[data-found]").text()).toBe("1 of 1 props");
  });

  it("searches again once the typing rests, and leaves out the answer to a search typed over", async () => {
    await openCatalog();
    await page.find('[data-field="search"]').setValue("cra");
    await page.find('[data-field="search"]').setValue("crate");
    vi.advanceTimersByTime(SEARCH_DELAY_MS);
    await flushPromises();

    expect(searches().map((each) => each.text)).toEqual(["", "crate"]);
    await game.emit("Found", found(1, { total: 0, count: 0 }));
    expect(page.find("[data-found]").text()).toBe("Searching...");
    await game.emit("Found", found(2, { total: 1 }));
    expect(page.findAll("[data-props] [data-piece]")).toHaveLength(1);
  });

  it("asks at once when a chip changes, and adds the next page with Show more", async () => {
    await openCatalog();
    await page.find('[data-prop-kind="Furniture"]').trigger("click");
    expect(searches().at(-1)).toMatchObject({ kind: "Furniture", first: 0 });
    await game.emit("Found", found(2, { total: PAGE + 2, count: PAGE }));

    await page.find('[data-action="more"]').trigger("click");
    expect(searches().at(-1)).toMatchObject({ kind: "Furniture", first: PAGE });
    await game.emit("Found", found(3, { first: PAGE, total: PAGE + 2, count: 2 }));
    expect(page.findAll("[data-props] [data-piece]")).toHaveLength(PAGE + 2);
    expect(page.find('[data-action="more"]').exists()).toBe(false);
  });

  it("says so while the server still reads the catalog, and when nothing matches", async () => {
    await openCatalog();
    await game.emit("Found", found(1, { ready: false, total: 0, count: 0 }));
    expect(page.find("[data-found]").text()).toBe("The server is still reading the catalog. Try again in a moment.");

    await page.find('[data-prop-size="Large"]').trigger("click");
    await game.emit("Found", found(2, { total: 0, count: 0 }));
    expect(page.find("[data-found]").text()).toBe("Nothing in the catalog matches.");
  });

  it("asks the game to draw a prop whose picture would not load, and shows its drawing", async () => {
    await openCatalog();
    await game.emit("Found", found(1));
    await page.find('[data-piece="prop.crate0"] img').trigger("error");
    await flushPromises();

    expect(game.readSent("ArchitectShowing").at(-1)).toEqual(["prop.crate0"]);
    await game.emit("Picture", "prop.crate0", "data:image/png;base64,AA==");
    expect(page.find('[data-piece="prop.crate0"] img').attributes("src")).toBe("data:image/png;base64,AA==");
  });

  it("drags a prop out as a piece and keeps its name once it is picked", async () => {
    await openCatalog();
    await game.emit("Found", found(1));
    await page.find('[data-piece="prop.crate0"]').trigger("pointerdown", { button: 0, clientX: 10, clientY: 10 });

    expect(game.readSent("ArchitectGrab").at(-1)[2]).toBe("prop.crate0");
    await game.emit("Selected", "prop.crate0");
    expect(page.find("[data-picked]").text()).toContain("Crate 0");
  });

  it("lists a preset tab's own pieces first, narrowed by the words, then the props its preset finds, and starts afresh on another tab", async () => {
    await game.emit("State", JSON.stringify({ tool: "Build", plot: PLOT, plots: [], kits: [], categories: ["Furniture", "Props"], presets: ["Furniture"], form: FORM }));
    await page.find('[data-tab="Props"]').trigger("click");
    await page.find('[data-field="search"]').setValue("crate");
    await page.find('[data-tab="Furniture"]').trigger("click");
    await flushPromises();

    expect(searches().at(-1)).toEqual({ ask: searches().length, tab: "Furniture", text: "", kind: "Any", size: "Any", first: 0 });
    expect(page.find('[data-prop-kind="Any"]').exists()).toBe(false);
    await game.emit("Found", found(searches().length));
    expect(page.findAll("[data-props] [data-piece]").map((each) => each.attributes("data-piece"))).toEqual(["furniture.table", "prop.crate0"]);
    expect(page.find("[data-from-catalog]").text()).toBe("From the catalog");

    await page.find('[data-field="search"]').setValue("chair");
    expect(page.find('[data-piece="furniture.table"]').exists()).toBe(false);
  });

  it("names a picked prop by its key when no search found it", async () => {
    await game.emit("Selected", "prop.lcbed03l");
    expect(page.find("[data-picked]").text()).toContain("lcbed03l");
  });
});
