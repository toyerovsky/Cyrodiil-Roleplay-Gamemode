import { flushPromises } from "@vue/test-utils";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import App from "../architect/App.vue";
import { createBridge } from "../architect/bridge.js";
import { mountPage } from "./readym.js";

const FORM = { kind: "Residential", price: 5000, weeklyTax: 100, heightMetres: 15, mostTiles: 64, mostGold: 1000000, mostHeightMetres: 100, tileCentimetres: 182.857 };
const OWN = {
  id: 3, kind: "Residential", width: 12, depth: 8, heightMetres: 15, price: 5000, weeklyTax: 100, pieces: 4,
  mostPieces: 100, owner: true, builders: [{ character: 41, name: "Marcus Varro" }], sharedWithFaction: false, hasFaction: true,
};
const state = (plot, staff) => JSON.stringify({ tool: "Build", staff, plot, plots: [], kits: [], categories: ["Furniture"], form: FORM });

describe("a player building on their own plot", () => {
  let game;
  let page;

  beforeEach(async () => {
    vi.stubGlobal("ResizeObserver", class { observe() {} disconnect() {} });
    ({ game, page } = await mountPage(App, createBridge));
    await game.emit("Pieces", JSON.stringify([{ key: "furniture.table", name: "Table", category: "Furniture", use: "Any" }]), true);
    await game.emit("State", state(OWN, false));
    await page.find('[data-action="close-catalogue"]').trigger("click");
  });

  afterEach(() => {
    page.unmount();
    vi.unstubAllGlobals();
  });

  it("offers none of the staff's plot tools, and counts the pieces against the plot's most", async () => {
    expect(page.find('[data-action="remove-plot"]').exists()).toBe(false);
    expect(page.find('[data-action="turn-front"]').exists()).toBe(false);
    expect(page.find("[data-facts]").attributes("aria-label")).toContain("4 of 100");
    expect(page.find("[data-facts]").text()).toContain("4 / 100");
    window.dispatchEvent(new KeyboardEvent("keydown", { key: "r", code: "KeyR" }));
    await flushPromises();
    expect(game.readSent("ArchitectTurnFront")).toEqual([]);

    await game.emit("State", state({ ...OWN, mostPieces: 0, owner: false, builders: [] }, true));
    expect(page.find('[data-action="remove-plot"]').exists()).toBe(true);
    expect(page.find('[data-action="builders"]').exists()).toBe(false);
    expect(page.find("[data-facts]").text()).not.toContain("of");
  });

  it("lets the owner stop a builder, let another build by their number and share the plot with their faction", async () => {
    await page.find('[data-action="builders"]').trigger("click");
    expect(page.find('[data-builder="41"]').text()).toContain("Marcus Varro");

    await page.find('[data-remove-builder="41"]').trigger("click");
    expect(game.readSent("ArchitectRemoveBuilder")).toEqual([[41]]);

    expect(page.find('[data-action="invite-builder"]').attributes("disabled")).toBeDefined();
    await page.find('[data-field="invite-number"]').setValue("12");
    await page.find(".architect__invite").trigger("submit");
    expect(game.readSent("ArchitectInviteBuilder")).toEqual([[12]]);
    expect(page.find('[data-field="invite-number"]').element.value).toBe("");

    await page.find('[data-action="share-faction"]').trigger("click");
    expect(game.readSent("ArchitectShareWithFaction")).toEqual([[true]]);
  });

  it("asks a player in no faction to join one before sharing, and lists nobody once the last builder went", async () => {
    await game.emit("State", state({ ...OWN, builders: [], hasFaction: false }, false));
    await page.find('[data-action="builders"]').trigger("click");

    expect(page.find("[data-builders-empty]").exists()).toBe(true);
    expect(page.find('[data-action="share-faction"]').attributes("disabled")).toBeDefined();
    expect(page.find("[data-builders]").text()).toContain("Join or found a faction");
  });
});
