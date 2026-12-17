import { test, expect, readTexts, screenshot, readSent, expectNoHorizontalOverflow } from "./fixtures.js";

const t = readTexts("ui.loot");

async function expectFits(page) {
  await expectNoHorizontalOverflow(page, ".loot__panel");
  const scrolls = await page.locator(".loot__panel").evaluate((panel) => panel.scrollHeight > panel.clientHeight + 1);
  expect(scrolls, "the card fits on the screen").toBe(false);
}

test("a goodie box's card names the prize over the game, takes no input and goes by itself", async ({ page }, testInfo) => {
  await page.clock.install();
  await page.goto("/loot/index.html");
  const card = page.getByRole("region", { name: t("title.GoodieBox") });
  await expect(card).toBeVisible();
  const prizes = page.getByRole("list", { name: t("prizes") }).getByRole("listitem");
  await expect(prizes).toHaveCount(1);
  await expect(prizes.first()).toContainText("Lockpick");
  await expect(prizes.first()).toContainText(t("rarity.Common"));
  await expect(page.getByRole("button")).toHaveCount(0);
  expect(await page.locator(".loot").evaluate((element) => getComputedStyle(element).pointerEvents)).toBe("none");
  await expectFits(page);
  await screenshot(page, testInfo, "loot-box");

  await page.keyboard.press("Escape");
  await expect(card).toBeVisible();
  await page.clock.runFor(11_000);
  await expect(card).toHaveCount(0);
  expect(await readSent(page, "LootClose")).toEqual([]);
});

test("a stack of boxes lists every prize, the legendary first, and still fits", async ({ page }, testInfo) => {
  await page.goto("/loot/index.html#many");
  const prizes = page.getByRole("list", { name: t("prizes") }).getByRole("listitem");
  await expect(prizes).toHaveCount(8);
  await expect(prizes.first()).toHaveClass(/loot__prize--legendary/);
  await expect(prizes.first()).toHaveClass(/loot__prize--best/);
  await expect(prizes.first().locator(".loot__count")).toHaveText("900");
  await expectFits(page);
  await screenshot(page, testInfo, "loot-many");
});

test("a delve chest's share and a custom item's plain mark both read", async ({ page }, testInfo) => {
  await page.goto("/loot/index.html#delve");
  await expect(page.getByRole("region", { name: t("title.DelveChest") })).toBeVisible();
  await expect(page.locator(".loot__prize--rare .loot__name")).toHaveText("Iron Longsword");
  await expect(page.locator(".loot__prizes .loot__prize")).toHaveCount(4);
  expect(await page.locator(".loot__panel").evaluate((panel) => getComputedStyle(panel).borderImageSource)).toContain("quest-history");
  await expectFits(page);
  await screenshot(page, testInfo, "loot-delve");

  await page.goto("about:blank");
  await page.goto("/loot/index.html#custom");
  await expect(page.locator(".loot__icon--plain")).toBeVisible();
  await screenshot(page, testInfo, "loot-custom");
});
