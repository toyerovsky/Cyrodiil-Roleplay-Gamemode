import { CARD_SHOWN_MS, NIBBLE_SHOWN_MS, TWITCH_SHOWN_MS } from "../fishing/moments.js";
import { test, expect, readTexts, screenshot, readSent, expectNoHorizontalOverflow, pauseClock } from "./fixtures.js";

const t = readTexts("ui.fishing");
const pl = readTexts("ui.fishing", "pl");
const CHARGE_UP_MS = 1100;
const CALM_IN_MS = 3500;
// A card's or a line's fade in or out, whose frames the paused clock gives too.
const LEAVE_MS = 1500;
// What shows behind the page in the game: a sunlit lake and a night sky, the hardest backgrounds for its text.
const SCENES = {
  lake: "linear-gradient(180deg, #bfe3ff 0%, #f4fbff 36%, #ffffff 44%, #a9d3ea 50%, #74b3d6 70%, #4f8fb5 100%)",
  night: "linear-gradient(180deg, #03050b 0%, #0a1428 55%, #0d1d30 70%, #060b14 100%)",
};

const LINE = {
  stage: "Aim",
  nibbles: 0,
  bites: 0,
  strikeWindowMs: 1000,
  fight: null,
  twitch: null,
  rod: { name: "Fishing Rod", tier: "Basic", condition: "Good", reachCm: 700 },
  bait: { kind: "Worms", name: "Fishing Worms", count: 12 },
  skill: { level: 45, xp: 280, xpNext: 290 },
  outcome: null,
};
const FIGHT = { tension: 0.42, tensionWarn: 0.8, stamina: 0.7, distanceCm: 640, pull: "Left", coming: null, lean: 0, reeling: false, slack: 0, feel: "Heavy" };
const CALM = { count: 0, last: "None", calmInMs: 0, spent: false };
const PIKE = { number: 1, kind: "Caught", species: "Pike", name: "Pike", lengthCm: 84, grams: 4446, trophy: true, record: false, xp: 31, levelUp: null, rare: false, rod: null, baitLost: false, releaseXp: 10 };

async function setScene(page, scene) {
  await page.evaluate((background) => (document.documentElement.style.background = background), SCENES[scene]);
}

async function tell(page, name, ...args) {
  await page.evaluate(([message, values]) => window.__readym.emit(message, ...values), [name, args]);
}

const showLine = (page, view) => tell(page, "State", JSON.stringify({ ...LINE, ...view }));
const showFight = (page, fight) => showLine(page, { stage: "Fight", bites: 1, fight: { ...FIGHT, ...fight } });

