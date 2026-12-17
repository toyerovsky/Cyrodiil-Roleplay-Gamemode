import { flushPromises } from "@vue/test-utils";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import App from "../architect/App.vue";
import { createBridge } from "../architect/bridge.js";
import { mountPage } from "./readym.js";

const FORM = { kind: "Residential", price: 5000, weeklyTax: 100, heightMetres: 15, mostTiles: 64, mostGold: 1000000, mostHeightMetres: 100, tileCentimetres: 182.857 };
const OWN = {
  id: 3, kind: "Residential", width: 12, depth: 8, heightMetres: 15, price: 5000, weeklyTax: 100, pieces: 4,
  mostPieces: 100, owner: true, builders: [{ character: 41, name: "Marcus Varro" }], sharedWithFaction: false, hasFaction: true,
  forSale: false, salePrice: 5000, mostSalePrice: 10000000,
};
const MATERIALS = [
  { key: "plank", name: "Plank", count: 3 },
  { key: "stone", name: "Stone Brick", count: 0 },
  { key: "iron", name: "Iron Ore", count: 1 },
];
const state = (plot, staff, pays = !staff) =>
  JSON.stringify({ tool: "Build", staff, plot, plots: [], kits: [], categories: ["Furniture"], form: FORM, pays, materials: MATERIALS });

describe("a player building on their own plot", () => {
  let game;
  let page;

  beforeEach(async () => {
    vi.stubGlobal("ResizeObserver", class { observe() {} disconnect() {} });
    ({ game, page } = await mountPage(App, createBridge));
    await game.emit(
      "Pieces",
      JSON.stringify([
        { key: "furniture.table", name: "Table", category: "Furniture", use: "Any", cost: [{ material: "plank", count: 2 }] },
        { key: "furniture.chest", name: "Chest", category: "Furniture", use: "Any", cost: [{ material: "iron", count: 1 }, { material: "plank", count: 2 }] },
        { key: "furniture.fireplace", name: "Fireplace", category: "Furniture", use: "Any", cost: [{ material: "stone", count: 5 }] },
      ]),
      true,
    );
    await game.emit("State", state(OWN, false));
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

  it("shows what the pack holds and what each piece costs, marking one the pack cannot pay for", async () => {
    expect(page.find("[data-materials]").attributes("aria-label")).toBe("Building materials in your pack and the plot's chests: 3 Plank, 0 Stone Brick, 1 Iron Ore");
    expect(page.find('[data-material="plank"]').text()).toBe("3 Plank");

    await page.find('[data-action="catalogue"]').trigger("click");
    const cost = (key) => page.find(`[data-piece="${key}"] [data-cost]`);
    expect(cost("furniture.chest").attributes("aria-label")).toBe("Costs 1 Iron Ore, 2 Plank");
    expect(cost("furniture.chest").classes()).not.toContain("architect__piece-cost--short");
    expect(cost("furniture.fireplace").attributes("aria-label")).toBe("Costs 5 Stone Brick, more than you have");
    expect(cost("furniture.fireplace").classes()).toContain("architect__piece-cost--short");
    expect(cost("furniture.fireplace").find(".architect__cost--short").text()).toBe("5 Stone Brick");
    expect(cost("furniture.chest").find(".architect__cost--short").exists()).toBe(false);

    await game.emit("State", state({ ...OWN, mostPieces: 0, owner: false, builders: [] }, true));
    expect(page.find("[data-materials]").exists()).toBe(false);
    expect(page.find("[data-cost]").exists()).toBe(false);
  });

  it("lets the owner put the plot up for sale at a price, and take it off again", async () => {
    await page.find('[data-action="builders"]').trigger("click");

    expect(page.find('[data-action="offer-sale"]').attributes("disabled")).toBeDefined();
    await page.find('[data-field="sale-price"]').setValue("0");
    expect(page.find('[data-action="offer-sale"]').attributes("disabled")).toBeDefined();
    await page.find('[data-field="sale-price"]').setValue("900");
    await page.find("[data-sale]").trigger("submit");
    expect(game.readSent("ArchitectOfferForSale")).toEqual([[true, 900]]);

    await game.emit("State", state({ ...OWN, forSale: true, salePrice: 900 }, false));
    expect(page.find("[data-sale-offered]").text()).toContain("900 gold");
    await page.find('[data-action="withdraw-sale"]').trigger("click");
    expect(game.readSent("ArchitectOfferForSale")).toEqual([[true, 900], [false, 0]]);
  });

  it("asks a player in no faction to join one before sharing, and lists nobody once the last builder went", async () => {
    await game.emit("State", state({ ...OWN, builders: [], hasFaction: false }, false));
    await page.find('[data-action="builders"]').trigger("click");

    expect(page.find("[data-builders-empty]").exists()).toBe(true);
    expect(page.find('[data-action="share-faction"]').attributes("disabled")).toBeDefined();
    expect(page.find("[data-builders]").text()).toContain("Join or found a faction");
  });
});
