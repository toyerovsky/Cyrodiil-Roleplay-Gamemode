import { flushPromises } from "@vue/test-utils";
import { beforeEach, describe, expect, it } from "vitest";
import App from "../loot/App.vue";
import { createBridge } from "../loot/bridge.js";
import { mountPage } from "./readym.js";

const prize = (id, name, count, rarity) => ({ id, name, count, rarity });
const state = (source, prizes) => JSON.stringify({ source, prizes });

describe("the loot card", () => {
  let game;
  let page;

  beforeEach(async () => ({ game, page } = await mountPage(App, createBridge)));

  const rows = () => page.findAll("[data-prize]");

  it("tells the game it is there, and shows nothing until something is given", () => {
    expect(game.sent).toEqual([["LootReady"]]);
    expect(page.find(".loot").exists()).toBe(false);
  });

  it("titles a goodie box's card and lists its prize with the count and rarity", async () => {
    await game.emit("State", state("GoodieBox", [prize("Lockpick", "Lockpick", 6, "Common")]));
    expect(page.find(".rp-panel__title").text()).toBe("Goodie Box");
    expect(page.find(".loot__lead").text()).toBe("It is in your pack now.");
    expect(rows()).toHaveLength(1);
    expect(rows()[0].find(".loot__name").text()).toBe("Lockpick");
    expect(rows()[0].find(".loot__count").text()).toBe("6");
    expect(rows()[0].find(".loot__rarity").text()).toBe("Common");
    expect(rows()[0].find(".loot__icon--ware").exists()).toBe(true);
    expect(document.activeElement).toBe(page.find('[data-action="close"]').element);
  });

  it("titles a delve chest's share, keeps the server's order and marks the first as the best", async () => {
    await game.emit("State", state("DelveChest", [
      prize("WeapIronLongsword", "Iron Longsword", 1, "Rare"),
      prize("Gold001", "Gold", 1340, "Common"),
    ]));
    expect(page.find(".rp-panel__title").text()).toBe("Spoils of the Delve");
    expect(page.find(".loot__panel").classes()).toContain("loot__panel--delve");
    expect(rows().map((row) => row.attributes("data-prize"))).toEqual(["WeapIronLongsword", "Gold001"]);
    expect(rows()[0].classes()).toEqual(expect.arrayContaining(["loot__prize--rare", "loot__prize--best"]));
    expect(rows()[1].classes()).not.toContain("loot__prize--best");
    expect(rows()[1].find(".loot__icon--gold").exists()).toBe(true);
    expect(rows()[1].find(".loot__count").text()).toBe("1,340");
  });

  it("draws an item the traders' atlas lacks with a plain mark", async () => {
    await game.emit("State", state("GoodieBox", [prize("hunger.water", "Water", 2, "Uncommon")]));
    expect(page.find(".loot__panel").classes()).not.toContain("loot__panel--delve");
    expect(rows()[0].find(".loot__icon--plain").exists()).toBe(true);
    expect(rows()[0].find(".loot__rarity").text()).toBe("Uncommon");
  });

  it("closes on Esc and tells the game, and a new card replaces the one shown", async () => {
    await game.emit("State", state("GoodieBox", [prize("Lockpick", "Lockpick", 6, "Common")]));
    await game.emit("State", state("GoodieBox", [prize("Torch02", "Torch", 1, "Common")]));
    expect(rows().map((row) => row.attributes("data-prize"))).toEqual(["Torch02"]);

    window.dispatchEvent(new KeyboardEvent("keydown", { key: "Escape" }));
    await flushPromises();
    expect(game.readSent("LootClose")).toEqual([[]]);
    expect(page.find(".loot").exists()).toBe(false);
  });
});
