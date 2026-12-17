import { test, expect, readTexts, screenshot, readSent, expectNoHorizontalOverflow } from "./fixtures.js";

const t = readTexts("ui.architect");
const server = readTexts("building");

// Where on the screen, as a fraction of it: left of 0.5 the pretend game picks the table, right of 0.8 nothing fits.
async function at(page, x, y) {
  const size = page.viewportSize();
  return { x: size.width * x, y: size.height * y };
}

async function drag(page, from, to) {
  await page.mouse.move(from.x, from.y);
  await page.mouse.down();
  await page.mouse.move((from.x + to.x) / 2, (from.y + to.y) / 2, { steps: 4 });
  await page.mouse.move(to.x, to.y, { steps: 4 });
}

test("the catalogue opens over the screen, a piece dragged out of it lands on the plot and C brings it back", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html");
  const status = page.getByRole("status");
  const catalogue = page.getByRole("region", { name: t("drawer") });
  await expect(catalogue).toHaveCount(0);
  await page.getByRole("button", { name: t("pieces") }).click();
  await expect(catalogue).toBeVisible();
  await expect(page.locator("[data-facts]")).toHaveAttribute("aria-label", "Residential, 12 by 8 tiles, 15 m high, pieces: 4");
  await expect(page.locator("[data-facts]")).toContainText(t("fact_size").replace("{width}", "12").replace("{depth}", "8"));
  await expect(catalogue.getByRole("tab", { name: t("category.Houses") })).toHaveAttribute("aria-selected", "true");
  await expect(catalogue.locator("[data-piece]")).toHaveCount(6);
  await expect(catalogue.locator("img.architect__picture")).toHaveCount(6);
  await expectNoHorizontalOverflow(page, ".architect__catalogue-panel");
  await screenshot(page, testInfo, "architect-catalogue");

  await catalogue.getByRole("tab", { name: t("category.Furniture") }).click();
  await expect(catalogue.getByRole("tab", { name: t("category.Furniture") })).toHaveAttribute("aria-selected", "true");
  const chest = catalogue.locator('[data-piece="furniture.chest"]');
  const box = await chest.boundingBox();
  await drag(page, { x: box.x + box.width / 2, y: box.y + box.height / 2 }, await at(page, 0.9, 0.45));
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);
  await expect(status).toHaveText(t("fit.Outside"));
  await screenshot(page, testInfo, "architect-outside");
  await page.mouse.move(...Object.values(await at(page, 0.3, 0.45)), { steps: 4 });
  await expect(status).toHaveText(t("fit.Fits"));
  await page.mouse.up();

  await expect(status).toHaveText(server("placed").replace("{name}", "Chest"));
  await expect(page.locator("[data-facts]")).toHaveAttribute("aria-label", "Residential, 12 by 8 tiles, 15 m high, pieces: 5");
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);
  await screenshot(page, testInfo, "architect-placed");
  const grabs = await readSent(page, "ArchitectGrab");
  expect(grabs[0][2]).toBe("furniture.chest");
  expect((await readSent(page, "ArchitectDrop")).length).toBe(1);

  await page.keyboard.press("c");
  await expect(catalogue).toBeVisible();
  await expect(catalogue.getByRole("tab", { name: t("category.Furniture") })).toHaveAttribute("aria-selected", "true");
  await page.keyboard.press("Escape");
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);
  await page.getByRole("button", { name: t("pieces") }).click();
  await expect(catalogue).toBeVisible();
});

test("Esc while a piece is dragged puts it back, and a piece not drawn yet shows its frame", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html#blank");
  await page.getByRole("button", { name: t("pieces") }).click();
  const piece = page.locator('[data-piece="house.tent-1"]');
  await expect(piece).toBeVisible();
  await expect(piece.locator(".architect__picture--waiting")).toHaveCount(1);
  await screenshot(page, testInfo, "architect-blank");
  const box = await piece.boundingBox();
  await drag(page, { x: box.x + box.width / 2, y: box.y + box.height / 2 }, await at(page, 0.3, 0.4));
  await page.keyboard.press("Escape");
  await page.mouse.up();
  expect((await readSent(page, "ArchitectCancel")).length).toBe(1);
  expect(await readSent(page, "ArchitectDrop")).toEqual([]);
});

