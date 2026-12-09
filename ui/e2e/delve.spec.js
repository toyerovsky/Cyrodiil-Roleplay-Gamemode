import { test, expect, screenshot, expectNoHorizontalOverflow, readSent } from "./fixtures.js";

// The plate stands over the game's health bar, which starts about 91% down the screen.
const HEALTH_TOP_SHARE = 0.91;
const TOLERANCE_PX = 1;
const SMALLEST_TEXT_PX = 14;


const readPlate = (page) => page.locator(".delve").evaluate((element) => {
  const { left, right, top, bottom } = element.getBoundingClientRect();
  const line = element.querySelector(".delve__line");
  return { left, right, top, bottom, text: parseFloat(getComputedStyle(line).fontSize), wraps: line.getBoundingClientRect().height > parseFloat(getComputedStyle(line).lineHeight) + 1 };
});

test("the run's progress stands centred over the health bar, readable, the bar filled so far", async ({ page }, testInfo) => {
  await page.goto("/delve/index.html");
  const bar = page.getByRole("progressbar");
  await expect(bar).toHaveAttribute("aria-valuenow", "25");
  await expect(page.getByText("Creatures slain: 3 / 12")).toBeVisible();
  expect(await readSent(page, "DelveReady")).toHaveLength(1);

  const { width, height } = page.viewportSize();
  const plate = await readPlate(page);
  expect(Math.abs((plate.left + plate.right) / 2 - width / 2)).toBeLessThanOrEqual(TOLERANCE_PX);
  expect(plate.bottom).toBeLessThanOrEqual(HEALTH_TOP_SHARE * height);
  await expect(page.locator(".delve")).toHaveCSS("opacity", "1");
  expect(plate.text).toBeGreaterThanOrEqual(SMALLEST_TEXT_PX);
  expect(plate.wraps).toBe(false);
  await expectNoHorizontalOverflow(page, ".delve");
  await screenshot(page, testInfo, "delve-slain");
});

test("the bar is the chest's colour: violet for an epic, gold and full once a legendary is open", async ({ page }, testInfo) => {
  await page.goto("/delve/index.html#epic");
  await expect(page.getByRole("progressbar")).toHaveAttribute("aria-valuenow", "92");
  await expect(page.locator(".delve__fill")).toHaveCSS("background-color", "rgb(178, 138, 230)");
  await screenshot(page, testInfo, "delve-epic");

  await page.goto("/delve/index.html?shot=open#open");
  await expect(page.getByText("Dungeon clear: the chest is open")).toBeVisible();
  await expect(page.getByRole("progressbar")).toHaveAttribute("aria-valuenow", "100");
  await expect(page.locator(".delve__fill")).toHaveCSS("background-color", "rgb(232, 191, 85)");
  await screenshot(page, testInfo, "delve-open");
});

test("the longest lines stay on one line: before any creature, Polish, three-figure counts", async ({ page }, testInfo) => {
  for (const scenario of ["waiting", "polish", "many"]) {
    await page.goto(`/delve/index.html?shot=${scenario}#${scenario}`);
    await expect(page.getByRole("progressbar")).toBeVisible();
    const plate = await readPlate(page);
    expect(plate.wraps, scenario).toBe(false);
    await expectNoHorizontalOverflow(page, ".delve");
    await screenshot(page, testInfo, `delve-${scenario}`);
  }
  await expect(page.getByText("Creatures slain: 118 / 240")).toBeVisible();
});

test("it fades out once nothing has happened for a while", async ({ page }) => {
  await page.clock.install();
  await page.goto("/delve/index.html");
  await expect(page.getByRole("progressbar")).toBeVisible();
  await expect(page.locator(".delve")).toHaveAttribute("data-shown", "true");
  await page.clock.runFor(7000);
  await expect(page.locator(".delve")).toHaveAttribute("data-shown", "false");
  await expect(page.locator(".delve")).toHaveCSS("opacity", "0");
});

test("the plate never takes a click from the game", async ({ page }) => {
  await page.goto("/delve/index.html");
  await expect(page.getByRole("progressbar")).toBeVisible();
  expect(await page.locator(".delve").evaluate((element) => getComputedStyle(element).pointerEvents)).toBe("none");
});
