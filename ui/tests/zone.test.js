import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import App from "../zone/App.vue";
import { createBridge } from "../zone/bridge.js";
import { mountPage } from "./readym.js";

describe("the zone's name", () => {
  let game;
  let page;

  beforeEach(async () => {
    vi.useFakeTimers({ toFake: ["setTimeout", "clearTimeout"] });
    ({ game, page } = await mountPage(App, createBridge));
  });

  afterEach(() => vi.useRealTimers());

  const name = () => page.find(".zone");

  it("tells the game it is there and shows nothing until the server speaks", () => {
    expect(game.sent).toEqual([["ZoneReady"]]);
    expect(name().exists()).toBe(false);
  });

  it("is large and in the zone's colour on entering, then small and plain over the compass", async () => {
    await game.emit("Entered", "Great Forest, levels 11-13", "#f7b457", 10_000);
    expect(name().text()).toBe("Great Forest, levels 11-13");
    expect(name().attributes("data-stage")).toBe("banner");
    expect(name().attributes("style")).toContain("--zone-color: #f7b457");

    await vi.advanceTimersByTimeAsync(9_999);
    expect(name().attributes("data-stage")).toBe("banner");

    await vi.advanceTimersByTimeAsync(1);
    expect(name().attributes("data-stage")).toBe("label");
    expect(name().text()).toBe("Great Forest, levels 11-13");
  });

  it("goes over the compass at once for a page that loaded long after the entering", async () => {
    await game.emit("Entered", "Cheydinhal, levels 1-7", "#dde27d", 0);
    expect(name().attributes("data-stage")).toBe("label");
  });

  it("starts anew in the next zone, and the last zone's wait no longer moves it", async () => {
    await game.emit("Entered", "Cheydinhal, levels 1-7", "#dde27d", 10_000);
    await vi.advanceTimersByTimeAsync(6_000);
    await game.emit("Entered", "Jerall Mountains, levels 11-13", "#f7b457", 10_000);

    await vi.advanceTimersByTimeAsync(6_000);
    expect(name().text()).toBe("Jerall Mountains, levels 11-13");
    expect(name().attributes("data-stage")).toBe("banner");

    await vi.advanceTimersByTimeAsync(4_000);
    expect(name().attributes("data-stage")).toBe("label");
  });

  it("keeps a zone without a colour, or with one that is no colour, plain", async () => {
    await game.emit("Entered", "Shivering Isles, levels 20+", "", 10_000);
    expect(name().attributes("style")).toBeUndefined();

    await game.emit("Entered", "Shivering Isles, levels 20+", "red; position: static", 10_000);
    expect(name().attributes("style")).toBeUndefined();
  });

  it("goes where no zone is, and the wait with it", async () => {
    await game.emit("Entered", "Cheydinhal, levels 1-7", "#dde27d", 10_000);
    await game.emit("Left");
    expect(name().exists()).toBe(false);

    await vi.advanceTimersByTimeAsync(10_000);
    expect(name().exists()).toBe(false);
  });
});