test("the staff pick a piece, turn it with the keys, take it away and let go with Esc", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html");
  // Building starts over the plot with its tools, the catalogue shut
  await expect(page.locator("[data-panel]")).toBeVisible();
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);
  const point = await at(page, 0.3, 0.4);
  await page.mouse.click(point.x, point.y);
  const picked = page.locator("[data-picked]");
  await expect(picked).toContainText(t("picked").replace("{name}", "Table"));
  await screenshot(page, testInfo, "architect-picked");

  // The gizmo shows over the world where the game projects it, and the arrow under the mouse lights up
  const gizmo = page.locator("[data-gizmo]");
  await expect(gizmo.locator("[data-axis]")).toHaveCount(3);
  const handle = await at(page, 0.34, 0.62);
  await page.mouse.move(handle.x, handle.y);
  await expect(gizmo.locator('[data-axis="x"]')).toHaveClass(/is-hot/);
  await expect(gizmo.locator('[data-axis="z"]')).not.toHaveClass(/is-hot/);
  await screenshot(page, testInfo, "architect-gizmo");

  // A click only picks: a shake of the mouse under the drag's threshold sends no point, so the piece stays put
  await page.mouse.move(point.x, point.y);
  await page.mouse.down();
  await page.mouse.move(point.x + 3, point.y + 2);
  await page.mouse.up();
  expect(await readSent(page, "ArchitectPoint")).toEqual([]);
  await expect(picked).toBeVisible();

  // Picked, the keys edit the piece: the view's keys and its line give way
  await expect(page.locator("[data-keys]")).toContainText(t("legend.let_go"));
  await expect(page.locator("[data-keys]")).not.toContainText(t("legend.paste"));
  // Copied while the game has nothing left to answer, so no answer comes over the copy's note
  await page.keyboard.press("Control+c");
  await expect(page.getByRole("status")).toHaveText(t("copied").replace("{name}", "Table"));
  await page.keyboard.press("q");
  await page.keyboard.press("Shift+E");
  await page.keyboard.down("z");
  await page.keyboard.press("w");
  await page.keyboard.press("a");
  await page.keyboard.up("z");
  expect(await readSent(page, "ArchitectTurn")).toEqual([[-15], [1]]);
  expect(await readSent(page, "ArchitectRaise")).toEqual([[10]]);
  await expect(page.getByRole("status")).toHaveText(server("moved").replace("{name}", "Table"));

  await page.keyboard.press("w");
  await page.keyboard.press("d");
  await page.keyboard.press("ArrowUp");
  await page.keyboard.press("ArrowLeft");
  await picked.getByRole("button", { name: t("move_right") }).click();
  await picked.getByRole("button", { name: t("move_back") }).click();
  expect(await readSent(page, "ArchitectNudge")).toEqual([[1, 0], [0, 1], [1, 0], [0, -1], [0, 1], [-1, 0]]);
  expect(await readSent(page, "ArchitectPan")).toEqual([]);
  await page.keyboard.press("Shift+ArrowUp");
  await page.keyboard.press("Shift+ArrowDown");
  await page.keyboard.down("z");
  await page.keyboard.press("s");
  await page.keyboard.up("z");
  expect(await readSent(page, "ArchitectRaise")).toEqual([[10], [10], [-10], [-10]]);

  await page.keyboard.press("f");
  expect((await readSent(page, "ArchitectSnapToFloor")).length).toBe(1);
  await page.keyboard.press("r");
  expect(await readSent(page, "ArchitectRaise")).toHaveLength(4);

  await page.keyboard.press("Control+d");
  await picked.getByRole("button", { name: t("duplicate") }).click();
  expect((await readSent(page, "ArchitectCopy")).length).toBe(1);
  expect((await readSent(page, "ArchitectDuplicate")).length).toBe(2);
  await picked.getByRole("button", { name: t("snap_to_floor") }).click();
  expect((await readSent(page, "ArchitectSnapToFloor")).length).toBe(2);
  // Ctrl+C neither opened the pieces nor C took Ctrl's place
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);

  await page.keyboard.press("g");
  await expect(page.locator('[data-step="2"]')).toHaveAttribute("aria-pressed", "true");
  await expect(page.locator('[data-step="1"]')).toHaveAttribute("aria-pressed", "false");

  await picked.getByRole("button", { name: t("remove") }).click();
  await expect(page.getByRole("status")).toHaveText(server("removed").replace("{name}", "Table"));
  await expect(picked).toHaveCount(0);
  await expect(page.locator("[data-gizmo]")).toHaveCount(0);

  // Ctrl+Z takes the removal back, a held one only once, and the button asks again when there is nothing left
  await page.keyboard.down("Control");
  await page.keyboard.down("z");
  await page.keyboard.down("z");
  await page.keyboard.up("z");
  await page.keyboard.up("Control");
  expect(await readSent(page, "ArchitectUndo")).toHaveLength(1);
  await expect(page.getByRole("status")).toHaveText(server("undone_remove").replace("{name}", "Table"));
  await screenshot(page, testInfo, "architect-undone");
  await page.locator('[data-action="undo"]').click();
  expect(await readSent(page, "ArchitectUndo")).toHaveLength(2);
  await expect(page.getByRole("status")).toHaveText(server("undo_nothing"));

  // Nothing picked: Ctrl+V puts the copy under the mouse, and WASD move the view again
  const under = await at(page, 0.35, 0.55);
  await page.mouse.move(under.x, under.y);
  await page.keyboard.press("Control+v");
  const [pasted] = await readSent(page, "ArchitectPaste");
  expect(pasted[0]).toBeCloseTo(0.35, 2);
  expect(pasted[1]).toBeCloseTo(0.55, 2);
  await expect(page.getByRole("status")).toHaveText(server("placed").replace("{name}", "Table"));
  await page.keyboard.down("w");
  await page.keyboard.up("w");
  expect(await readSent(page, "ArchitectPan")).toEqual([[1, 0], [0, 0]]);

  await page.keyboard.press("Escape");
  expect((await readSent(page, "ArchitectLeave")).length).toBe(1);
  await expect(page.locator(".architect")).toHaveCount(0);
});

