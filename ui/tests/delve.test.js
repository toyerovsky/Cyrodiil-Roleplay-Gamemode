import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import App from "../delve/App.vue";
import { createBridge } from "../delve/bridge.js";
import { mountPage } from "./readym.js";

describe("the dungeon run's progress", () => {
  let game;
  let page;

  beforeEach(async () => {
    vi.useFakeTimers();
    ({ game, page } = await mountPage(App, createBridge));
  });

  afterEach(() => vi.useRealTimers());

  const plate = () => page.find(".delve");
  const bar = () => page.find('[role="progressbar"]');

  it("tells the game it is there and shows nothing until the server speaks", () => {
    expect(game.sent).toEqual([["DelveReady"]]);
    expect(plate().exists()).toBe(false);
  });

  it("counts the creatures slain out of all and fills the bar so far", async () => {
    await game.emit("Progress", "Slain", 3, 12, "Standard");
    expect(page.find(".delve__line").text()).toBe("Creatures slain: 3 / 12");
    expect(bar().attributes("aria-valuenow")).toBe("25");
    expect(bar().attributes("aria-label")).toBe("Creatures slain: 3 / 12");
    expect(page.find(".delve__fill").attributes("style")).toContain("width: 25%");
    expect(plate().attributes("data-tier")).toBe("Standard");
  });

  it("asks for the dungeon cleared before any creature showed, the bar empty", async () => {
    await game.emit("Progress", "Waiting", 0, 0, "Epic");
    expect(page.find(".delve__line").text()).toBe("Clear the dungeon to open its chest");
    expect(bar().attributes("aria-valuenow")).toBe("0");
  });

  it("says the chest is open once the dungeon is clear, the bar full in the tier's colour", async () => {
    await game.emit("Progress", "Slain", 11, 12, "Legendary");
    await game.emit("Progress", "Open", 12, 12, "Legendary");
    expect(page.find(".delve__line").text()).toBe("Dungeon clear: the chest is open");
    expect(bar().attributes("aria-valuenow")).toBe("100");
    expect(plate().attributes("data-tier")).toBe("Legendary");
    expect(plate().attributes("data-banner")).toBe("Open");
  });

  it("goes when the share is taken or the run is left, and comes back with the next", async () => {
    await game.emit("Progress", "Slain", 1, 4, "Epic");
    await game.emit("Hidden");
    expect(plate().exists()).toBe(false);

    await game.emit("Progress", "Slain", 0, 6, "Standard");
    expect(page.find(".delve__line").text()).toBe("Creatures slain: 0 / 6");
  });

  it("writes in the player's language", async () => {
    await game.emit("Locale", "pl");
    await game.emit("Progress", "Open", 5, 5, "Epic");
    expect(page.find(".delve__line").text()).toBe("Loch oczyszczony: skrzynia jest otwarta");
    expect(plate().attributes("lang")).toBe("pl");
  });

  it("fades in on a change and out once nothing has happened for six seconds", async () => {
    await game.emit("Progress", "Slain", 3, 12, "Standard");
    expect(plate().attributes("data-shown")).toBe("true");

    await vi.advanceTimersByTimeAsync(5999);
    expect(plate().attributes("data-shown")).toBe("true");
    await vi.advanceTimersByTimeAsync(1);
    expect(plate().attributes("data-shown")).toBe("false");

    await game.emit("Progress", "Slain", 3, 12, "Standard");
    expect(plate().attributes("data-shown")).toBe("false");

    await game.emit("Progress", "Slain", 4, 12, "Standard");
    expect(plate().attributes("data-shown")).toBe("true");
  });

  it("each kill keeps it up six seconds more, and the clear ten", async () => {
    await game.emit("Progress", "Slain", 10, 12, "Epic");
    await vi.advanceTimersByTimeAsync(4000);
    await game.emit("Progress", "Slain", 11, 12, "Epic");
    await vi.advanceTimersByTimeAsync(4000);
    expect(plate().attributes("data-shown")).toBe("true");

    await game.emit("Progress", "Open", 12, 12, "Epic");
    await vi.advanceTimersByTimeAsync(9999);
    expect(plate().attributes("data-shown")).toBe("true");
    await vi.advanceTimersByTimeAsync(1);
    expect(plate().attributes("data-shown")).toBe("false");
  });

  it("refuses a state or a tier it does not know rather than guess", async () => {
    await expect(game.emit("Progress", "Burning", 1, 2, "Standard")).rejects.toThrow("Burning");
    await expect(game.emit("Progress", "Slain", 1, 2, "Mythic")).rejects.toThrow("Mythic");
    expect(plate().exists()).toBe(false);
  });
});
