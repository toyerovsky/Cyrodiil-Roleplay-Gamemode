import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import App from "../fishing/App.vue";
import { createBridge } from "../fishing/bridge.js";
import { findCue, findTwitchTone } from "../fishing/cues.js";
import { CARD_SHOWN_MS, NIBBLE_SHOWN_MS, TWITCH_SHOWN_MS } from "../fishing/moments.js";
import en from "../../locales/en/ui.fishing.json";
import pl from "../../locales/pl/ui.fishing.json";
import { mountPage } from "./readym.js";

const CHARGE_UP_MS = 1100;
const CALM_IN_MS = 2000;
// The page's own files, to find the texts they read.
const SOURCES = Object.values(import.meta.glob(["../fishing/*.vue", "../fishing/*.js", "!../fishing/pretend.js"], { query: "?raw", import: "default", eager: true })).join("\n");
const LINE = {
  stage: "Aim",
  nibbles: 0,
  bites: 0,
  strikeWindowMs: 1000,
  fight: null,
  twitch: null,
  rod: { name: "Fishing Rod (Worn)", tier: "Basic", condition: "Worn", reachCm: 700 },
  bait: { kind: "Worms", name: "Fishing Worms", count: 12 },
  skill: { level: 7, xp: 40, xpNext: 62 },
  outcome: null,
};
const FIGHT = { tension: 0.42, tensionWarn: 0.8, stamina: 0.7, distanceCm: 640, pull: "Left", coming: null, lean: 0, reeling: false, slack: 0, feel: "Fair" };
const NOTHING = { species: null, name: null, lengthCm: 0, grams: 0, trophy: false, record: false, xp: 0, levelUp: null, rare: false, rod: null, baitLost: false, releaseXp: 0 };
const CALM = { count: 0, last: "None", calmInMs: 0, spent: false };
const text = (key) => en[`ui.fishing.${key}`];
const STOP = `${text("key_stop")}${text("keys.stop")}`;