test("a player on their own plot sees no staff tools, lets a builder go, lets another build and shares with their faction", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html#own");
  // Building starts over the plot with its tools, the catalogue shut
  await expect(page.locator("[data-panel]")).toBeVisible();
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);

  await expect(page.locator('[data-action="remove-plot"]')).toHaveCount(0);
  await expect(page.locator('[data-action="turn-front"]')).toHaveCount(0);
  await expect(page.locator("[data-facts]")).toContainText(t("fact_pieces_of_most").replace("{pieces}", "4").replace("{most}", "100"));

  await page.locator('[data-action="builders"]').click();
  const panel = page.locator("[data-builders]");
  await expect(panel.locator('[data-builder="41"]')).toContainText("Marcus Varro");
  await screenshot(page, testInfo, "architect-builders");

  await panel.locator('[data-remove-builder="41"]').click();
  await expect(panel.locator("[data-builders-empty]")).toHaveText(t("builders_none"));
  await panel.locator('[data-field="invite-number"]').fill("12");
  await panel.locator('[data-action="invite-builder"]').click();
  await expect(panel.locator('[data-builder]')).toContainText("Player 12");
  await panel.locator('[data-action="share-faction"]').click();
  await expect(panel.locator('[data-action="share-faction"]')).toHaveAttribute("aria-pressed", "true");
  await expect(page.locator("[data-status]")).toContainText(server("shared_on"));
  await expectNoHorizontalOverflow(page, "[data-builders]");
  await screenshot(page, testInfo, "architect-builders-shared");
  expect(await readSent(page, "ArchitectInviteBuilder")).toEqual([[12]]);
});

test("a player sees the building materials in their pack and what each piece costs, the ones they cannot pay for marked", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html#own");
  await expect(page.locator("[data-panel]")).toBeVisible();

  const held = page.locator("[data-materials]");
  await expect(held).toHaveAttribute("aria-label", t("materials_held").replace("{materials}", "12 Plank, 4 Stone Brick, 1 Iron Ore"));
  await expect(held.locator('[data-material="plank"]')).toHaveText("12 Plank");

  await page.getByRole("button", { name: t("pieces") }).click();
  await expect(page.locator("[data-catalogue]")).toBeVisible();
  const house = page.locator('[data-piece="house.farmhouse-1"] [data-cost]');
  await expect(house).toHaveClass(/architect__piece-cost--short/);
  await expect(house).toHaveAttribute("aria-label", t("cost_short").replace("{cost}", "30 Plank, 10 Stone Brick, 2 Iron Ore"));
  await screenshot(page, testInfo, "architect-costs-short");
  await page.getByRole("tab", { name: t("category.Fences") }).click();
  const fence = page.locator('[data-piece="fence.rail"] [data-cost]');
  await expect(fence).not.toHaveClass(/architect__piece-cost--short/);
  await expectNoHorizontalOverflow(page, "[data-catalogue]");
  await screenshot(page, testInfo, "architect-costs");
});

test("the owner puts the plot up for sale at a price and takes it off again", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html#own");
  await expect(page.locator("[data-panel]")).toBeVisible();

  await page.locator('[data-action="builders"]').click();
  const panel = page.locator("[data-builders]");
  await expect(panel.locator('[data-action="offer-sale"]')).toBeDisabled();
  await panel.locator('[data-field="sale-price"]').fill("900");
  await panel.locator('[data-action="offer-sale"]').click();
  await expect(panel.locator("[data-sale-offered]")).toHaveText(t("sale_offered").replace("{price}", "900"));
  await expect(page.locator("[data-status]")).toContainText(server("offered_for_sale").replace("{id}", "3").replace("{price}", "900"));
  await expectNoHorizontalOverflow(page, "[data-builders]");
  await screenshot(page, testInfo, "architect-sale-offered");

  await panel.locator('[data-action="withdraw-sale"]').click();
  await expect(panel.locator('[data-field="sale-price"]')).toBeVisible();
  expect(await readSent(page, "ArchitectOfferForSale")).toEqual([[true, 900], [false, 0]]);
});

test("the owner chooses the home inside the plot from its interiors, and the one chosen is lit", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html#own");
  // Building starts over the plot with its tools, the catalogue shut
  await expect(page.locator("[data-panel]")).toBeVisible();
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);

  await page.locator('[data-action="home"]').click();
  const panel = page.locator("[data-home]");
  await expect(panel.locator("[data-home-current]")).toHaveText(t("home_none"));
  await expect(panel.locator("[data-interior]")).toHaveCount(7);
  await expect(panel.locator('[data-interior="bruma"]')).toHaveAttribute("aria-pressed", "false");
  await expectNoHorizontalOverflow(page, "[data-home]");
  await screenshot(page, testInfo, "architect-home-choose");

  await panel.locator('[data-interior="bruma"]').click();
  await expect(panel.locator('[data-interior="bruma"]')).toHaveAttribute("aria-pressed", "true");
  await expect(panel.locator("[data-home-current]")).toHaveText(t("home_current").replace("{name}", "Bruma house"));
  await expect(page.locator("[data-status]")).toContainText(server("home_chosen").replace("{plot}", "3").replace("{name}", "Bruma house"));
  expect(await readSent(page, "ArchitectChooseHome")).toEqual([["bruma"]]);
  await screenshot(page, testInfo, "architect-home-chosen");

  // Esc closes the chooser before anything else
  await page.keyboard.press("Escape");
  await expect(page.locator("[data-home]")).toHaveCount(0);
  expect(await readSent(page, "ArchitectLeave")).toEqual([]);
});

