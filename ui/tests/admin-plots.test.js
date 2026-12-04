import { flushPromises } from "@vue/test-utils";
import { beforeEach, describe, expect, it } from "vitest";
import App from "../admin/App.vue";
import { createBridge } from "../admin/bridge.js";
import { mountPage } from "./readym.js";

const state = (changes = {}) =>
  JSON.stringify({
    tab: "plots",
    focus: null,
    self: 1,
    area: "L_Tamriel",
    acting: true,
    onDuty: true,
    tabs: ["players", "audit", "factions", "plots"],
    allowed: ["duty", "aplot"],
    players: [],
    places: [],
    weathers: [],
    traders: [],
    spawn: null,
    ...changes,
  });

const PLOTS = [
  { id: 3, area: "L_Tamriel", tileX: 140, tileY: -775, kind: "Residential", width: 12, depth: 8, heightMetres: 15, price: 5000, weeklyTax: 100,
    owner: 21, ownerName: "Marius Varro", forSale: true, pieces: 64, builders: [{ character: 41, name: "Lucia Gallus" }], sharedWithFaction: true },
  { id: 5, area: "L_Tamriel", tileX: 120, tileY: -760, kind: "Industrial", width: 24, depth: 16, heightMetres: 25, price: 0, weeklyTax: 0,
    owner: null, ownerName: null, forSale: false, pieces: 12, builders: [], sharedWithFaction: false },
];

describe("the admin panel's plots", () => {
  let game;
  let page;

  beforeEach(async () => {
    ({ game, page } = await mountPage(App, createBridge));
    await game.emit("State", state());
    await game.emit("Part", "plots", JSON.stringify(PLOTS));
  });

  const card = () => page.find("[data-card]");
  const ran = () => game.readSent("AdminRun").map(([line]) => line);

  it("asks for the plots as the tab opens, and finds one by its number, owner or builder", async () => {
    expect(game.readSent("AdminAsk")).toContainEqual(["plots", ""]);
    expect(page.findAll("[data-plot]")).toHaveLength(2);
    await page.find('[data-field="plot-search"]').setValue("lucia");
    expect(page.findAll("[data-plot]").map((row) => row.attributes("data-plot"))).toEqual(["3"]);
    await page.find('[data-field="plot-search"]').setValue("#5");
    expect(page.find('[data-plot="5"]').text()).toContain("not for sale");
  });

  it("gives an owned plot's buttons, runs those that need nothing at once and asks the rest first", async () => {
    await page.find('[data-plot="3"]').trigger("click");
    expect(card().find("[data-owner]").text()).toBe("Marius Varro");
    expect(card().find('[data-builder="41"]').text()).toContain("Lucia Gallus");

    await card().find('[data-action="plotBuilderRemove"]').trigger("click");
    await card().find('[data-action="plotShareOff"]').trigger("click");
    await card().find('[data-action="plotKind"]').trigger("click");
    expect(ran()).toEqual(["/aplot builder #3 remove #41", "/aplot share #3 off", "/aplot kind #3 industrial"]);

    await card().find('[data-action="plotTerms"]').trigger("click");
    expect(page.find('[data-field="price"]').element.value).toBe("5000");
    await page.find('[data-field="tax"]').setValue("1000001");
    await page.find("form.admin-dialog__box").trigger("submit");
    expect(page.find('[role="alert"]').text()).toContain("0 to 1000000");
    await page.find('[data-field="tax"]').setValue("250");
    await page.find("form.admin-dialog__box").trigger("submit");
    await flushPromises();
    expect(ran().at(-1)).toBe("/aplot terms #3 5000 250");
  });

  it("keeps an event plot nobody owns off sale or puts it up, and removes a plot only once its number is typed", async () => {
    await page.find('[data-plot="5"]').trigger("click");
    expect(card().find('[data-action="plotShareOn"]').exists()).toBe(false);
    expect(card().find('[data-action="plotOwnerNone"]').exists()).toBe(false);
    await card().find('[data-action="plotSaleOn"]').trigger("click");
    expect(ran()).toEqual(["/aplot sale #5 on"]);

    await card().find('[data-action="plotBuilderAdd"]').trigger("click");
    await page.find('[data-field="character"]').setValue("  Elsia   Ramaryn ");
    await page.find("form.admin-dialog__box").trigger("submit");
    await flushPromises();
    expect(ran().at(-1)).toBe("/aplot builder #5 add Elsia Ramaryn");

    await card().find('[data-action="plotRemove"]').trigger("click");
    await page.find('[data-field="plotNumber"]').setValue("3");
    await page.find("form.admin-dialog__box").trigger("submit");
    expect(page.find('[role="alert"]').text()).toContain("Type 5");
    await page.find('[data-field="plotNumber"]').setValue("#5");
    await page.find("form.admin-dialog__box").trigger("submit");
    await flushPromises();
    expect(ran().at(-1)).toBe("/aplot remove #5");
  });
});
