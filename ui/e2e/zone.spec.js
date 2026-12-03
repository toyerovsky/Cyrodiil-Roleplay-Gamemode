import { test, expect, screenshot } from "./fixtures.js";

// The game's own message is about this tall at 1080p: the large name is twice it, the small one three quarters.
const GAME_MESSAGE_PX = 28;
const DRAWN_FOR_ROOT_PX = 16;
const TOLERANCE_PX = 1;

// Where the game's compass starts at 1080p: the small name ends above it.
const COMPASS_TOP_PX = 46;

// The size as drawn: the name is scaled down for the corner.
const readBox = (page) => page.getByRole("status").evaluate((element) => {
  const { left, right, bottom } = element.getBoundingClientRect();
  const style = getComputedStyle(element);
  return { left, right, bottom, size: parseFloat(style.fontSize) * new DOMMatrix(style.transform).a };
});

// How much smaller than at 1080p the window draws everything.
const readScale = (page, drawnFor) => page.evaluate((px) => parseFloat(getComputedStyle(document.documentElement).fontSize) / px, drawnFor);

test("a zone just entered is named large, in its colour, low in the middle", async ({ page }, testInfo) => {
  await page.goto("/zone/index.html");
  const name = page.getByRole("status");
  await expect(name).toHaveText("Great Forest, levels 11-13");
  await expect(name).toHaveCSS("color", "rgb(247, 180, 87)");
  await expect(name).toHaveCSS("font-family", /Kingthings Petrock/);

  const { width, height } = page.viewportSize();
  const scale = await readScale(page, DRAWN_FOR_ROOT_PX);
  const box = await readBox(page);
  expect(Math.abs((box.left + box.right) / 2 - width / 2)).toBeLessThanOrEqual(TOLERANCE_PX);
  expect(box.left).toBeGreaterThan(0);
  expect(box.bottom).toBeGreaterThan(height * 0.7);
  expect(Math.abs(box.size - GAME_MESSAGE_PX * 2 * scale)).toBeLessThanOrEqual(TOLERANCE_PX);
  await screenshot(page, testInfo, "zone-banner");
});

test("the name moves over the compass at the top, small and plain, and stays", async ({ page }, testInfo) => {
  await page.goto("/zone/index.html#move");
  const name = page.getByRole("status");
  await expect(name).toHaveAttribute("data-stage", "label");
  await expect(name).toHaveCSS("color", "rgb(233, 223, 198)");

  const { width } = page.viewportSize();
  const scale = await readScale(page, DRAWN_FOR_ROOT_PX);
  await expect.poll(async () => Math.abs((await readBox(page)).size - GAME_MESSAGE_PX * 0.75 * scale)).toBeLessThanOrEqual(TOLERANCE_PX);
  const box = await readBox(page);
  expect(Math.abs((box.left + box.right) / 2 - width / 2)).toBeLessThanOrEqual(TOLERANCE_PX);
  expect(box.bottom).toBeLessThanOrEqual(COMPASS_TOP_PX * scale);
  await screenshot(page, testInfo, "zone-label");
});

test("Polish letters are the same face, and the name never takes a click from the game", async ({ page }, testInfo) => {
  await page.goto("/zone/index.html#polish");
  const name = page.getByRole("status");
  await expect(name).toHaveText("Złote Wybrzeże, poziomy 18+");
  await page.evaluate(() => document.fonts.ready);
  expect(await page.evaluate(() => document.fonts.check('56px "Kingthings Petrock"', "Złote Wybrzeże"))).toBe(true);
  expect(await name.evaluate((element) => getComputedStyle(element).pointerEvents)).toBe("none");
  await screenshot(page, testInfo, "zone-polish");
});