test("inside a home the bar names it, and the plot's own tools are not there", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html#home");
  // Building starts over the plot with its tools, the catalogue shut
  await expect(page.locator("[data-panel]")).toBeVisible();
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);
  await expect(page.locator(".architect__title")).toContainText(t("home_title").replace("{name}", "Bruma house"));
  await expect(page.locator("[data-facts]")).toHaveAttribute(
    "aria-label",
    t("home_facts").replace("{pieces}", t("pieces_of_most").replace("{pieces}", "2").replace("{most}", "300")),
  );
  await expect(page.locator("[data-facts]")).toContainText(t("fact_home"));
  for (const action of ["home", "plots", "remove-plot", "turn-front"]) await expect(page.locator(`[data-action="${action}"]`)).toHaveCount(0);
  await expect(page.locator('[data-action="builders"]')).toHaveCount(1);
  await screenshot(page, testInfo, "architect-home-inside");

  // The walls are seen through by default, and as much as the slider says
  expect((await readSent(page, "ArchitectShellOpacity")).at(-1)).toEqual([60]);
  await page.locator("[data-shell-opacity]").fill("25");
  await expect(page.locator(".architect__setting-name", { hasText: t("shell_value").replace("{percent}", "25") })).toBeVisible();
  expect((await readSent(page, "ArchitectShellOpacity")).at(-1)).toEqual([25]);
});

test("T swaps the gizmo's arrows for rings that turn the picked piece, and back", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html");
  // Building starts over the plot with its tools, the catalogue shut
  await expect(page.locator("[data-panel]")).toBeVisible();
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);
  const point = await at(page, 0.3, 0.4);
  await page.mouse.click(point.x, point.y);
  await expect(page.locator("[data-picked]")).toContainText(t("picked").replace("{name}", "Table"));

  await page.keyboard.press("t");
  const gizmo = page.locator("[data-gizmo]");
  await expect(gizmo.locator("[data-ring]")).toHaveCount(3);
  await expect(gizmo.locator("[data-axis]")).toHaveCount(0);
  await expect(page.locator('[data-gizmo-tool="Turn"]')).toHaveAttribute("aria-pressed", "true");
  const ring = await at(page, 0.4, 0.6);
  await page.mouse.move(ring.x, ring.y);
  await expect(gizmo.locator('[data-ring="z"]')).toHaveClass(/is-hot/);
  await expect(gizmo.locator('[data-ring="x"]')).not.toHaveClass(/is-hot/);
  await screenshot(page, testInfo, "architect-rings");
  expect(await readSent(page, "ArchitectSetGizmoTool")).toEqual([["Move"], ["Turn"]]);

  await page.keyboard.press("t");
  await expect(gizmo.locator("[data-axis]")).toHaveCount(3);
  await expect(gizmo.locator("[data-ring]")).toHaveCount(0);
});

test("the panel sets the grid, how far a turn goes and what a piece stands on", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html");
  // Building starts over the plot with its tools, the catalogue shut
  await expect(page.locator("[data-panel]")).toBeVisible();
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);
  const panel = page.getByRole("complementary", { name: t("panel") });
  await expect(panel).toBeVisible();
  await expectNoHorizontalOverflow(page, ".architect__panel");

  await panel.getByRole("button", { name: t("grid_4") }).click();
  await expect(panel.locator('[data-step="4"]')).toHaveAttribute("aria-pressed", "true");
  await panel.getByRole("button", { name: t("degrees").replace("{degrees}", "90") }).click();
  await panel.getByRole("button", { name: t("stand_ground") }).click();
  await expect(panel.locator('[data-settle="ground"]')).toHaveAttribute("aria-pressed", "true");
  await panel.getByRole("button", { name: t("centimetres").replace("{centimetres}", "25") }).click();
  await expect(panel.locator('[data-height="25"]')).toHaveAttribute("aria-pressed", "true");
  // The gizmo's height snaps to the step: the game hears the first one and every change
  await expect.poll(() => readSent(page, "ArchitectSetHeight")).toEqual([[10], [25]]);
  await screenshot(page, testInfo, "architect-panel");

  await page.keyboard.press("e");
  await page.keyboard.press("Shift+Q");
  // Nothing picked, R turns the plot's front, as its button does
  await page.keyboard.press("r");
  await panel.getByRole("button", { name: t("turn_front") }).click();
  expect((await readSent(page, "ArchitectTurnFront")).length).toBe(2);
  await expect(page.getByRole("status")).toHaveText(server("sign_moved"));
  expect(await readSent(page, "ArchitectSetStep")).toEqual([[4]]);
  expect(await readSent(page, "ArchitectSetSettle")).toEqual([[false]]);
  expect(await readSent(page, "ArchitectTurn")).toEqual([[90], [-1]]);
});