async function openLine(page, scenario) {
  await page.goto(`/fishing/index.html${scenario ? `?shot=${scenario}#${scenario}` : ""}`);
  await expect.poll(() => readSent(page, "FishingReady")).toHaveLength(1);
  await expect(page.locator(".fishing__legend")).toBeVisible();
}

const legend = (page) => page.locator(".fishing__legend-key");
const key = (name, label) => `${t(name)}${t(label)}`;
const STOP = key("key_stop", "keys.stop");

const AT_FLOAT = [".fishing-gauge", "[data-wake]", "[data-cue]", "[data-caption]", "[data-say]", "[data-reach]"];
const PANELS = [".fishing__legend", ".fishing__cast", ".fishing-gear", ".fishing-card"];
// Two boxes that only touch, as the browser rounds them.
const TOUCHING_PX = 0.5;
// The gauge's ring is open at the bottom: the last twelfth of its box is empty, and its reading stands there.
const GAUGE_DRAWN = 11 / 12;

async function listBoxes(page, parts) {
  return page.evaluate(
    ([selectors, gauge]) =>
      selectors.flatMap((part) =>
        [...document.querySelectorAll(part)].map((found) => {
          // A drawing's strokes are boxed too widely by the browser: its lines are measured as drawn.
          if (found instanceof SVGGElement) {
            const [drawn, onScreen] = [found.getBBox(), found.getScreenCTM()];
            return [part, { x: drawn.x * onScreen.a + onScreen.e, y: drawn.y * onScreen.d + onScreen.f, width: drawn.width * onScreen.a, height: drawn.height * onScreen.d }];
          }

          const { x, y, width, height } = found.getBoundingClientRect();
          return [part, { x, y, width, height: part === ".fishing-gauge" ? height * gauge : height }];
        }),
      ),
    [parts, GAUGE_DRAWN],
  );
}

function expectOnScreen(boxes, viewport) {
  for (const [part, box] of boxes) {
    expect(box.x, `${part} from the left`).toBeGreaterThanOrEqual(0);
    expect(box.y, `${part} from the top`).toBeGreaterThanOrEqual(0);
    expect(box.x + box.width, `${part} to the right`).toBeLessThanOrEqual(viewport.width);
    expect(box.y + box.height, `${part} to the bottom`).toBeLessThanOrEqual(viewport.height);
  }
}

// Nothing off the screen or scrolling sideways, the card's picture over none of its lines, the keys in one line.
async function expectWithinScreen(page) {
  // A card that leaves as the next one comes is not looked at.
  const picture = page.locator(".fishing-card__picture").last();
  if ((await picture.count()) > 0) {
    const bottom = await picture.evaluate((element) => (element.querySelector("img") ?? element).getBoundingClientRect().bottom);
    const next = await picture.evaluate((element) => element.nextElementSibling?.getBoundingClientRect().top ?? Infinity);
    expect(bottom, "the card's picture over its lines").toBeLessThanOrEqual(next + 1);
  }

  expectOnScreen(await listBoxes(page, [...PANELS, ...AT_FLOAT]), page.viewportSize());
  for (const part of PANELS) {
    if ((await page.locator(part).count()) > 0) await expectNoHorizontalOverflow(page, part);
  }

  const tops = await legend(page).evaluateAll((keys) => keys.map((each) => Math.round(each.getBoundingClientRect().top)));
  expect(new Set(tops).size, "the keys in one line").toBe(1);
}

// What is drawn at the float is whole on the screen, covers nothing else drawn there and stays off the line of keys.
async function expectFloatClear(page) {
  const boxes = await listBoxes(page, [...AT_FLOAT, ".fishing__legend"]);
  expectOnScreen(boxes, page.viewportSize());
  for (const [index, [part, box]] of boxes.entries()) {
    for (const [other, next] of boxes.slice(index + 1)) {
      const reach = Math.min(box.x + box.width - next.x, next.x + next.width - box.x, box.y + box.height - next.y, next.y + next.height - box.y);
      expect(reach, `${part} over ${other}`).toBeLessThanOrEqual(TOUCHING_PX);
    }
  }
}

test("a whole bite from the cast to the catch, as the game tells it", async ({ page }, testInfo) => {
  await page.clock.install();
  await openLine(page, "");
  await pauseClock(page);
  await setScene(page, "lake");
  const cast = page.locator(".fishing__cast");
  await expect(cast.locator(".fishing__power-end")).toHaveText(["1.5 m", "7 m"]);
  await expect(cast.locator(".fishing__hint")).toHaveText(t("aim_hint"));
  await expect(legend(page)).toHaveText([key("key_space", "keys.cast"), STOP]);
  await expect(page.locator("[data-reach]")).toHaveCount(0);

  await tell(page, "Charge", true, CHARGE_UP_MS);
  await page.clock.runFor(CHARGE_UP_MS * 0.7);
  const power = page.getByRole("meter", { name: t("power") });
  await expect.poll(async () => Number(await power.getAttribute("aria-valuenow"))).toBeGreaterThan(0.6);
  await expect(page.locator("[data-reach]")).toHaveText(/^[5-6]\.[05] m$/);
  await expect(page.locator(".fishing__mark--charging .fishing__ring")).toBeVisible();
  await expectWithinScreen(page);
  await screenshot(page, testInfo, "fishing-charging-lake");

  await page.clock.runFor(CHARGE_UP_MS * 0.6);
  await expect.poll(async () => Number(await power.getAttribute("aria-valuenow"))).toBeLessThan(0.95);
  await tell(page, "Charge", false, 0);
  await showLine(page, { stage: "Waiting" });
  await expect(cast).toHaveCount(0);
  await expect(legend(page)).toHaveText([STOP]);
  await expect(page.locator("[data-say]")).toHaveCount(0);

  await showLine(page, { stage: "Waiting", nibbles: 1 });
  const said = page.locator("[data-say]");
  await page.clock.runFor(NIBBLE_SHOWN_MS / 2);
  await expect(said).toHaveText(t("nibble"));
  await expect(said).toHaveCSS("opacity", "1");
  await expectFloatClear(page);
  await expectWithinScreen(page);
  await screenshot(page, testInfo, "fishing-nibble-lake");
  await page.clock.runFor(NIBBLE_SHOWN_MS / 2 + LEAVE_MS);
  await expect(said).toHaveCount(0);

  await showLine(page, { stage: "Bite", nibbles: 1, bites: 1 });
  await tell(page, "Anchor", 0.5, 0.62, true);
  await expect(page.locator(".fishing__mark--bite .fishing__ring")).toBeVisible();
  await expect(page.locator('[data-cue="strike"]')).toHaveText(t("key_space"));
  await expect(page.locator("[data-cue]")).toHaveCount(1);
  await expect(legend(page)).toHaveText([key("key_space", "keys.strike")]);

  const fightKeys = [key("key_space", "keys.reel"), key("key_sides", "keys.lean"), STOP];
  await showFight(page, {});
  const hold = page.locator('[data-cue="lean"]');
  const readMark = () => hold.locator("kbd").evaluate((cap) => getComputedStyle(cap, "::after").content);
  const gauge = page.locator("[data-gauge]");
  await expect(hold).toHaveText(t("key_d"));
  await expect(hold).toHaveClass(/fishing__hold--do/);
  expect(await readMark()).toBe("none");
  await expect(page.locator("[data-cue]")).toHaveCount(1);
  // The only arrow is the key's own, the way the rod leans.
  await expect(page.locator('[data-wake="left"]')).toBeVisible();
  await expect(page.locator(".fishing__mark [data-lean]")).toHaveCount(1);
  await expect(hold.locator('[data-lean="right"]')).toBeVisible();
  await expect(gauge).not.toHaveClass(/fishing-gauge--red/);
  await expect(page.locator('[data-caption="fish"]')).toHaveText(`${t("feel.Heavy")}·6.4 m`);
  await expect(legend(page)).toHaveText(fightKeys);
  const quiet = await page.locator(".fishing__legend").evaluate((line) => [...line.querySelectorAll("*")].map((part) => `${part.className} ${getComputedStyle(part).color}`));
  const [[, wakeBox]] = await listBoxes(page, ["[data-wake]"]);
  const [gaugeBox, holdBox] = [await gauge.boundingBox(), await hold.boundingBox()];
  const [capBox, arrowBox] = [await hold.locator("kbd").boundingBox(), await hold.locator("[data-lean]").boundingBox()];
  expect(wakeBox.x + wakeBox.width, "the fish's wake left of the gauge").toBeLessThanOrEqual(gaugeBox.x + TOUCHING_PX);
  expect(holdBox.x, "the key to hold right of the gauge").toBeGreaterThanOrEqual(gaugeBox.x + gaugeBox.width);
  expect(arrowBox.x, "the key's arrow outside the key").toBeGreaterThanOrEqual(capBox.x + capBox.width);
  await expectWithinScreen(page);
  await screenshot(page, testInfo, "fishing-run-lake");

  await showFight(page, { lean: 1 });
  await expect(hold).toHaveClass(/fishing__hold--done/);
  await expectWithinScreen(page);
  await screenshot(page, testInfo, "fishing-fight-lake");

  await setScene(page, "night");
  await showFight(page, { pull: "Right", lean: 1, reeling: true, tension: 0.9 });
  await expect(page.locator('[data-cue="let-go"]')).toHaveText(`${t("key_space")}${t("let_go")}`);
  await expect(hold).toHaveText(t("key_a"));
  await expect(hold).toHaveClass(/fishing__hold--wrong/);
  // The wrong lean is marked by more than its colour.
  expect(await readMark()).toBe('"!"');
  await expect(hold).toHaveAttribute("data-side", "left");
  await expect(hold.locator('[data-lean="left"]')).toBeVisible();
  await expect(page.locator('[data-wake="right"]')).toBeVisible();
  await expect(gauge).toHaveClass(/fishing-gauge--red/);
  // The line of keys is the same whatever the angler does.
  await expect(legend(page)).toHaveText(fightKeys);
  expect(await page.locator(".fishing__legend").evaluate((line) => [...line.querySelectorAll("*")].map((part) => `${part.className} ${getComputedStyle(part).color}`))).toEqual(quiet);
  await expectWithinScreen(page);
  await screenshot(page, testInfo, "fishing-strain-night");

  await showLine(page, {
    stage: "Rest",
    bites: 1,
    skill: { level: 46, xp: 2, xpNext: 296 },
    outcome: { ...PIKE, species: "GoldenCarp", name: "Emperor's Golden Carp", lengthCm: 88, grams: 11176, record: true, xp: 270, levelUp: 46, rare: true, releaseXp: 0 },
  });
  const card = page.locator("[data-card]");
  await page.clock.runFor(LEAVE_MS);
  await expect(card).toHaveCSS("opacity", "1");
  await expect(card.locator(".fishing-card__name")).toHaveText("Emperor's Golden Carp");
  await expect(card.locator("[data-badge]")).toHaveText([t("trophy"), t("record"), t("rare")]);
  await expect(card.locator("[data-level]")).toHaveText("Fishing level 46!");
  await expect(page.locator('[data-gear="skill"]')).toContainText("level 46");
  await expect(page.locator(".fishing__mark")).toHaveCount(0);
  await expect(legend(page)).toHaveText([key("key_space", "keys.next"), STOP]);
  await expectWithinScreen(page);
  await screenshot(page, testInfo, "fishing-rare-night");

  await showLine(page, { stage: "Aim", outcome: { number: 1, kind: "Caught" } });
  await expect(cast).toBeVisible();
  await expect(power).toHaveAttribute("aria-valuenow", "0");
  await expect(card).toHaveCount(1);

  await showLine(page, { stage: "Waiting", outcome: { number: 1, kind: "Caught" } });
  await page.clock.runFor(LEAVE_MS);
  await expect(card).toHaveCount(0);

  await tell(page, "Ended");
  await expect(page.locator(".fishing")).toHaveCount(0);
});

test("the bait is twitched once the water is calm, and the float says what came of it", async ({ page }, testInfo) => {
  await page.clock.install();
  await openLine(page, "waiting");
  await pauseClock(page);
  await setScene(page, "lake");
  const twitch = page.locator('[data-key="twitch"]');
  const mark = page.locator(".fishing__mark");
  const said = page.locator("[data-say]");
  await expect(legend(page)).toHaveText([key("key_sides", "keys.twitch"), STOP]);
  await expect(mark).toHaveClass(/fishing__mark--calm/);
  await expect(said).toHaveCount(0);
  await expectWithinScreen(page);
  await screenshot(page, testInfo, "fishing-calm-lake");

  for (const [index, [last, tone, scene]] of [
    ["Drew", "good", "lake"],
    ["Troubled", "bad", "night"],
    ["Provoked", "good", "night"],
  ].entries()) {
    await setScene(page, scene);
    await showLine(page, { stage: "Waiting", twitch: { ...CALM, count: index + 1, last, calmInMs: CALM_IN_MS } });
    await page.clock.runFor(TWITCH_SHOWN_MS / 2);
    await expect(said).toHaveText(t(`twitch.${last}`));
    await expect(said).toHaveClass(new RegExp(`fishing__say--${tone}`));
    await expect(said).toHaveCSS("opacity", "1");
    await expect(mark).toHaveClass(/fishing__mark--troubled/);
    await expectFloatClear(page);
    await expectWithinScreen(page);
    await screenshot(page, testInfo, `fishing-twitch-${last.toLowerCase()}-${scene}`);

    await page.clock.runFor(TWITCH_SHOWN_MS / 2 + LEAVE_MS);
    await expect(said).toHaveCount(0);
    await page.clock.runFor(CALM_IN_MS);
    await expect(mark).toHaveClass(/fishing__mark--calm/);
  }

  await setScene(page, "lake");
  await showLine(page, { stage: "Waiting", twitch: { ...CALM, count: 4, last: "Spooked", calmInMs: CALM_IN_MS, spent: true } });
  await page.clock.runFor(TWITCH_SHOWN_MS / 2);
  await expect(said).toHaveText(t("twitch.Spooked"));
  await expect(said).toHaveClass(/fishing__say--bad/);
  await expect(twitch).toHaveCount(0);
  await expect(legend(page)).toHaveText([STOP]);
  await expect(mark).not.toHaveClass(/fishing__mark--(calm|troubled)/);
  await expectWithinScreen(page);
  await screenshot(page, testInfo, "fishing-twitch-spooked-lake");
});

test("a fish held up is cast on from or let go, and its card says when it was", async ({ page }, testInfo) => {
  await page.clock.install();
  await openLine(page, "caught");
  await pauseClock(page);
  await setScene(page, "lake");
  await page.clock.runFor(LEAVE_MS);
  const card = page.locator("[data-card]");
  await expect(card).toHaveCSS("opacity", "1");
  await expect(card.locator(".fishing-card__eyebrow")).toHaveText(t("card.caught"));
  await expect(legend(page)).toHaveText([key("key_space", "keys.next"), `${t("key_release")}let it go, +10 xp`, STOP]);
  await expectWithinScreen(page);
  await screenshot(page, testInfo, "fishing-held-lake");

  // The card stays to be read for as long as the fish is held up.
  await page.clock.runFor(CARD_SHOWN_MS + LEAVE_MS);
  await expect(card).toHaveCount(1);

  await showLine(page, { stage: "Rest", bites: 1, outcome: { ...PIKE, kind: "Released", xp: 41, releaseXp: 0 } });
  await expect(card).toHaveCount(1);
  await expect(card.locator(".fishing-card__eyebrow")).toHaveText(t("card.released"));
  await expect(card.locator(".fishing-card__name")).toHaveText("Pike");
  await expect(card.locator("[data-xp]")).toHaveText("+41 fishing experience");
  await expect(legend(page)).toHaveText([STOP]);
  await setScene(page, "night");
  await expectWithinScreen(page);
  await screenshot(page, testInfo, "fishing-let-go-night");

  await showLine(page, { stage: "Aim", outcome: { number: 1, kind: "Released" } });
  await expect(page.locator(".fishing__cast")).toBeVisible();
  await page.clock.runFor(CARD_SHOWN_MS + LEAVE_MS);
  await expect(card).toHaveCount(0);
});

test("every way a fish gets away is named on its card, with what it cost the gear", async ({ page }, testInfo) => {
  for (const [scenario, name, scene] of [
    ["lostearly", "lost_early", "lake"],
    ["lostnibble", "lost_nibble", "night"],
    ["lostlate", "lost_late", "lake"],
    ["snapped", "lost_snapped", "night"],
    ["slipped", "lost_slack", "lake"],
    ["runaway", "lost_runaway", "lake"],
  ]) {
    await openLine(page, scenario);
    await setScene(page, scene);
    await expect(page.locator(".fishing-card__eyebrow")).toHaveText(t("card.lost"));
    await expect(page.locator(".fishing-card__name")).toHaveText(t(name));
    await expect(page.getByText(t(name))).toHaveCount(1);
    await expect(legend(page)).toHaveText([STOP]);
    await expect(page.locator("[data-card]")).toHaveCSS("opacity", "1");
    await expectWithinScreen(page);
    await screenshot(page, testInfo, `fishing-${scenario}-${scene}`);
  }

  await expect(page.locator("[data-rod]")).toHaveText(t("rod_now.Broken"));
  await expect(page.locator("[data-bait]")).toHaveText(t("lure_lost"));

  await openLine(page, "snapped");
  await expect(page.locator("[data-rod]")).toHaveText(t("rod_now.Damaged"));
  await expect(page.locator('[data-gear="bait"] .fishing-gear__name')).toHaveText(t("bait_none"));
});

// Each state the tests above take no picture of, the marks drawn on the water over both the lake and the night.
const SHOTS = [
  ["", "lake"],
  ["charging", "night"],
  ["waiting", "night"],
  ["troubled", "lake"],
  ["bite", "lake"],
  ["bite", "night"],
  ["run", "night"],
  ["fight", "night"],
  ["wrongway", "lake"],
  ["wrongway", "night"],
  ["force", "lake"],
  ["strain", "lake"],
  ["dive", "night"],
  ["forcedive", "lake"],
  ["reel", "lake"],
  ["rest", "night"],
  ["slack", "lake"],
  ["monster", "night"],
  ["coming", "lake"],
  ["coming", "night"],
  ["comingheld", "lake"],
  ["comingheld", "night"],
  ["comingdive", "night"],
  ["comingturn", "lake"],
  ["comingturn", "night"],
  ["rare", "lake"],
  ["found", "night"],
  ["nobait", "lake"],
];
for (const [scenario, scene] of SHOTS) {
  test(`#${scenario || "aim"} over the ${scene} keeps within the screen`, async ({ page }, testInfo) => {
    // A key that beats is measured where it stands, not mid-beat.
    await page.emulateMedia({ reducedMotion: "reduce" });
    await openLine(page, scenario);
    await setScene(page, scene);
    await expectFloatClear(page);
    await expectWithinScreen(page);
    await screenshot(page, testInfo, `fishing-${scenario || "aim"}-${scene}`);
  });
}

test("the float's marks stay whole and clear of the keys wherever the float is, in English and in Polish", async ({ page }, testInfo) => {
  await page.emulateMedia({ reducedMotion: "reduce" });
  await page.clock.install();
  await openLine(page, "run");
  await pauseClock(page);
  await setScene(page, "lake");
  const CORNERS = { topleft: [0.02, 0.02], topright: [0.98, 0.03], lowleft: [0.01, 0.97], lowright: [0.99, 0.99] };
  const places = [[0.5, 0.6], [0.5, 0.7], ...Object.values(CORNERS), [0.5, 1.2], [-0.3, 0.5]];
  const states = [
    { stage: "Fight", bites: 1, fight: { ...FIGHT, lean: 0, reeling: true, tension: 0.84 } },
    { stage: "Fight", bites: 1, fight: { ...FIGHT, pull: "Right", lean: 1, feel: "Monster", distanceCm: 2360 } },
    { stage: "Fight", bites: 1, fight: { ...FIGHT, pull: "Away", lean: 0 } },
    { stage: "Fight", bites: 1, fight: { ...FIGHT, pull: "Rest", lean: 0, slack: 0.7, tension: 0.02 } },
    { stage: "Fight", bites: 1, fight: { ...FIGHT, lean: 1, coming: "Right", reeling: true } },
    { stage: "Fight", bites: 1, fight: { ...FIGHT, pull: "Rest", coming: "Left", lean: 0, reeling: true } },
    { stage: "Bite", bites: 1 },
    { stage: "Waiting", twitch: { ...CALM, count: 1, last: "Troubled", calmInMs: CALM_IN_MS } },
  ];

  for (const locale of ["en", "pl"]) {
    await tell(page, "Locale", locale);
    for (const [index, state] of states.entries()) {
      // A wait told before each state: the twitch counts anew, so its line shows again.
      await showLine(page, { stage: "Waiting", twitch: CALM });
      await showLine(page, state);
      await page.clock.runFor(TWITCH_SHOWN_MS / 2);
      for (const [x, y] of places) {
        await tell(page, "Anchor", x, y, true);
        await expectFloatClear(page);
      }

      await expectWithinScreen(page);

      // One picture a corner, of the states with the most hung on the float, in the longer language.
      const [corner, place] = Object.entries(CORNERS)[index] ?? [];
      if (locale === "pl" && corner) {
        await tell(page, "Anchor", ...place, true);
        await screenshot(page, testInfo, `fishing-edge-${corner}`);
      }

      await page.clock.runFor(TWITCH_SHOWN_MS + LEAVE_MS);
    }
  }

  await showLine(page, states[0]);
  await tell(page, "Anchor", 0.5, 0.7, true);
  await expect(page.locator('[data-cue="let-go"]')).toHaveText(`${pl("key_space")}${pl("let_go")}`);
  await expect(page.locator('[data-caption="fish"]')).toHaveText(`${pl("feel.Heavy")}·6,4 m`);
  await expect(legend(page)).toHaveText([`${pl("key_space")}${pl("keys.reel")}`, `${pl("key_sides")}${pl("keys.lean")}`, `${pl("key_stop")}${pl("keys.stop")}`]);
  await setScene(page, "night");
  await screenshot(page, testInfo, "fishing-force-pl-night");

  // A float out of the picture leaves its marks in the middle.
  await tell(page, "Anchor", -1, -1, false);
  await expect(page.locator('[data-cue="let-go"]')).toBeVisible();
  await expectFloatClear(page);
  await expectWithinScreen(page);
  await screenshot(page, testInfo, "fishing-unseen-night");
});

test("the keys stand in one line at the bottom in every stage, in English and in Polish", async ({ page }, testInfo) => {
  await openLine(page, "");
  await setScene(page, "night");
  const stages = [
    ["aim", {}],
    ["wait", { stage: "Waiting", twitch: CALM }],
    ["bite", { stage: "Bite", bites: 1 }],
    ["fight", { stage: "Fight", bites: 1, fight: FIGHT }],
    ["held", { stage: "Rest", bites: 1, outcome: { ...PIKE, releaseXp: 1400 } }],
    ["lost", { stage: "Rest", bites: 1, outcome: { ...PIKE, kind: "LostSnapped" } }],
  ];

  for (const locale of ["en", "pl"]) {
    await tell(page, "Locale", locale);
    for (const [name, view] of stages) {
      await showLine(page, view);
      await tell(page, "Anchor", 0.5, 0.7, true);
      const line = await page.locator(".fishing__legend").boundingBox();
      const viewport = page.viewportSize();
      expect(Math.abs(line.x + line.width / 2 - viewport.width / 2), `${name}: the keys in the middle`).toBeLessThanOrEqual(1);
      expect(line.y, `${name}: the keys low`).toBeGreaterThan(viewport.height * 0.88);
      await expectFloatClear(page);
      await expectWithinScreen(page);
      if (locale === "pl") await screenshot(page, testInfo, `fishing-keys-pl-${name}`);
    }
  }
});

test("the page never takes a click or the focus from the game", async ({ page }) => {
  await openLine(page, "fight");
  const takesClicks = await page.evaluate(() =>
    [document.body, ".fishing", ".fishing__legend", ".fishing-gear", ".fishing__mark", ".fishing-gauge", "[data-cue]"]
      .map((part) => (typeof part === "string" ? document.querySelector(part) : part))
      .some((element) => getComputedStyle(element).pointerEvents !== "none"),
  );
  expect(takesClicks).toBe(false);

  await page.keyboard.press("Tab");
  expect(await page.evaluate(() => document.activeElement === document.body)).toBe(true);
});