describe("the fishing page", () => {
  let game;
  let page;

  beforeEach(async () => {
    vi.useFakeTimers({ toFake: ["setTimeout", "clearTimeout", "requestAnimationFrame", "cancelAnimationFrame", "performance"] });
    ({ game, page } = await mountPage(App, createBridge));
  });

  afterEach(() => vi.useRealTimers());

  const show = (view) => game.emit("State", JSON.stringify({ ...LINE, ...view }));
  const fight = (changes) => show({ stage: "Fight", bites: 1, fight: { ...FIGHT, ...changes } });
  const rest = (outcome, view = {}) => show({ stage: "Rest", bites: 1, outcome: { number: 1, ...NOTHING, ...outcome }, ...view });
  const anchor = (x = 0.5, y = 0.6) => game.emit("Anchor", x, y, true);
  const mark = () => page.find(".fishing__mark");
  const lean = () => page.find('[data-cue="lean"]:not([data-state="coming"])');
  const ready = () => page.find('[data-cue="lean"][data-state="coming"]');
  const cues = () => page.findAll("[data-cue]").map((cue) => [cue.attributes("data-cue"), cue.attributes("data-state")].filter(Boolean).join(":"));
  const wakes = (ring) => page.findAll(`${ring} [data-wake]`).map((wake) => wake.attributes("data-wake"));
  const leans = () => page.findAll(".fishing__mark [data-lean]").map((arrow) => arrow.attributes("data-lean"));
  const legend = () => page.findAll(".fishing__legend-key").map((shown) => shown.text());
  const said = () => page.find("[data-say]");
  const card = () => page.find("[data-card]");
  const power = () => Number(page.find(".fishing__power-track").attributes("aria-valuenow"));
  const arc = (name, part) => page.find(`[data-arc="${name}"] [data-${part}]`);
  const dash = (name, part) => Number(arc(name, part).attributes("stroke-dasharray").split(" ")[0]);
  // The parts of the page that say anything, by their class.
  const parts = () =>
    [...page.find(".fishing").element.children]
      .filter((part) => part.textContent.trim())
      .map((part) => (part.classList.length ? part : part.firstElementChild))
      .map((part) => [...part.classList].find((name) => name.startsWith("fishing")));

  it("tells the game it is there and shows nothing until the line is in", () => {
    expect(game.sent).toEqual([["FishingReady"]]);
    expect(page.find(".fishing").exists()).toBe(false);
  });

  it("asks for a cast in a slim strip, from the nearest to the rod's reach, and marks where it would land", async () => {
    await show({});
    await anchor(0.25, 0.5);

    const cast = page.find(".fishing__cast");
    expect(cast.findAll(".fishing__power-end").map((end) => end.text())).toEqual(["1.5 m", "7 m"]);
    expect(cast.find(".fishing__hint").text()).toBe(text("aim_hint"));
    expect(power()).toBe(0);
    expect(legend()).toEqual([`${text("key_space")}${text("keys.cast")}`, STOP]);
    expect(page.find(".fishing__mark--aim").attributes("style")).toContain("--x: 25%");
    expect(page.find(".fishing__mark--aim").attributes("style")).toContain("--y: 50%");
    expect(page.find("[data-reach]").exists()).toBe(false);
  });

  it("swings the cast's power up and down on its own clock while Space is held, and holds it when let go", async () => {
    await show({});
    await anchor();
    await game.emit("Charge", true, CHARGE_UP_MS);
    expect(page.find(".fishing__mark--charging").exists()).toBe(true);
    expect(page.find(".fishing__power-track--charging").exists()).toBe(true);

    await vi.advanceTimersByTimeAsync(CHARGE_UP_MS / 2);
    expect(power()).toBeCloseTo(0.5, 1);
    await vi.advanceTimersByTimeAsync(CHARGE_UP_MS / 2);
    expect(power()).toBeCloseTo(1, 1);
    await vi.advanceTimersByTimeAsync(CHARGE_UP_MS * 0.75);
    expect(power()).toBeCloseTo(0.25, 1);

    await game.emit("Charge", false, 0);
    const held = power();
    await vi.advanceTimersByTimeAsync(CHARGE_UP_MS);
    expect(power()).toBe(held);
    expect(page.find(".fishing__power-track--charging").exists()).toBe(false);
  });

  it("says beside the aim's mark how far the cast would go, by half metres, only while Space is held", async () => {
    await show({});
    await anchor();
    expect(page.find("[data-reach]").exists()).toBe(false);

    await game.emit("Charge", true, CHARGE_UP_MS);
    expect(page.find(".fishing__spot--right [data-reach]").text()).toBe("1.5 m");
    await vi.advanceTimersByTimeAsync(CHARGE_UP_MS / 2);
    expect(page.find("[data-reach]").text()).toMatch(/^4\.[05] m$/);
    await vi.advanceTimersByTimeAsync(CHARGE_UP_MS / 2);
    expect(page.find("[data-reach]").text()).toMatch(/^(6\.5|7\.0) m$/);

    await game.emit("Charge", false, 0);
    expect(page.find("[data-reach]").exists()).toBe(false);
  });

  it("starts the power from nothing at the next cast", async () => {
    await show({});
    await game.emit("Charge", true, CHARGE_UP_MS);
    await vi.advanceTimersByTimeAsync(CHARGE_UP_MS / 2);
    await game.emit("Charge", false, 0);
    await show({ stage: "Waiting" });
    await show({ stage: "Aim" });

    expect(power()).toBe(0);
  });

  it("draws nothing over the wait but the ring, and says a nibble over it for a moment, with a ripple", async () => {
    await show({ stage: "Waiting" });
    await anchor();
    expect(page.find(".fishing__cast").exists()).toBe(false);
    expect(mark().find(".fishing__ring").exists()).toBe(true);
    expect(said().exists()).toBe(false);
    expect(page.find(".fishing__ripple").exists()).toBe(false);
    expect(legend()).toEqual([STOP]);

    await show({ stage: "Waiting", nibbles: 1 });
    expect(page.find(".fishing__spot--over [data-say]").text()).toBe(text("nibble"));
    expect(said().attributes("data-say")).toBe("nibble");
    expect(said().classes()).toContain("fishing__say--plain");
    expect(page.find(".fishing__ripple").exists()).toBe(true);

    await vi.advanceTimersByTimeAsync(NIBBLE_SHOWN_MS - 1);
    expect(said().exists()).toBe(true);
    await vi.advanceTimersByTimeAsync(1);
    expect(said().exists()).toBe(false);
  });

  it("names the twitch's keys while a twitch is on offer, the same whether the water is calm or not", async () => {
    await show({ stage: "Waiting", twitch: { ...CALM, calmInMs: CALM_IN_MS } });
    const before = page.find(".fishing__legend").html();
    expect(legend()).toEqual([`${text("key_sides")}${text("keys.twitch")}`, STOP]);

    await vi.advanceTimersByTimeAsync(CALM_IN_MS);
    expect(page.find(".fishing__legend").html()).toBe(before);
  });

  it("says at the float when the water is calm enough for a twitch, and nothing of it when none is on offer", async () => {
    const twitch = { ...CALM, calmInMs: CALM_IN_MS };
    await anchor();
    await show({ stage: "Waiting", twitch });
    expect(mark().classes()).toContain("fishing__mark--troubled");
    expect(mark().classes()).not.toContain("fishing__mark--calm");

    await vi.advanceTimersByTimeAsync(CALM_IN_MS - 1);
    expect(mark().classes()).toContain("fishing__mark--troubled");
    await vi.advanceTimersByTimeAsync(1);
    expect(mark().classes()).toContain("fishing__mark--calm");
    expect(mark().classes()).not.toContain("fishing__mark--troubled");

    await show({ stage: "Waiting", twitch: { ...twitch, count: 1, last: "Drew", calmInMs: CALM_IN_MS } });
    expect(mark().classes()).toContain("fishing__mark--troubled");

    for (const view of [
      { stage: "Waiting", twitch: null },
      { stage: "Waiting", twitch: { ...twitch, calmInMs: 0, spent: true } },
      { stage: "Waiting", twitch: { ...twitch, spent: true } },
      { stage: "Bite", bites: 1, twitch: { ...twitch, calmInMs: 0 } },
      { stage: "Aim", twitch: { ...twitch, calmInMs: 0 } },
    ]) {
      await show(view);
      expect(mark().classes().filter((name) => /--(calm|troubled)$/.test(name)), JSON.stringify(view)).toEqual([]);
    }
  });

  it("says over the float for a moment what each twitch came to, green what helps the angler and red what harms", async () => {
    await anchor();
    await show({ stage: "Waiting", twitch: CALM });
    expect(said().exists()).toBe(false);

    for (const [index, [last, tone]] of [
      ["Drew", "good"],
      ["Troubled", "bad"],
      ["Provoked", "good"],
      ["Spooked", "bad"],
    ].entries()) {
      await show({ stage: "Waiting", twitch: { ...CALM, count: index + 1, last, calmInMs: CALM_IN_MS } });
      expect(said().text()).toBe(text(`twitch.${last}`));
      expect(said().attributes("role")).toBe("status");
      expect(said().classes()).toContain(`fishing__say--${tone}`);
      expect(findTwitchTone(last)).toBe(tone);
    }

    await vi.advanceTimersByTimeAsync(TWITCH_SHOWN_MS - 1);
    expect(said().exists()).toBe(true);
    await vi.advanceTimersByTimeAsync(1);
    expect(said().exists()).toBe(false);
  });

  it("refuses what a twitch came to when it does not know it", () => {
    expect(() => findTwitchTone("None")).toThrow(/None/);
    expect(() => findTwitchTone("Sank")).toThrow(/Sank/);
  });

  it("says nothing of a twitch once the wait is over", async () => {
    await anchor();
    await show({ stage: "Waiting", twitch: CALM });
    await show({ stage: "Waiting", twitch: { ...CALM, count: 1, last: "Provoked", calmInMs: CALM_IN_MS } });
    await show({ stage: "Bite", bites: 1 });

    expect(said().exists()).toBe(false);
  });

  it("offers no twitch once the float is pulled all the way in", async () => {
    await show({ stage: "Waiting", twitch: { ...CALM, count: 3, last: "Drew", spent: true } });

    expect(legend()).toEqual([STOP]);
  });

  it("rings the float at the bite for as long as the strike's window lasts, Space beating under it", async () => {
    await show({ stage: "Bite", bites: 1, strikeWindowMs: 1200 });
    await anchor(0.5, 0.4);

    expect(page.find(".fishing__mark--bite .fishing__ring").attributes("style")).toContain("animation-duration: 1200ms");
    const strike = page.find('.fishing__spot--under [data-cue="strike"]');
    expect(strike.text()).toBe(text("key_space"));
    expect(strike.classes()).toContain("fishing__hold--do");
    expect(cues()).toEqual(["strike"]);
    expect(legend()).toEqual([`${text("key_space")}${text("keys.strike")}`]);
  });

  it("draws a fight at the float alone: no strip, no words of what to do, and a line of keys that never changes", async () => {
    await anchor();
    await fight({});
    const keys = page.find(".fishing__legend").html();
    expect(legend()).toEqual([`${text("key_space")}${text("keys.reel")}`, `${text("key_sides")}${text("keys.lean")}`, STOP]);

    for (const changes of [
      { lean: 1 },
      { lean: -1 },
      { reeling: true, tension: 0.9 },
      { pull: "Away" },
      { pull: "Rest" },
      { pull: "Rest", reeling: true },
      { pull: "Rest", slack: 0.5 },
      { pull: "Rest", coming: "Right", reeling: true },
    ]) {
      await fight(changes);
      expect(page.find(".fishing__legend").html(), JSON.stringify(changes)).toBe(keys);
      expect(page.find(".fishing__cast").exists()).toBe(false);
      expect(parts()).toEqual(["fishing__legend", "fishing-gear", "fishing__mark"]);
    }
  });

  it("draws the key that leans the rod on its side of the float, with an arrow the way it leans and the look of its state", async () => {
    await anchor();
    for (const [pull, held, cap, side, state] of [
      ["Left", 0, "key_d", "right", "do"],
      ["Left", 1, "key_d", "right", "done"],
      ["Left", -1, "key_d", "right", "wrong"],
      ["Right", 0, "key_a", "left", "do"],
      ["Right", -1, "key_a", "left", "done"],
      ["Right", 1, "key_a", "left", "wrong"],
    ]) {
      await fight({ pull, lean: held });
      expect(cues()).toEqual([`lean:${state}`]);
      expect(page.find(`.fishing__spot--${side} [data-cue="lean"]`).text()).toBe(text(cap));
      expect(lean().classes()).toContain(`fishing__hold--${state}`);
      // The only arrow is the key's own: the fish's side is ripples.
      expect(leans()).toEqual([side]);
      expect(wakes(".fishing__mark")).toEqual([pull.toLowerCase()]);
    }
  });

  it("asks for Space under the ring while the fish rests, green once it is reeled, with no arrow and no wake", async () => {
    await anchor();
    await fight({ pull: "Rest" });
    expect(cues()).toEqual(["reel"]);
    expect(page.find('.fishing__spot--under [data-cue="reel"]').text()).toBe(text("key_space"));
    expect(page.find('[data-cue="reel"]').classes()).toContain("fishing__hold--do");
    expect(leans()).toEqual([]);
    expect(wakes(".fishing__mark")).toEqual([]);

    await fight({ pull: "Rest", reeling: true });
    expect(page.find('[data-cue="reel"]').classes()).toContain("fishing__hold--done");
  });

  it("tells a run before it begins, in outline: its wake and the key to get ready on, beside what the fish does now", async () => {
    await anchor();
    await fight({ pull: "Rest", coming: "Left" });
    expect(cues()).toEqual(["lean:coming"]);
    expect(page.find('.fishing__spot--right [data-cue="lean"]').text()).toBe(text("key_d"));
    expect(ready().classes()).toContain("fishing__hold--coming");
    expect(leans()).toEqual(["right"]);
    expect(wakes(".fishing-wake--coming")).toEqual(["left"]);
    expect(wakes(".fishing__mark")).toEqual(["left"]);

    await fight({ pull: "Left", lean: 1, coming: "Right" });
    expect(cues()).toEqual(["lean:done", "lean:coming"]);
    expect(lean().text()).toBe(text("key_d"));
    expect(ready().text()).toBe(text("key_a"));
    expect(ready().attributes("data-side")).toBe("left");
    expect(leans()).toEqual(["right", "left"]);
    expect(wakes(".fishing__mark")).toEqual(["left", "right"]);
    expect(wakes(".fishing-wake--coming")).toEqual(["right"]);
  });

  it("orders Space let go in red while it is held into a run, the key to lean with beside it", async () => {
    await anchor();
    await fight({ pull: "Left", reeling: true });

    expect(cues()).toEqual(["lean:do", "let-go"]);
    const sign = page.find('.fishing__spot--under [data-cue="let-go"]');
    expect(sign.find("kbd.fishing__crossed").text()).toBe(text("key_space"));
    expect(sign.text()).toBe(`${text("key_space")}${text("let_go")}`);
    expect(sign.classes()).not.toContain("fishing__let-go--early");
    expect(lean().find(".fishing__crossed").exists()).toBe(false);
  });

  it("warns early, in amber, to let Space go when a dive is coming while the resting fish is reeled", async () => {
    await anchor();
    await fight({ pull: "Rest", coming: "Away", reeling: true });

    expect(cues()).toEqual(["let-go-early"]);
    const sign = page.find('.fishing__spot--under [data-cue="let-go-early"]');
    expect(sign.classes()).toContain("fishing__let-go--early");
    expect(sign.text()).toBe(`${text("key_space")}${text("let_go")}`);
    expect(wakes(".fishing-wake--coming")).toEqual(["away"]);
    expect(leans()).toEqual([]);
  });

  it("asks for no key through a dive: the wake over the ring and a calm word under it", async () => {
    await anchor();
    await fight({ pull: "Away" });

    expect(cues()).toEqual(["free"]);
    expect(page.find('.fishing__spot--under [data-cue="free"]').text()).toBe(text("let_run"));
    expect(page.find(".fishing__mark kbd").exists()).toBe(false);
    expect(leans()).toEqual([]);
    expect(wakes(".fishing__mark")).toEqual(["away"]);
  });

  it("finds what the float shows for every pull, lean and reel", () => {
    const key = (name, side, state) => ({ key: name, side, state });
    for (const [line, cue] of [
      [{ pull: "Rest", lean: 0, reeling: false }, { wake: null, lean: null, reel: "do", letGo: false }],
      [{ pull: "Rest", lean: 1, reeling: true }, { wake: null, lean: null, reel: "done", letGo: false }],
      [{ pull: "Left", lean: 0, reeling: false }, { wake: "left", lean: key("d", "right", "do"), reel: null, letGo: false }],
      [{ pull: "Left", lean: 1, reeling: false }, { wake: "left", lean: key("d", "right", "done"), reel: null, letGo: false }],
      [{ pull: "Left", lean: -1, reeling: true }, { wake: "left", lean: key("d", "right", "wrong"), reel: null, letGo: true }],
      [{ pull: "Right", lean: 0, reeling: true }, { wake: "right", lean: key("a", "left", "do"), reel: null, letGo: true }],
      [{ pull: "Right", lean: -1, reeling: false }, { wake: "right", lean: key("a", "left", "done"), reel: null, letGo: false }],
      [{ pull: "Right", lean: 1, reeling: false }, { wake: "right", lean: key("a", "left", "wrong"), reel: null, letGo: false }],
      [{ pull: "Away", lean: 1, reeling: false }, { wake: "away", lean: null, reel: null, letGo: false }],
      [{ pull: "Away", lean: 0, reeling: true }, { wake: "away", lean: null, reel: null, letGo: true }],
    ]) {
      expect(findCue({ ...line, coming: null }), JSON.stringify(line)).toEqual({ ...cue, ahead: null });
    }
  });

  it("finds the tell of every turn that is coming, and no key for the reel before one", () => {
    const ready = (name, side) => ({ key: name, side, state: "coming" });
    for (const [line, ahead] of [
      [{ pull: "Rest", coming: "Left", reeling: false }, { wake: "left", lean: ready("d", "right"), letGo: false }],
      [{ pull: "Rest", coming: "Right", reeling: true }, { wake: "right", lean: ready("a", "left"), letGo: true }],
      [{ pull: "Rest", coming: "Away", reeling: false }, { wake: "away", lean: null, letGo: false }],
      [{ pull: "Rest", coming: "Away", reeling: true }, { wake: "away", lean: null, letGo: true }],
      [{ pull: "Left", coming: "Right", reeling: false }, { wake: "right", lean: ready("a", "left"), letGo: false }],
      [{ pull: "Right", coming: "Left", reeling: true }, { wake: "left", lean: ready("d", "right"), letGo: false }],
      [{ pull: "Left", coming: "Away", reeling: true }, { wake: "away", lean: null, letGo: false }],
      [{ pull: "Away", coming: "Right", reeling: false }, { wake: "right", lean: ready("a", "left"), letGo: false }],
    ]) {
      const cue = findCue({ lean: 0, ...line });
      expect(cue.ahead, JSON.stringify(line)).toEqual(ahead);
      expect(cue.reel, JSON.stringify(line)).toBeNull();
    }
  });

  it("refuses a pull it does not know, in progress or coming, and a rest told as coming", () => {
    expect(() => findCue({ pull: "Up", coming: null, lean: 0, reeling: false })).toThrow(/Up/);
    expect(() => findCue({ pull: "Rest", coming: "Down", lean: 0, reeling: false })).toThrow(/Down/);
    expect(() => findCue({ pull: "Left", coming: "Rest", lean: 0, reeling: false })).toThrow(/never a rest/);
  });

  it("fills the outer ring round the float with the line's tension, red from the tick where the line is close to snapping", async () => {
    const turned = () => Number(page.find("[data-gauge] [data-tick]").attributes("transform").match(/rotate\(([\d.]+) /)[1]);
    await anchor();

    await fight({ tension: 0, tensionWarn: 0.8 });
    const whole = dash("tension", "track");
    const sweep = (whole / (2 * Math.PI * Number(arc("tension", "track").attributes("r")))) * 360;
    const tickBefore = turned();
    expect(whole).toBeGreaterThan(0);
    expect(dash("tension", "fill")).toBe(0);
    expect(page.find(".fishing__mark--fight .fishing__ring").exists()).toBe(false);
    expect(page.find("[data-gauge]").classes()).not.toContain("fishing-gauge--red");

    await fight({ tension: 0.5, tensionWarn: 0.8 });
    expect(dash("tension", "fill")).toBeCloseTo(whole / 2, 0);
    expect(dash("tension", "danger")).toBeCloseTo(whole * 0.2, 0);
    expect(Number(arc("tension", "danger").attributes("stroke-dashoffset"))).toBeCloseTo(-whole * 0.8, 0);
    expect(page.find('[data-arc="tension"]').attributes()).toMatchObject({ role: "meter", "aria-label": "Line tension", "aria-valuenow": "0.5" });
    expect(page.find("[data-gauge]").classes()).not.toContain("fishing-gauge--red");

    await fight({ tension: 0.8, tensionWarn: 0.8 });
    expect(page.find("[data-gauge]").classes()).toContain("fishing-gauge--red");

    // The tick turns with where the red begins, by the same share of the ring as the fill.
    await fight({ tension: 1.4, tensionWarn: 0.5 });
    expect(dash("tension", "fill")).toBe(whole);
    expect(dash("tension", "danger")).toBeCloseTo(whole / 2, 0);
    expect(tickBefore - turned()).toBeCloseTo(0.3 * sweep, 0);
  });

  it("empties the thinner ring inside it as the fish tires", async () => {
    await anchor();
    await fight({ stamina: 1 });
    const whole = dash("strength", "track");
    expect(Number(arc("strength", "track").attributes("r"))).toBeLessThan(Number(arc("tension", "track").attributes("r")));
    expect(dash("strength", "fill")).toBe(whole);

    await fight({ stamina: 0.25 });
    expect(dash("strength", "fill")).toBeCloseTo(whole / 4, 0);
    expect(page.find('[data-arc="strength"]').attributes()).toMatchObject({ role: "meter", "aria-label": text("stamina"), "aria-valuenow": "0.25" });

    await fight({ stamina: 0 });
    expect(dash("strength", "fill")).toBe(0);
  });

  it("rings the float plainly outside the fight", async () => {
    await anchor();
    for (const view of [{}, { stage: "Waiting" }, { stage: "Bite", bites: 1 }]) {
      await show(view);
      expect(page.find(".fishing__mark .fishing__ring").exists()).toBe(true);
      expect(page.find("[data-gauge]").exists()).toBe(false);
      expect(page.find("[data-wake]").exists()).toBe(false);
      expect(page.find("[data-caption]").exists()).toBe(false);
    }
  });

  it("says under the gauge how heavy the fish feels and how far out it is, in one short line that keeps its place", async () => {
    await anchor();
    await fight({ distanceCm: 1240, feel: "Monster" });
    const under = () => [...page.find(".fishing__spot--under").element.children].map((part) => part.className.split(" ")[0]);

    expect(page.find('[data-caption="fish"]').text()).toBe(`${text("feel.Monster")}·12.4 m`);
    expect(page.find(".fishing__feel--monster").text()).toBe(text("feel.Monster"));
    expect(under()).toEqual(["fishing__caption", "fishing__slot"]);

    for (const changes of [{ pull: "Rest", distanceCm: 600 }, { pull: "Away", reeling: true }, { pull: "Rest", slack: 0.4 }]) {
      await fight(changes);
      expect(under(), JSON.stringify(changes)).toEqual(["fishing__caption", "fishing__slot"]);
    }

    await fight({ pull: "Rest", distanceCm: 600 });
    expect(page.find('[data-caption="fish"]').text()).toBe(`${text("feel.Fair")}·6.0 m`);
  });

  it("warns of a slack line in that line's place, only while it is slack on a resting fish", async () => {
    await anchor();
    await fight({ pull: "Rest", slack: 0 });
    expect(page.find('[data-caption="slack"]').exists()).toBe(false);

    await fight({ pull: "Rest", slack: 0.6, tension: 0.02 });
    expect(page.find('[role="alert"]').text()).toBe(text("slack"));
    expect(page.find('[data-caption="slack"] .fishing__slack span').attributes("style")).toContain("width: 60%");
    expect(page.find('[data-caption="fish"]').exists()).toBe(false);
    expect(cues()).toEqual(["reel"]);

    await fight({ pull: "Left", slack: 0.6, tension: 0.02 });
    expect(page.find('[data-caption="slack"]').exists()).toBe(false);
    expect(page.find('[data-caption="fish"]').exists()).toBe(true);
  });

  it("keeps the float's marks in the middle when the float is out of the picture, but marks no cast that is", async () => {
    await show({});
    expect(mark().exists()).toBe(false);
    await anchor(0.3, 0.4);
    await game.emit("Anchor", -1, -1, false);
    expect(mark().exists()).toBe(false);

    for (const view of [{ stage: "Waiting" }, { stage: "Bite", bites: 1 }, { stage: "Fight", bites: 1, fight: FIGHT }]) {
      await show(view);
      expect(mark().attributes("style")).toContain("--x: 50%");
      expect(mark().attributes("style")).toContain("--y: 60%");
    }

    expect(lean().text()).toBe(text("key_d"));
    await anchor(0.3, 0.4);
    expect(mark().attributes("style")).toContain("--x: 30%");

    await rest({ kind: "Caught", species: "Pike", name: "Pike", lengthCm: 84, grams: 4446, xp: 31 });
    expect(mark().exists()).toBe(false);
  });

  it("shows a catch on its card: the painted fish, its size, the trophy, the record, the experience and the level", async () => {
    await rest(
      { kind: "Caught", species: "GoldenCarp", name: "Emperor's Golden Carp", lengthCm: 88, grams: 11176, trophy: true, record: true, rare: true, xp: 270, levelUp: 46 },
    );

    expect(card().find(".fishing-card__eyebrow").text()).toBe(text("card.caught"));
    expect(card().find(".fishing-card__name").text()).toBe("Emperor's Golden Carp");
    expect(card().find(".fishing-card__picture img").attributes("src")).toContain("goldencarp");
    expect(card().find("[data-length]").text()).toBe("88 cm");
    expect(card().find("[data-weight]").text()).toBe("11.2 kg");
    expect(card().findAll("[data-badge]").map((badge) => badge.text())).toEqual([text("trophy"), text("record"), text("rare")]);
    expect(card().find("[data-xp]").text()).toBe("+270 fishing experience");
    expect(card().find("[data-level]").text()).toBe("Fishing level 46!");
    expect(card().classes()).toContain("fishing-card--rare");
    // The card says it all: nothing else on the page names the catch.
    expect(parts()).toEqual(["fishing__legend", "fishing-gear", "fishing-card"]);
  });

  it("keeps a catch's card for as long as the catch is held up, and takes it away once it is held no more", async () => {
    const pike = { kind: "Caught", species: "Pike", name: "Pike", lengthCm: 84, grams: 4446, xp: 31 };
    await rest(pike);
    await vi.advanceTimersByTimeAsync(CARD_SHOWN_MS * 3);
    expect(card().exists()).toBe(true);

    await show({ stage: "Aim", outcome: { number: 1, ...NOTHING, ...pike } });
    expect(card().exists()).toBe(false);

    // Cast on before the card's time is up, it stays that time out, as a loss's card does.
    await rest({ number: 2, ...pike });
    await vi.advanceTimersByTimeAsync(CARD_SHOWN_MS - 1000);
    await show({ stage: "Aim", outcome: { number: 2, ...NOTHING, ...pike } });
    expect(card().exists()).toBe(true);
    await vi.advanceTimersByTimeAsync(1000);
    expect(card().exists()).toBe(false);
  });

  it("takes a loss's card away when its time is up", async () => {
    await rest({ kind: "LostSnapped", species: "Pike", name: "Pike" });
    await vi.advanceTimersByTimeAsync(CARD_SHOWN_MS - 1);
    expect(card().exists()).toBe(true);
    await vi.advanceTimersByTimeAsync(1);
    expect(card().exists()).toBe(false);
  });

  it("offers the next cast on Space and the fish's release on R, with the xp it gives, while a fish is held up", async () => {
    await rest({ kind: "Caught", species: "Pike", name: "Pike", lengthCm: 84, grams: 4446, xp: 1200, releaseXp: 1400 });

    expect(legend()).toEqual([`${text("key_space")}${text("keys.next")}`, `${text("key_release")}let it go, +1,400 xp`, STOP]);
  });

  it("offers no release for a find, a fish that cannot be let go or a loss", async () => {
    const next = `${text("key_space")}${text("keys.next")}`;
    await rest({ kind: "Found", name: "Pearl", xp: 3 });
    expect(legend()).toEqual([next, STOP]);

    await rest({ number: 2, kind: "Caught", species: "Pike", name: "Pike", lengthCm: 84, grams: 4446, xp: 31 });
    expect(legend()).toEqual([next, STOP]);

    await rest({ number: 3, kind: "LostSnapped", species: "Pike", name: "Pike" });
    expect(legend()).toEqual([STOP]);
  });

  it("turns the card of a fish let go, with all it earned, and offers neither key again", async () => {
    await rest({ kind: "Caught", species: "Pike", name: "Pike", lengthCm: 84, grams: 4446, trophy: true, xp: 31, releaseXp: 10 });
    vi.advanceTimersByTime(CARD_SHOWN_MS - 1000);
    await rest({ kind: "Released", species: "Pike", name: "Pike", lengthCm: 84, grams: 4446, trophy: true, xp: 41, levelUp: 8 });

    expect(card().attributes("data-kind")).toBe("Released");
    expect(card().find(".fishing-card__eyebrow").text()).toBe(text("card.released"));
    expect(card().find(".fishing-card__name").text()).toBe("Pike");
    expect(card().find("[data-length]").text()).toBe("84 cm");
    expect(card().find("[data-xp]").text()).toBe("+41 fishing experience");
    expect(card().find("[data-level]").text()).toBe("Fishing level 8!");
    expect(card().classes()).not.toContain("fishing-card--lost");
    expect(legend()).toEqual([STOP]);

    vi.advanceTimersByTime(CARD_SHOWN_MS - 1);
    await page.vm.$nextTick();
    expect(card().exists()).toBe(true);
    vi.advanceTimersByTime(1);
    await page.vm.$nextTick();
    expect(card().exists()).toBe(false);
  });

  it("takes the card of the last cast away when the next one lands, a loss's and a catch's alike", async () => {
    for (const [number, outcome] of [
      [1, { kind: "LostSnapped", species: "Pike", name: "Pike" }],
      [2, { kind: "Caught", species: "Pike", name: "Pike", lengthCm: 84, grams: 4446, xp: 31 }],
    ]) {
      const ended = { number, ...NOTHING, ...outcome };
      await rest({ number, ...outcome });
      expect(card().exists()).toBe(true);

      await show({ stage: "Aim", outcome: ended });
      expect(card().exists()).toBe(true);

      await show({ stage: "Waiting", outcome: ended });
      expect(card().exists()).toBe(false);

      // Its own time running out afterwards changes nothing, and the same outcome told again brings no card back.
      await show({ stage: "Waiting", nibbles: 1, outcome: ended });
      await vi.advanceTimersByTimeAsync(CARD_SHOWN_MS);
      expect(card().exists()).toBe(false);
    }
  });

  it("keeps the card while the line only waits on: a wait told again is no new cast", async () => {
    await show({ stage: "Waiting" });
    await rest({ kind: "LostEarly" });
    await show({ stage: "Aim", outcome: { number: 1, ...NOTHING, kind: "LostEarly" } });
    await show({ stage: "Aim", outcome: { number: 1, ...NOTHING, kind: "LostEarly" } });

    expect(card().exists()).toBe(true);
  });

  it("weighs a small fish in grams", async () => {
    await rest({ kind: "Caught", species: "Betty", name: "River Betty", lengthCm: 12, grams: 19, xp: 6 });

    expect(page.find("[data-weight]").text()).toBe("19 g");
    expect(page.find("[data-badge]").exists()).toBe(false);
    expect(page.find("[data-level]").exists()).toBe(false);
  });

  it("shows a find without a size, and the same outcome again only once", async () => {
    const found = { kind: "Found", name: "Flawless Pearl", xp: 3 };
    await rest(found);
    expect(page.find(".fishing-card__eyebrow").text()).toBe(text("card.found"));
    expect(page.find(".fishing-card__picture--find").exists()).toBe(true);
    expect(page.find(".fishing-card__size").exists()).toBe(false);

    await vi.advanceTimersByTimeAsync(CARD_SHOWN_MS);
    await show({ stage: "Aim", outcome: { number: 1, ...NOTHING, ...found } });
    expect(card().exists()).toBe(false);
    await show({ stage: "Aim", outcome: { number: 1, ...NOTHING, ...found } });
    expect(card().exists()).toBe(false);
  });

  it("names each way a fish gets away once, on its card", async () => {
    const kinds = ["LostEarly", "LostNibble", "LostLate", "LostSnapped", "LostSlack", "LostRunaway"];
    for (const [index, kind] of kinds.entries()) {
      const name = text(kind.replace(/^Lost/, "lost_").toLowerCase());
      await rest({ number: index + 1, kind });
      expect(page.find(".fishing-card__eyebrow").text()).toBe(text("card.lost"));
      expect(page.find(".fishing-card__name").text()).toBe(name);
      expect(card().classes()).toContain("fishing-card--lost");
      expect(page.text().split(name)).toHaveLength(2);
      expect(legend()).toEqual([STOP]);
    }
  });

  it("says what a loss cost: the rod worn down and the lure gone", async () => {
    await rest({ kind: "LostRunaway", species: "Longfin", name: "Abecean Longfin", rod: "Broken", baitLost: true });

    expect(card().find(".fishing-card__lost-name").text()).toBe("Abecean Longfin");
    expect(card().find("[data-rod]").text()).toBe(text("rod_now.Broken"));
    expect(card().find("[data-bait]").text()).toBe(text("lure_lost"));
  });

  it("keeps the rod, the bait and the skill in the corner", async () => {
    await show({});

    const gear = page.find(".fishing-gear");
    expect(gear.find('[data-gear="rod"] .fishing-gear__name').text()).toBe("Fishing Rod (Worn)");
    expect(gear.find(".fishing-gear__condition--worn").text()).toBe(text("condition.Worn"));
    expect(gear.find('[data-gear="rod"]').text()).toContain("casts 7 m");
    expect(gear.find('[data-gear="rod"] img').attributes("src")).toContain("rod");
    expect(gear.find('[data-gear="bait"] .fishing-gear__name').text()).toBe("Fishing Worms");
    expect(gear.find('[data-gear="bait"] img').attributes("src")).toContain("worms");
    expect(gear.find('[data-gear="bait"]').text()).toContain("12 left");
    expect(gear.find('[data-gear="skill"]').text()).toContain("level 7");
    expect(gear.find(".fishing-gear__xp span").attributes("style")).toContain("width: 64.5%");
    expect(gear.find(".fishing-gear__xp-text").text()).toBe("40 / 62 xp");
  });

  it("says when no bait is on the hook", async () => {
    await show({ bait: null });

    expect(page.find('[data-gear="bait"] .fishing-gear__name').text()).toBe(text("bait_none"));
    expect(page.find('[data-gear="bait"] img').exists()).toBe(false);
  });

  it("shows a bare hook, naming the bait that ran out, once none of it is left", async () => {
    await show({ bait: { kind: "CrabMeat", name: "Crab Meat", count: 0 } });

    const row = page.find('[data-gear="bait"]');
    expect(row.find(".fishing-gear__name").text()).toBe(text("bait_none"));
    expect(row.find("img").exists()).toBe(false);
    expect(row.find("[data-bait-out]").text()).toBe(text("bait_out").replace("{bait}", "Crab Meat"));
    expect(row.text()).not.toContain("0 left");
  });

  it("goes when the fishing ends, the power with it", async () => {
    await show({});
    await game.emit("Charge", true, CHARGE_UP_MS);
    await game.emit("Ended");
    await vi.advanceTimersByTimeAsync(CHARGE_UP_MS);

    expect(page.find(".fishing").exists()).toBe(false);
  });

  it("takes no focus and holds nothing a key could reach", async () => {
    await anchor();
    await fight({});

    expect(page.findAll("button, input, [tabindex]")).toHaveLength(0);
  });

  it("speaks Polish when the game says so", async () => {
    const polish = (key) => pl[`ui.fishing.${key}`];
    await game.emit("Locale", "pl");
    await anchor();
    await fight({ distanceCm: 1240, reeling: true });

    expect(page.find('[data-caption="fish"]').text()).toBe(`${polish("feel.Fair")}·12,4 m`);
    expect(page.find('[data-arc="tension"]').attributes("aria-label")).toBe(polish("tension"));
    expect(page.find('[data-cue="let-go"]').text()).toBe(`${polish("key_space")}${polish("let_go")}`);
    expect(legend()).toEqual([`${polish("key_space")}${polish("keys.reel")}`, `${polish("key_sides")}${polish("keys.lean")}`, `${polish("key_stop")}${polish("keys.stop")}`]);

    await fight({ pull: "Away" });
    expect(page.find('[data-cue="free"]').text()).toBe(polish("let_run"));
    await fight({ pull: "Rest", slack: 0.5 });
    expect(page.find('[data-caption="slack"]').text()).toBe(polish("slack"));
  });
});

describe("the fishing page's texts", () => {
  // A text is read by its name (t.nibble, "keys.stop") or by a name built on a stem (`feel.${...}`).
  const STEMS = [...SOURCES.matchAll(/`([a-z_]+[._])\$\{/g)].map(([, stem]) => stem);
  const isRead = (key) => new RegExp(`\\bt(\\.value)?\\.${key}\\b|["']${key.replace(".", "\\.")}["']`).test(SOURCES) || STEMS.some((stem) => key.startsWith(stem));

  it("are the same keys in English and in Polish", () => {
    expect(Object.keys(pl).sort()).toEqual(Object.keys(en).sort());
  });

  it("are each read by the page's own files", () => {
    const keys = Object.keys(en).map((key) => key.replace("ui.fishing.", ""));

    expect(STEMS).toEqual(expect.arrayContaining(["feel.", "twitch.", "key_", "keys.", "card.", "condition.", "rod_now."]));
    expect(keys.filter((key) => !isRead(key))).toEqual([]);
    expect(isRead("order.held")).toBe(false);
    expect(isRead("waiting")).toBe(false);
  });

  it("are there for every name the page's files read", () => {
    const named = [...SOURCES.matchAll(/\bt(?:\.value)?(?:\.([a-z_]+)\b|\[["']([\w.]+)["']\])/g)].map(([, plain, quoted]) => plain ?? quoted).filter((key) => key !== "value");

    expect(named.length).toBeGreaterThan(30);
    expect([...new Set(named)].filter((key) => !text(key))).toEqual([]);
  });

  it("name every feel, condition, wear and twitch the server sends", () => {
    const names = {
      feel: ["Small", "Fair", "Heavy", "Monster"],
      condition: ["Good", "Worn", "Damaged", "Broken"],
      rod_now: ["Worn", "Damaged", "Broken"],
      twitch: ["Drew", "Troubled", "Provoked", "Spooked"],
    };
    const missing = Object.entries(names).flatMap(([group, values]) => values.map((value) => `${group}.${value}`).filter((key) => !text(key) || !pl[`ui.fishing.${key}`]));

    expect(missing).toEqual([]);
  });

  it("keep what stands at the float and each key's name to three words at most, to be read in a glance", () => {
    const short = ["let_go", "let_run", "slack", "feel.Small", "feel.Fair", "feel.Heavy", "feel.Monster", "keys.twitch", "keys.strike", "keys.reel", "keys.lean", "keys.next", "keys.stop"];
    const long = [en, pl].flatMap((texts) => short.map((key) => texts[`ui.fishing.${key}`]).filter((words) => words.split(" ").length > 3));

    expect(long).toEqual([]);
  });
});
