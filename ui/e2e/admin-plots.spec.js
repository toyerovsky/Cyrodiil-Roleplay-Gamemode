import { test, expect, readTexts, screenshot, readSent, expectNoHorizontalOverflow } from "./fixtures.js";

const admin = readTexts("ui.admin");
const building = readTexts("building");

test("an admin looks after the plots: an event plot gets an owner and a builder, terms change and a plot is removed once its number is typed", async ({ page }, testInfo) => {
  await page.goto("/admin/index.html#plots");
  await expect(page.getByRole("tab", { name: admin("tab.plots") })).toHaveAttribute("aria-selected", "true");
  const list = page.getByRole("region", { name: admin("plots.list") });
  await expect(list.locator(".admin-plot")).toHaveCount(3);
  await expect(list.locator('[data-plot="5"]')).toContainText(admin("plots.not_for_sale"));
  await expect(page.getByText(admin("plots.pick"))).toBeVisible();
  await screenshot(page, testInfo, "admin-plots");

  await list.locator('[data-plot="5"]').click();
  const card = page.locator('[data-card="5"]');
  await expect(card.locator("[data-builder]")).toHaveCount(2);
  await expect(card).toContainText(admin("plots.event_hint"));
  await expectNoHorizontalOverflow(page, ".admin__panel");
  await expectNoHorizontalOverflow(page, ".admin-plots__card");
  await screenshot(page, testInfo, "admin-plot-event");

  await card.locator('[data-action="plotBuilderAdd"]').click();
  const dialog = page.getByRole("dialog");
  await expect(dialog.getByLabel(admin("field.character"))).toBeFocused();
  await dialog.getByLabel(admin("field.character")).fill("Lucia Gallus");
  await screenshot(page, testInfo, "admin-plot-dialog");
  await dialog.getByRole("button", { name: admin("dialog.run") }).click();
  await expect(page.locator(".admin__status")).toHaveText(building("staff_builder_added").replace("{name}", "Lucia Gallus").replace("{plot}", "5"));
  await expect(card.locator("[data-builder]")).toHaveCount(3);

  await card.locator('[data-action="plotOwner"]').click();
  await dialog.getByLabel(admin("field.character")).fill("Lucia Gallus");
  await dialog.getByRole("button", { name: admin("dialog.run") }).click();
  await expect(card.locator("[data-owner]")).toHaveText("Lucia Gallus");
  await expect(card.locator('[data-action="plotShareOn"]')).toBeVisible();

  await card.locator('[data-action="plotHeight"]').click();
  await expect(dialog.getByLabel(admin("field.metres").replace("{max}", "100"))).toHaveValue("25");
  await dialog.getByLabel(admin("field.metres").replace("{max}", "100")).fill("40");
  await dialog.getByRole("button", { name: admin("dialog.run") }).click();
  await expect(list.locator('[data-plot="5"]')).toContainText("40 m high");

  await list.locator('[data-plot="4"]').click();
  await page.locator('[data-card="4"] [data-action="plotRemove"]').click();
  await dialog.getByLabel(admin("field.plotNumber").replace("{id}", "4")).fill("4");
  await dialog.getByRole("button", { name: admin("dialog.run") }).click();
  await expect(list.locator(".admin-plot")).toHaveCount(2);
  expect((await readSent(page, "AdminRun")).map(([line]) => line)).toEqual([
    "/aplot builder #5 add Lucia Gallus",
    "/aplot owner #5 Lucia Gallus",
    "/aplot height #5 40",
    "/aplot remove #4",
  ]);
});