test("a picked piece goes up and down by the height chosen, X lets go of it", async ({ page }) => {
  await page.goto("/architect/index.html#picked");
  // Building starts over the plot with its tools, the catalogue shut
  await expect(page.locator("[data-panel]")).toBeVisible();
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);
  const panel = page.getByRole("complementary", { name: t("panel") });
  await panel.getByRole("button", { name: t("centimetres").replace("{centimetres}", "25") }).click();
  await page.keyboard.down("z");
  await page.keyboard.press("s");
  await page.keyboard.press("Shift+w");
  await page.keyboard.up("z");
  expect(await readSent(page, "ArchitectRaise")).toEqual([[-25], [1]]);

  await page.keyboard.press("x");
  expect((await readSent(page, "ArchitectDeselect")).length).toBe(1);
  await expect(page.locator("[data-picked]")).toHaveCount(0);
  await expect(page.locator("[data-keys]")).toContainText(t("legend.zoom"));
});

test("off a plot, /abuild lists the plots near to build on, a new plot to mark, and Plots goes back", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html#choose");
  const list = page.getByRole("complementary", { name: t("choose_title") });
  await expect(list).toBeVisible();
  await expect(page.locator(".architect__title")).toHaveText(`${t("title")}: ${t("choose_title")}`);
  await expect(page.getByRole("status")).toHaveText(t("choose_hint"));
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);
  await expect(list.locator("li")).toHaveCount(2);
  await expectNoHorizontalOverflow(page, ".architect__panel");
  await screenshot(page, testInfo, "architect-choose");

  await list.getByRole("button", { name: t("build_on").replace("{plot}", t("plot").replace("{id}", "7")) }).click();
  expect(await readSent(page, "ArchitectChoose")).toEqual([[7]]);
  await expect(page.locator(".architect__title")).toHaveText(`${t("title")}: ${t("plot").replace("{id}", "7")}`);
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);

  await page.getByRole("button", { name: t("plots") }).click();
  expect(await readSent(page, "ArchitectChoose")).toEqual([[7], [0]]);
  await expect(list).toBeVisible();

  await page.getByRole("button", { name: t("new_plot_button") }).click();
  expect((await readSent(page, "ArchitectNewPlot")).length).toBe(1);
  await expect(page.getByRole("status")).toHaveText(t("mark_hint"));
});

test("a plot is removed from the list or while building on it, only once the page asked, and Esc keeps it", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html#choose");
  const list = page.getByRole("complementary", { name: t("choose_title") });
  await list.getByRole("button", { name: t("remove_named").replace("{plot}", t("plot").replace("{id}", "7")) }).click();
  const confirm = page.getByRole("alertdialog");
  await expect(confirm).toContainText(t("remove_confirm").replace("{id}", "7").replace("{pieces}", "0"));
  await screenshot(page, testInfo, "architect-remove-plot");
  await page.keyboard.press("Escape");
  await expect(confirm).toHaveCount(0);
  expect(await readSent(page, "ArchitectRemovePlot")).toEqual([]);
  expect(await readSent(page, "ArchitectLeave")).toEqual([]);

  await list.getByRole("button", { name: t("build_on").replace("{plot}", t("plot").replace("{id}", "3")) }).click();
  // Building starts over the plot with its tools, the catalogue shut
  await expect(page.locator("[data-panel]")).toBeVisible();
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);
  await page.getByRole("complementary", { name: t("panel") }).getByRole("button", { name: t("remove_plot") }).click();
  await expect(confirm).toContainText(t("remove_confirm").replace("{id}", "3").replace("{pieces}", "4"));
  await confirm.getByRole("button", { name: t("remove_no") }).click();
  expect(await readSent(page, "ArchitectRemovePlot")).toEqual([]);

  await page.getByRole("complementary", { name: t("panel") }).getByRole("button", { name: t("remove_plot") }).click();
  await confirm.getByRole("button", { name: t("remove_yes") }).click();
  expect(await readSent(page, "ArchitectRemovePlot")).toEqual([[3]]);
  await expect(page.getByRole("status")).toHaveText(server("plot_removed").other.replace("{id}", "3").replace("{count}", "4"));
  await expect(list).toBeVisible();
});

test("with no plot near, the list says so", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html#far");
  await expect(page.locator("[data-no-plots]")).toHaveText(t("no_plots"));
  await screenshot(page, testInfo, "architect-choose-none");
});

