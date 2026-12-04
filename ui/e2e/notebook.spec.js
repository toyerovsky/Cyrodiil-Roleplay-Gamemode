import { test, expect, readTexts, screenshot, readSent, expectNoHorizontalOverflow } from "./fixtures.js";

const t = readTexts("ui.notebook");
const server = readTexts("notebook");

test("a merchant opens their ledger from the shelf, centres a line, paints a capital and writes a debt paid", async ({ page }, testInfo) => {
  await page.goto("/notebook/index.html");
  const shelf = page.getByRole("navigation", { name: t("list") });
  await expect(page.getByRole("region", { name: t("title") })).toBeVisible();
  await expect(shelf.getByRole("listitem")).toHaveText(["Varro's ledger", "Field notes"]);
  await expect(shelf.getByRole("button", { name: "Varro's ledger" })).toBeFocused();
  await expectNoHorizontalOverflow(page, ".notebook__shelf");
  await screenshot(page, testInfo, "notebook-shelf");

  await page.keyboard.press("Enter");
  const book = page.getByRole("region", { name: "Varro's ledger" });
  const field = page.getByLabel(t("text_label"));
  const preview = page.getByRole("document", { name: t("preview") });
  await expect(book).toBeVisible();
  await expect(field).toBeFocused();
  await expect(field).toHaveValue(/^\tDebts owed to the house of Varro\n/);
  await expect(preview.locator("[data-line]").first()).toHaveText("Varro's ledger");
  await expect(preview.locator("[data-line='2']")).toHaveClass(/book__line--centred/);
  await expect(preview.locator("[data-initial]")).toHaveAttribute("alt", "J");
  await expect(page.getByRole("button", { name: t("write") })).toBeDisabled();
  await expectNoHorizontalOverflow(page, ".notebook__book");
  await screenshot(page, testInfo, "notebook-book");

  await field.press("Control+End");
  await field.press("Enter");
  await field.pressSequentially("paid in full by Ra'Jirr on Tirdas.");
  await page.getByRole("button", { name: t("capital") }).click();
  await field.press("Tab");
  await expect(field).toBeFocused();
  await expect(field).toHaveValue(/\n\t\{P\}aid in full by Ra'Jirr on Tirdas\.$/);
  await expect(page.getByRole("button", { name: t("centre") })).toHaveAttribute("aria-pressed", "true");
  await expect(page.getByRole("button", { name: t("capital") })).toHaveAttribute("aria-pressed", "true");
  const last = preview.locator("[data-line]").last();
  await expect(last).toHaveClass(/book__line--centred/);
  await expect(last).toHaveClass(/book__line--caret/);
  await expect(last.locator("[data-initial]")).toHaveAttribute("alt", "P");
  await expect(last).toBeInViewport();
  await expect(page.locator("[data-rule]")).toHaveText(t("unsaved"));
  await screenshot(page, testInfo, "notebook-marked");

  await field.press("Control+Enter");
  await expect(page.getByRole("status")).toHaveText(server("written").replace("{title}", "Varro's ledger"));
  await expect(page.locator("[data-rule]")).toHaveText(t("saved"));
  const [[id, written]] = await readSent(page, "NotebookWrite");
  expect(id).toBe(7);
  expect(written.endsWith("\tCollect in person. Show this book and the house seal.\n\t{P}aid in full by Ra'Jirr on Tirdas.")).toBe(true);
  await screenshot(page, testInfo, "notebook-written");

  await page.getByRole("button", { name: t("back") }).click();
  await shelf.getByRole("button", { name: "Field notes" }).click();
  await expect(page.getByRole("region", { name: "Field notes" })).toBeVisible();
  await expect(field).toHaveValue("");
  expect(await readSent(page, "NotebookOpen")).toEqual([[7], [8]]);
});

test("a wanted notice gets the game's poster from the picture drawer, by keyboard, and writes it down", async ({ page }, testInfo) => {
  await page.goto("/notebook/index.html#new");
  await page.getByLabel(t("title_label")).fill("Wanted");
  await page.getByLabel(t("title_label")).press("Enter");
  const field = page.getByLabel(t("text_label"));
  await expect(field).toBeFocused();
  await field.press("Tab");
  await expect(page.getByRole("button", { name: t("centre") })).toHaveAttribute("aria-pressed", "true");

  const drawer = page.getByRole("dialog", { name: t("pictures") });
  await page.getByRole("button", { name: t("picture") }).click();
  await expect(drawer).toBeVisible();
  await expect(drawer.getByRole("heading")).toHaveText([t("pictures_illustrations"), t("pictures_birthsigns"), t("pictures_emblems"), t("pictures_spells")]);
  await expect(drawer.getByRole("button")).toHaveCount(92);
  await expect(drawer.getByRole("button").first()).toBeFocused();
  await screenshot(page, testInfo, "notebook-picture-drawer");

  await drawer.getByRole("button", { name: "knight-painting" }).focus();
  await page.keyboard.press("Enter");
  await expect(drawer).toHaveCount(0);
  await expect(field).toBeFocused();
  await expect(field).toHaveValue("\t{picture:knight-painting}");
  const preview = page.getByRole("document", { name: t("preview") });
  await expect(preview.locator("[data-picture]")).toHaveAttribute("alt", "knight-painting");
  await field.press("End");
  await field.press("Enter");
  await field.pressSequentially("Gray Fox, 1000 gold");
  await field.press("Control+Enter");
  await expect(page.getByRole("status")).toHaveText(server("written").replace("{title}", "Wanted"));
  expect((await readSent(page, "NotebookWrite"))[0][1]).toBe("\t{picture:knight-painting}\nGray Fox, 1000 gold");

  await page.getByRole("button", { name: t("picture") }).click();
  await page.keyboard.press("Escape");
  await expect(drawer).toHaveCount(0);
  await expect(page.getByRole("region", { name: "Wanted" })).toBeVisible();
});

test("a notebook of pictures reads them in the preview at their size, within the page", async ({ page }, testInfo) => {
  await page.goto("/notebook/index.html#poster");
  const preview = page.getByRole("document", { name: t("preview") });
  await expect(preview.locator("[data-picture]")).toHaveCount(2);
  await expectNoHorizontalOverflow(page, ".notebook__book");
  const sizes = await preview.locator("[data-picture]").evaluateAll((pictures) => pictures.map((picture) =>
    picture.getBoundingClientRect().width <= picture.closest("[data-part=preview]").getBoundingClientRect().width));
  expect(sizes).toEqual([true, true]);
  await screenshot(page, testInfo, "notebook-poster");
});

test("a picture the server does not offer is refused, and a forged seal is never sent", async ({ page }, testInfo) => {
  await page.goto("/notebook/index.html#book");
  const field = page.getByLabel(t("text_label"));
  await field.fill("{picture:imperial-seal}");
  await field.press("Control+Enter");
  await expect(page.getByRole("alert")).toHaveText(t("problem_unknown_picture"));
  await expect(field).toHaveAttribute("aria-invalid", "true");
  await screenshot(page, testInfo, "notebook-unknown-picture");

  await field.fill('Paid in full. <IMG ID="BOOK/SEAL.DDS">');
  await field.press("Control+Enter");
  await expect(page.getByRole("alert")).toHaveText(t("problem_markup"));
  expect(await readSent(page, "NotebookWrite")).toEqual([]);
});

test("on a server that escapes ornaments the markup reads as typed and there is no capital bookmark", async ({ page }, testInfo) => {
  await page.goto("/notebook/index.html#plain");
  const preview = page.getByRole("document", { name: t("preview") });
  await expect(preview.locator("[data-line='4']")).toHaveText(/^\{J\}akben of Bruma/);
  await expect(preview.locator("[data-initial]")).toHaveCount(0);
  await expect(page.getByRole("button", { name: t("capital") })).toHaveCount(0);
  await expect(page.getByRole("button", { name: t("picture") })).toHaveCount(0);
  await expect(page.getByRole("status")).toHaveText(t("hint_book_plain"));
  await screenshot(page, testInfo, "notebook-plain");
});

test("leaving a book with the text not written down asks once, then the shelf leaves on Esc", async ({ page }, testInfo) => {
  await page.goto("/notebook/index.html#book");
  const field = page.getByLabel(t("text_label"));
  await field.press("Control+End");
  await field.pressSequentially(" Unfinished");
  await page.keyboard.press("Escape");
  await expect(page.getByRole("alert")).toHaveText(t("leave_unwritten"));
  await screenshot(page, testInfo, "notebook-leaving");

  await page.keyboard.press("Escape");
  await expect(page.getByRole("region", { name: t("title") })).toBeVisible();
  await page.keyboard.press("Escape");
  await expect(page.getByRole("region", { name: t("title") })).toHaveCount(0);
  expect(await readSent(page, "NotebookWrite")).toEqual([]);
  expect(await readSent(page, "NotebookClose")).toEqual([[]]);
});

test("someone with nothing to write in buys a notebook by its title and it opens as a book", async ({ page }, testInfo) => {
  await page.goto("/notebook/index.html#new");
  const title = page.getByLabel(t("title_label"));
  await expect(page.getByText(t("none"))).toBeVisible();
  await expect(title).toBeFocused();
  await expect(page.locator("[data-rule]")).toHaveText("It costs 10 gold. You carry 540 gold.");
  await screenshot(page, testInfo, "notebook-new");

  await page.getByRole("button", { name: t("buy") }).click();
  await expect(page.getByRole("alert")).toHaveText(t("problem_title_empty"));
  await expect(title).toHaveAttribute("aria-invalid", "true");
  await screenshot(page, testInfo, "notebook-untitled");

  await title.fill("Debts of the house");
  await title.press("Enter");
  await expect(page.getByRole("region", { name: "Debts of the house" })).toBeVisible();
  await expect(page.getByLabel(t("text_label"))).toHaveValue("");
  await expect(page.getByLabel(t("text_label"))).toBeFocused();
  await expect(page.getByRole("status")).toHaveText(server("created").replace("{title}", "Debts of the house").replace("{price}", "10"));
  expect(await readSent(page, "NotebookCreate")).toEqual([["Debts of the house"]]);
  await screenshot(page, testInfo, "notebook-bought");
});

test("too little gold holds the purchase", async ({ page }, testInfo) => {
  await page.goto("/notebook/index.html#poor");
  await expect(page.locator("[data-rule]")).toHaveText("It costs 10 gold. You carry 4 gold.");
  await expect(page.getByRole("button", { name: t("buy") })).toBeDisabled();
  await screenshot(page, testInfo, "notebook-poor");
});

test("a full notebook's page scrolls inside the book, its counts at their limits", async ({ page }, testInfo) => {
  await page.goto("/notebook/index.html#full");
  await expect(page.locator("[data-count]")).toHaveText("4000 / 4000 letters · 1 / 200 lines");
  await expectNoHorizontalOverflow(page, ".notebook__book");
  await expect(page.getByRole("button", { name: t("write") })).toBeInViewport();
  await screenshot(page, testInfo, "notebook-full");
});

test("a long shelf scrolls inside the board and the close button stays in sight", async ({ page }, testInfo) => {
  await page.goto("/notebook/index.html#many");
  const entries = page.getByRole("navigation", { name: t("list") }).getByRole("listitem");
  await expect(entries).toHaveCount(14);
  await entries.last().scrollIntoViewIfNeeded();
  await expect(entries.last()).toBeInViewport();
  await expect(page.getByRole("button", { name: t("close") })).toBeInViewport();
  await expect(page.getByRole("button", { name: t("buy") })).toBeInViewport();
  await expectNoHorizontalOverflow(page, ".notebook__shelf");
  await screenshot(page, testInfo, "notebook-many");
});

test("a forger changes a written sum by real keys: the old digits leave blanks, nothing moves and nothing is wiped", async ({ page }, testInfo) => {
  await page.goto("/notebook/index.html#book");
  const field = page.getByLabel(t("text_label"));
  await expect(page.locator("[data-paper]")).toHaveText(t("paper"));
  const before = await field.inputValue();
  const at = before.indexOf("200 gold");

  await field.evaluate((element, start) => element.setSelectionRange(start + 1, start + 1), at);
  await page.keyboard.press("Backspace");
  await page.keyboard.type("9");
  await page.keyboard.press("Enter");
  const forged = await field.inputValue();
  expect(forged.slice(at, at + 8)).toBe("900 gold");
  expect(forged.length).toBe(before.length);
  expect(forged.split("\n").length).toBe(before.split("\n").length);
  await screenshot(page, testInfo, "notebook-paper-forged");

  await field.press("Control+a");
  await page.keyboard.press("Delete");
  const wiped = await field.inputValue();
  expect(wiped.length).toBe(before.length);
  expect(wiped.replace(/[ \t\u2003]/g, "")).toBe("\n".repeat(before.split("\n").length - 1));
  await screenshot(page, testInfo, "notebook-paper-wiped");
});

test("a scratched-out picture keeps its room empty, and nothing is written into it", async ({ page }, testInfo) => {
  await page.goto("/notebook/index.html#poster");
  const field = page.getByLabel(t("text_label"));
  const preview = page.getByRole("document", { name: t("preview") });
  const painting = preview.locator("[data-picture][alt='knight-painting']");
  await expect(painting).toBeVisible();
  const room = await painting.boundingBox();

  const text = await field.inputValue();
  const at = text.indexOf("{picture:knight-painting}") + 5;
  await field.evaluate((element, start) => element.setSelectionRange(start, start), at);
  await page.keyboard.press("Backspace");
  await expect(field).toHaveValue(text.replace("{picture:knight-painting}", "{scratch:knight-painting}"));
  await expect(painting).toHaveCount(0);
  const blank = preview.locator("[data-blank]");
  await expect(blank).toHaveCount(1);
  const kept = await blank.boundingBox();
  expect(Math.abs(kept.width - room.width)).toBeLessThan(1);
  expect(Math.abs(kept.height - room.height)).toBeLessThan(1);

  await page.keyboard.type("forged");
  await expect(field).toHaveValue(text.replace("{picture:knight-painting}", "{scratch:knight-painting}"));
  await screenshot(page, testInfo, "notebook-picture-scratched");
});