test("the staff mark a new plot, a wrong price is refused, and the plot opens to build on", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html#mark");
  await expect(page.getByRole("status")).toHaveText(t("mark_hint"));
  await expect(page.locator("[data-facts]")).toHaveCount(0);
  await expect(page.getByRole("region", { name: t("drawer") })).toHaveCount(0);
  await screenshot(page, testInfo, "architect-mark");

  await drag(page, await at(page, 0.3, 0.4), await at(page, 0.6, 0.6));
  await page.mouse.up();
  const form = page.getByRole("region", { name: t("form") });
  await expect(form).toBeVisible();
  await expect(page.locator("[data-size]")).toHaveText("12 by 8 tiles, 21.9 m by 14.6 m");
  // R and the form's button turn the front, the sign with it
  await page.keyboard.press("r");
  await form.getByRole("button", { name: t("turn_front") }).click();
  expect((await readSent(page, "ArchitectTurnFront")).length).toBe(2);

  await form.getByRole("button", { name: t("kind.Industrial") }).click();
  await form.getByLabel(t("price")).fill("a lot");
  await form.getByRole("button", { name: t("save") }).click();
  await expect(page.getByRole("alert")).toHaveText(t("gold_invalid").replace("{most}", "1000000"));
  await expect(form.getByLabel(t("price"))).toHaveAttribute("aria-invalid", "true");
  await expect(form.getByLabel(t("height"))).not.toHaveAttribute("aria-invalid", "true");
  await screenshot(page, testInfo, "architect-form-refused");
  expect(await readSent(page, "ArchitectSavePlot")).toEqual([]);

  await form.getByLabel(t("price")).fill("2500");
  await form.getByLabel(t("height")).fill("12");
  await form.getByRole("button", { name: t("save") }).click();
  const [[json]] = await readSent(page, "ArchitectSavePlot");
  expect(JSON.parse(json)).toEqual({ kind: "Industrial", price: 2500, weeklyTax: 100, heightMetres: 12 });
  await expect(page.getByRole("status")).toHaveText(server("plot_made").replace("{id}", "4").replace("{width}", "12").replace("{depth}", "8"));
  await expect(page.locator("[data-facts]")).toHaveAttribute("aria-label", "Industrial, 12 by 8 tiles, 12 m high, pieces: 0");
  await expect(page.getByRole("region", { name: t("drawer") })).toHaveCount(0);
  await expect(page.locator("[data-panel]")).toBeVisible();
});

test("the marked plot's form shows at once, and Esc clears the mark before it leaves", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html#marked");
  await expect(page.getByRole("region", { name: t("form") })).toBeVisible();
  await screenshot(page, testInfo, "architect-marked");
  await page.keyboard.press("Escape");
  await expect(page.getByRole("region", { name: t("form") })).toHaveCount(0);
  expect((await readSent(page, "ArchitectClearPlot")).length).toBe(1);
  expect(await readSent(page, "ArchitectLeave")).toEqual([]);
});

test("WASD moves the view, the right mouse button turns it and the wheel brings it nearer", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html");
  // Building starts over the plot with its tools, the catalogue shut
  await expect(page.locator("[data-panel]")).toBeVisible();
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);
  await expect(page.locator("[data-keys]")).toContainText(t("legend.zoom"));

  // Held keys: each change is sent once, not every repeat
  await page.keyboard.down("w");
  await page.keyboard.down("w");
  await page.keyboard.down("d");
  await page.keyboard.up("w");
  await page.keyboard.up("d");
  expect(await readSent(page, "ArchitectPan")).toEqual([[1, 0], [1, 1], [0, 1], [0, 0]]);

  const point = await at(page, 0.6, 0.5);
  await page.mouse.move(point.x, point.y);
  await page.mouse.down({ button: "right" });
  await page.mouse.move(point.x + 40, point.y + 10);
  await page.mouse.up({ button: "right" });
  await expect
    .poll(async () => (await readSent(page, "ArchitectOrbit")).reduce((sum, [across, down]) => [sum[0] + across, sum[1] + down], [0, 0]))
    .toEqual([40, 10]);
  expect(await readSent(page, "ArchitectGrab")).toEqual([]);

  await page.mouse.wheel(0, 100);
  await page.mouse.wheel(0, -100);
  await expect.poll(() => readSent(page, "ArchitectZoom")).toEqual([[1], [-1]]);
  expect(await readSent(page, "ArchitectTurn")).toEqual([]);
  await screenshot(page, testInfo, "architect-view");
});

test("the Kits tab lists a kit's parts, another kit's on its chip, and the game hears what is shown", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html");
  await page.getByRole("button", { name: t("pieces") }).click();
  const catalogue = page.locator("[data-catalogue]");
  await expect(catalogue).toBeVisible();
  await catalogue.getByRole("tab", { name: t("category.Kits") }).click();
  const kits = catalogue.getByRole("group", { name: t("kit_label") });
  await expect(kits.locator('[data-kit="bruma-lower"]')).toHaveAttribute("aria-pressed", "true");
  await expect(catalogue.locator("[data-piece]")).toHaveCount(3);
  await expect(catalogue.locator('[data-piece="kit.brumahouselower01_wall_a"]')).toContainText("Wall A (01)");
  await screenshot(page, testInfo, "architect-kits");

  await kits.getByRole("button", { name: "Coastal cottage, inside" }).click();
  await expect(catalogue.locator("[data-piece]")).toHaveCount(1);
  await expect.poll(async () => (await readSent(page, "ArchitectShowing")).at(-1)).toEqual(["kit.anvillchouse_balk_a_01"]);
});

test("a picked house breaks apart into its kit's parts", async ({ page }) => {
  await page.goto("/architect/index.html#house");
  // Building starts over the plot with its tools, the catalogue shut
  await expect(page.locator("[data-panel]")).toBeVisible();
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);
  const picked = page.locator("[data-picked]");
  await picked.getByRole("button", { name: t("break_apart") }).click();
  expect((await readSent(page, "ArchitectBreakApart")).length).toBe(1);
  await expect(page.getByRole("status")).toHaveText(server("broken_apart").other.replace("{name}", "Town house").replace("{count}", "8"));
  await expect(picked).toHaveCount(0);
});

test("the game's own furniture says it cannot be broken apart", async ({ page }) => {
  await page.goto("/architect/index.html#picked");
  // Building starts over the plot with its tools, the catalogue shut
  await expect(page.locator("[data-panel]")).toBeVisible();
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);
  await page.locator("[data-picked]").getByRole("button", { name: t("break_apart") }).click();
  await expect(page.getByRole("status")).toHaveText(t("break.GameObject"));
});

test("in the player's own view the game has the mouse until something is picked or the pieces open, and L hides the rest", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html#player");
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);
  await expect(page.locator("[data-playing]")).toHaveCount(1);
  await expect(page.locator("[data-crosshair]")).toBeVisible();
  await expect(page.locator("[data-panel]")).toHaveCount(0);
  await expect(page.locator("[data-keys]")).toContainText(t("legend.plot_view"));
  await expect(page.locator("[data-keys]")).not.toContainText(t("legend.paste"));
  expect((await readSent(page, "ArchitectWantsInput")).at(-1)).toEqual([false]);
  await screenshot(page, testInfo, "architect-player");

  // C from the game opens the pieces, and the page asks for the mouse again
  await page.evaluate(() => window.__readym.emit("OpenCatalogue"));
  await expect(page.locator("[data-catalogue]")).toBeVisible();
  expect((await readSent(page, "ArchitectWantsInput")).at(-1)).toEqual([true]);
  await page.keyboard.press("Escape");
  expect((await readSent(page, "ArchitectWantsInput")).at(-1)).toEqual([false]);

  // L from the game hides the bar too, and brings it back
  await page.evaluate(() => window.__readym.emit("ToggleHidden"));
  await expect(page.locator("[data-hidden]")).toHaveCount(1);
  await expect(page.locator("header, aside, section, [data-catalogue], [data-gizmo], [data-crosshair]")).toHaveCount(0);
  await page.evaluate(() => window.__readym.emit("ToggleHidden"));
  await expect(page.locator("[data-keys]")).toBeVisible();
});

test("L hides the interface over the plot, a click on the world still builds, and L or C brings it back", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html");
  // Building starts over the plot with its tools, the catalogue shut
  await expect(page.locator("[data-panel]")).toBeVisible();
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);
  await page.keyboard.press("l");
  await expect(page.locator("[data-hidden]")).toHaveCount(1);
  await expect(page.locator("header, aside, section, [data-catalogue], [data-gizmo]")).toHaveCount(0);
  const point = await at(page, 0.3, 0.4);
  await page.mouse.click(point.x, point.y);
  expect(await readSent(page, "ArchitectGrab")).toHaveLength(1);
  await screenshot(page, testInfo, "architect-hidden");
  await page.keyboard.press("l");
  await expect(page.locator("[data-keys]")).toBeVisible();
  await page.keyboard.press("l");
  await page.keyboard.press("c");
  await expect(page.locator("[data-catalogue]")).toBeVisible();
});

test("the page reads in Polish", async ({ page }, testInfo) => {
  const pl = readTexts("ui.architect", "pl");
  await page.goto("/architect/index.html#polish");
  await expect(page.getByRole("status")).toHaveText(pl("build_hint"));
  await expectNoHorizontalOverflow(page, ".architect__bar");
  await screenshot(page, testInfo, "architect-polish");
});

test("the catalog's props are searched, filtered, paged, dragged onto the plot, and a picture that will not load is drawn", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html");
  await page.getByRole("button", { name: t("pieces") }).click();
  const catalogue = page.getByRole("region", { name: t("drawer") });
  await catalogue.getByRole("tab", { name: t("category.Props") }).click();
  const props = catalogue.locator("[data-props] [data-piece]");
  await expect(props).toHaveCount(48);
  await expect(page.locator("[data-found]")).toHaveText("48 of 60 props");
  await expectNoHorizontalOverflow(page, ".architect__catalogue-panel");
  await screenshot(page, testInfo, "architect-props");

  await catalogue.getByRole("button", { name: t("more") }).click();
  await expect(props).toHaveCount(60);
  await expect(catalogue.getByRole("button", { name: t("more") })).toHaveCount(0);
  const drawn = catalogue.locator('[data-piece="prop.anvildoormcanim019"] img');
  await expect(drawn).toHaveAttribute("src", /^data:image/);

  await catalogue.getByLabel(t("search_label")).fill("bed");
  await expect(page.locator("[data-found]")).toHaveText("10 of 10 props");
  await catalogue.locator('[data-prop-size="Small"]').click();
  await expect(page.locator("[data-found]")).toHaveText(t("nothing_found"));
  await catalogue.locator('[data-prop-size="Any"]').click();
  await catalogue.locator('[data-prop-kind="Furniture"]').click();
  await expect(props).toHaveCount(10);
  await screenshot(page, testInfo, "architect-props-search");

  const bed = catalogue.locator('[data-piece="prop.lcbed03l"]');
  const box = await bed.boundingBox();
  await drag(page, { x: box.x + box.width / 2, y: box.y + box.height / 2 }, await at(page, 0.3, 0.45));
  await page.mouse.up();
  await expect(page.getByRole("status")).toHaveText(server("placed").replace("{name}", "Bed"));
  expect((await readSent(page, "ArchitectGrab")).at(-1)[2]).toBe("prop.lcbed03l");
});

test("the catalogue opened again shows the tab, the words and the place in the list it was left at, and a new search starts at the top", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html");
  await page.getByRole("button", { name: t("pieces") }).click();
  const catalogue = page.getByRole("region", { name: t("drawer") });
  await catalogue.getByRole("tab", { name: t("category.Props") }).click();
  await catalogue.getByLabel(t("search_label")).fill("a");
  // The search waits for the typing to rest, and a new search starts the list at the top: scroll once it has gone
  await expect.poll(async () => JSON.parse((await readSent(page, "ArchitectSearch")).at(-1)[0]).text).toBe("a");
  const list = catalogue.locator("[data-props]");
  await expect(list.locator("[data-piece]").first()).toBeVisible();
  await list.evaluate((element) => (element.scrollTop = element.scrollHeight));
  const left = await list.evaluate((element) => element.scrollTop);
  expect(left).toBeGreaterThan(0);

  await page.evaluate(() => document.activeElement.blur());
  await page.keyboard.press("KeyC");
  await expect(catalogue).toHaveCount(0);
  await page.keyboard.press("KeyC");
  await expect(catalogue.getByRole("tab", { name: t("category.Props") })).toHaveAttribute("aria-selected", "true");
  await expect(catalogue.getByLabel(t("search_label"))).toHaveValue("a");
  await expect.poll(() => list.evaluate((element) => element.scrollTop)).toBe(left);
  await screenshot(page, testInfo, "architect-catalogue-kept");

  await catalogue.getByLabel(t("search_label")).fill("bed");
  await expect.poll(() => list.evaluate((element) => element.scrollTop)).toBe(0);
});

test("the plot's pieces are listed and picked from the list, a box over the ground picks many, and they move and go together", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html");
  // Building starts over the plot with its tools, the catalogue shut
  await expect(page.locator("[data-panel]")).toBeVisible();
  await expect(page.locator("[data-catalogue]")).toHaveCount(0);
  await page.keyboard.press("p");
  const list = page.locator("[data-plot-list]");
  await expect(list.locator("[data-list-piece]")).toHaveCount(4);
  await expect(list.locator(".architect__setting-name")).toHaveText("Pieces on the plot: 4");
  await list.locator('[data-list-piece="103"]').click();
  await expect(page.locator("[data-picked] .architect__picked-name")).toHaveText("Picked: Chandelier");
  await list.locator('[data-list-piece="104"]').click({ modifiers: ["Control"] });
  await expect(page.locator("[data-group] .architect__picked-name")).toHaveText("Picked: 2 pieces");
  await expect(list.locator('[aria-pressed="true"]')).toHaveCount(2);
  await screenshot(page, testInfo, "architect-plot-list");

  await page.keyboard.press("p");
  await expect(list).toHaveCount(0);
  await page.locator('[data-action="done"]').click();
  await expect(page.locator("[data-picked]")).toHaveCount(0);
  await drag(page, await at(page, 0.58, 0.35), await at(page, 0.75, 0.68));
  await expect(page.locator("[data-box]")).toBeVisible();
  await screenshot(page, testInfo, "architect-box");
  await page.mouse.up();
  await expect(page.locator("[data-box]")).toHaveCount(0);
  await expect(page.locator("[data-group] .architect__picked-name")).toHaveText("Picked: 3 pieces");
  await screenshot(page, testInfo, "architect-group");

  await page.keyboard.press("a");
  await expect(page.getByRole("status")).toHaveText("3 pieces moved.");
  await page.locator('[data-group] [data-action="remove"]').click();
  await expect(page.getByRole("status")).toHaveText("3 pieces removed.");
  await expect(page.locator("[data-facts]")).toHaveAttribute("aria-label", "Residential, 12 by 8 tiles, 15 m high, pieces: 1");
});

test("a tab such as Doors lists its own pieces, then the catalog's props its preset finds, and its words narrow both", async ({ page }, testInfo) => {
  await page.goto("/architect/index.html");
  await page.getByRole("button", { name: t("pieces") }).click();
  const catalogue = page.getByRole("region", { name: t("drawer") });
  await catalogue.getByRole("tab", { name: t("category.Doors") }).click();
  await expect(catalogue.locator("[data-from-catalog]")).toHaveText(t("from_catalog"));
  await expect(catalogue.locator('[data-props] [data-piece^="door."], [data-props] [data-piece^="gate."]')).toHaveCount(2);
  await expect(catalogue.locator('[data-props] [data-piece^="prop."]')).toHaveCount(10);
  await expect(catalogue.locator("[data-prop-kind]")).toHaveCount(0);
  await expectNoHorizontalOverflow(page, ".architect__catalogue-panel");
  await screenshot(page, testInfo, "architect-preset-tab");

  await catalogue.getByLabel(t("search_label")).fill("farm");
  await expect(catalogue.locator('[data-props] [data-piece="gate.farm"]')).toBeVisible();
  await expect(catalogue.locator('[data-props] [data-piece="door.coastal-cottage"]')).toHaveCount(0);
  await expect(catalogue.locator('[data-props] [data-piece^="prop."]')).toHaveCount(0);
});
