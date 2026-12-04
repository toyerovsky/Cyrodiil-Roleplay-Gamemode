import { beforeEach, describe, expect, it } from "vitest";
import App from "../notebook/App.vue";
import { createBridge } from "../notebook/bridge.js";
import {
  capitalOf, checkText, checkTitle, cleanText, countLines, insertPicture, isCentred, paperErase, paperToggleCentre, paperWrite,
  readBook, readPicture, toggleCapital, toggleCentre,
} from "../notebook/rules.js";
import { mountPage } from "./readym.js";

const INITIALS = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
const PICTURES = ["courier-header", "emblem-restoration", "knight-painting", "spell-fire"];
const LIMITS = {
  price: 10, maxTitleLength: 40, maxLength: 4000, maxLines: 200, ornaments: "Allowed", initials: INITIALS, pictures: PICTURES,
};
const ESCAPED = { ...LIMITS, ornaments: "Escaped", pictures: [] };
const LEDGER = { id: 7, title: "Varro's ledger", text: "\tDebts\n{J}akben of Bruma: 200 gold.\nRa'Jirr: 35 gold." };
const CARRIED = [
  { id: 7, title: "Varro's ledger" },
  { id: 8, title: "Field notes" },
];

const state = (changes = {}) => JSON.stringify({ notebooks: CARRIED, open: null, gold: 540, ...LIMITS, ...changes });

describe("the notebooks' window", () => {
  let game;
  let page;

  beforeEach(async () => ({ game, page } = await mountPage(App, createBridge)));

  const text = () => page.find('[data-field="text"]');
  const title = () => page.find('[data-field="title"]');
  const status = () => page.find(".notebook__status").text();
  const previewLines = () => page.findAll("[data-line]");

  async function openLedger(changes = {}) {
    const { open = LEDGER, ...rest } = changes;
    await game.emit("State", state(rest));
    await page.find('[data-notebook="7"]').trigger("click");
    await game.emit("State", state({ ...rest, open }));
  }

  // A notebook never written in, which is written freely the first time.
  async function openBlank() {
    await openLedger({ open: { ...LEDGER, text: "" } });
  }

  // What the field does with a key, as the browser asks it before it changes anything.
  async function input(inputType, data = null) {
    const event = new InputEvent("beforeinput", { inputType, data, cancelable: true, bubbles: true });
    text().element.dispatchEvent(event);
    await page.vm.$nextTick();
    return event.defaultPrevented;
  }

  function caretAt(at, end = at) {
    text().element.setSelectionRange(at, end);
  }

  it("tells the game it is there, and shows nothing until the server opens it", () => {
    expect(game.sent).toEqual([["NotebookReady"]]);
    expect(page.find(".notebook").exists()).toBe(false);
  });

  it("opens on the shelf: the carried notebooks and a blank one to buy", async () => {
    await game.emit("State", state());

    expect(page.find(".rp-panel--board").exists()).toBe(true);
    expect(page.findAll("[data-notebook]").map((entry) => entry.text())).toEqual(["Varro's ledger", "Field notes"]);
    expect(page.find("[data-rule]").text()).toBe("It costs 10 gold. You carry 540 gold.");
    expect(page.find('[data-part="book"]').exists()).toBe(false);
    expect(document.activeElement).toBe(page.find('[data-notebook="7"]').element);
    expect(status()).toBe("Open a notebook to write in it, or buy a blank one. Esc leaves.");
  });

  it("opens a picked notebook as a book, its text on the left and the game's reading on the right", async () => {
    await game.emit("State", state());
    await page.find('[data-notebook="7"]').trigger("click");
    expect(game.readSent("NotebookOpen")).toEqual([[7]]);
    expect(status()).toBe("Opening it...");

    await game.emit("State", state({ open: LEDGER }));
    expect(page.find('[data-part="book"]').exists()).toBe(true);
    expect(page.find("[data-open-title]").text()).toBe("Varro's ledger");
    expect(text().element.value).toBe(LEDGER.text);
    expect(document.activeElement).toBe(text().element);
    expect(page.find("[data-count]").text()).toBe("53 / 4000 letters · 3 / 200 lines");
    expect(page.find('[data-action="write"]').element.disabled).toBe(true);

    expect(previewLines().map((line) => line.text())).toEqual(["Varro's ledger", "", "Debts", "akben of Bruma: 200 gold.", "Ra'Jirr: 35 gold."]);
    expect(previewLines().map((line) => line.classes().includes("book__line--centred"))).toEqual([true, false, true, false, false]);
    expect(previewLines()[3].find("[data-initial]").attributes("alt")).toBe("J");
    expect(previewLines()[3].find("[data-initial]").attributes("src")).toContain("initial-j");
  });

  it("reads the markup as typed on a server that escapes ornaments, and has no capital bookmark", async () => {
    await openLedger({ ornaments: "Escaped" });

    expect(previewLines()[3].text()).toBe("{J}akben of Bruma: 200 gold.");
    expect(page.find("[data-initial]").exists()).toBe(false);
    expect(page.find('[data-action="capital"]').exists()).toBe(false);
    expect(status()).toContain("Tab centres a line.");
  });

  it("updates the reading as the reader types", async () => {
    await openLedger();
    await text().setValue("{M}y own hand\n\tCentred");

    expect(previewLines().map((line) => line.text())).toEqual(["Varro's ledger", "", "y own hand", "Centred"]);
    expect(previewLines()[2].find("[data-initial]").attributes("alt")).toBe("M");
    expect(page.find("[data-rule]").text()).toBe("Not written down yet.");
    expect(page.find('[data-action="write"]').element.disabled).toBe(false);
  });

  it("centres the caret's line with Tab, a tab that counts as a letter, and Shift+Tab takes it off", async () => {
    await openBlank();
    await text().setValue("One\nTwo");
    text().element.setSelectionRange(5, 5);
    await text().trigger("keydown", { key: "Tab" });
    expect(text().element.value).toBe("One\n\tTwo");
    expect(text().element.selectionStart).toBe(6);
    expect(page.find('[data-action="centre"]').attributes("aria-pressed")).toBe("true");
    expect(page.find("[data-count]").text()).toBe("8 / 4000 letters · 2 / 200 lines");

    await text().trigger("keydown", { key: "Tab" });
    expect(text().element.value).toBe("One\n\tTwo");

    await text().trigger("keydown", { key: "Tab", shiftKey: true });
    expect(text().element.value).toBe("One\nTwo");
    expect(page.find('[data-action="centre"]').attributes("aria-pressed")).toBe("false");
  });

  it("paints and unpaints the caret's line's first letter from its bookmark, K too, and has none for a number", async () => {
    await openBlank();
    await text().setValue("my debts\n7 Khajiit owe");
    text().element.setSelectionRange(2, 2);
    await text().trigger("click");

    await page.find('[data-action="capital"]').trigger("click");
    expect(text().element.value).toBe("{M}y debts\n7 Khajiit owe");
    expect(page.find('[data-action="capital"]').attributes("aria-pressed")).toBe("true");
    expect(previewLines()[2].find("[data-initial]").attributes("alt")).toBe("M");

    await page.find('[data-action="capital"]').trigger("click");
    expect(text().element.value).toBe("My debts\n7 Khajiit owe");

    text().element.setSelectionRange(12, 12);
    await text().trigger("click");
    expect(page.find('[data-action="capital"]').attributes("aria-disabled")).toBe("true");
    expect(page.find('[data-action="capital"]').attributes("title")).toBe("The line opens with no letter to paint.");
    await page.find('[data-action="capital"]').trigger("click");
    expect(text().element.value).toBe("My debts\n7 Khajiit owe");

    await text().setValue("Khajiit owe");
    text().element.setSelectionRange(1, 1);
    await page.find('[data-action="capital"]').trigger("click");
    expect(text().element.value).toBe("{K}hajiit owe");
    expect(previewLines()[2].find("[data-initial]").attributes("alt")).toBe("K");
  });

  it("puts a picture from the picture drawer on the caret's line, and the preview shows it at its own size", async () => {
    await openLedger();
    await text().setValue("Wanted\n\t");
    text().element.setSelectionRange(8, 8);
    await text().trigger("click");

    await page.find('[data-action="picture"]').trigger("click");
    expect(page.find('[data-action="picture"]').attributes("aria-expanded")).toBe("true");
    expect(page.findAll("[data-picture-name]").map((choice) => choice.attributes("data-picture-name")))
      .toEqual(["courier-header", "knight-painting", "emblem-restoration", "spell-fire"]);
    expect(page.findAll(".book__pictures-heading").map((heading) => heading.text()))
      .toEqual(["Illustrations and maps", "School emblems", "Spell icons"]);

    await page.find('[data-picture-name="knight-painting"]').trigger("click");
    expect(page.find('[data-part="pictures"]').exists()).toBe(false);
    expect(text().element.value).toBe("Wanted\n\t{picture:knight-painting}");
    const picture = previewLines()[3].find("[data-picture]");
    expect(picture.attributes("alt")).toBe("knight-painting");
    expect(picture.attributes("src")).toContain("knight-painting");
    expect(picture.attributes("style")).toContain("width: 32rem");
    expect(previewLines()[3].classes()).toContain("book__line--centred");

    await page.find('[data-action="picture"]').trigger("click");
    window.dispatchEvent(new KeyboardEvent("keydown", { key: "Escape" }));
    await page.vm.$nextTick();
    expect(page.find('[data-part="pictures"]').exists()).toBe(false);
    expect(page.find('[data-part="book"]').exists()).toBe(true);
  });

  it("writes a written notebook as paper: over the letters, blanks for what is taken out, lines kept", async () => {
    await openLedger({ open: { ...LEDGER, text: "1500 due\nPaid" } });
    expect(page.find("[data-paper]").text()).toBe("Written in ink: what you take out leaves a blank, and new lines go after the end.");

    caretAt(2);
    expect(await input("deleteContentBackward")).toBe(true);
    expect(text().element.value).toBe("1\u200300 due\nPaid");
    expect(text().element.selectionStart).toBe(1);

    caretAt(0, 2);
    expect(await input("insertText", "9")).toBe(true);
    expect(text().element.value).toBe("9\u200300 due\nPaid");

    caretAt(8);
    expect(await input("insertText", "!")).toBe(true);
    expect(text().element.value).toBe("9\u200300 due\nPaid");
    expect(await input("insertLineBreak")).toBe(true);
    expect(text().element.value).toBe("9\u200300 due\nPaid");

    caretAt(9);
    expect(await input("deleteContentBackward")).toBe(true);
    expect(text().element.value).toBe("9\u200300 due\nPaid");

    caretAt(13);
    expect(await input("insertLineBreak")).toBe(true);
    expect(await input("insertText", "Owes 40")).toBe(true);
    expect(text().element.value).toBe("9 00 due\nPaid\nOwes 40");
    caretAt(21);
    expect(await input("deleteContentBackward")).toBe(true);
    expect(text().element.value).toBe("9 00 due\nPaid\nOwes 4");
    expect(await input("insertFromPaste")).toBe(false);
  });

  it("wipes no written notebook with a select-all and delete: it turns into blanks of the same lines", async () => {
    await openLedger({ open: { ...LEDGER, text: "Jakben 200\nRa'Jirr 35" } });
    caretAt(0, 21);
    await input("deleteContentBackward");

    expect(text().element.value).toBe("\u2003\u2003\u2003\u2003\u2003\u2003 \u2003\u2003\u2003\n\u2003\u2003\u2003\u2003\u2003\u2003\u2003 \u2003\u2003");
    caretAt(3);
    expect(await input("insertFromPaste")).toBe(true);
  });

  it("centres a written line only over a blank at its start, and puts a picture after the end", async () => {
    await openLedger({ open: { ...LEDGER, text: " Debts\nJakben" } });
    caretAt(2);
    await text().trigger("keydown", { key: "Tab" });
    expect(text().element.value).toBe("\tDebts\nJakben");

    caretAt(9);
    await text().trigger("click");
    await page.find('[data-action="centre"]').trigger("click");
    expect(text().element.value).toBe("\tDebts\nJakben");
    expect(page.find('[data-action="capital"]').attributes("aria-disabled")).toBe("true");
    expect(page.find('[data-action="capital"]').attributes("title"))
      .toBe("A line already written cannot take a painted capital: it would push the letters along.");

    caretAt(1);
    await page.find('[data-action="picture"]').trigger("click");
    await page.find('[data-picture-name="spell-fire"]').trigger("click");
    expect(text().element.value).toBe("\tDebts\nJakben\n{picture:spell-fire}");
  });

  it("has no picture bookmark on a server that escapes ornaments, and shows picture markup as typed", async () => {
    await openLedger({ ornaments: "Escaped", pictures: [] });
    await text().setValue("{picture:knight-painting}");

    expect(page.find('[data-action="picture"]').exists()).toBe(false);
    expect(previewLines()[2].text()).toBe("{picture:knight-painting}");
    expect(page.find("[data-picture]").exists()).toBe(false);
  });

  it("writes the changed text, cleaned as the server keeps it, and takes the server's back", async () => {
    await openLedger();
    await text().setValue("Jakben: paid.\r\nRa'Jirr: 35 gold.\n\n  ");

    await page.find('[data-action="write"]').trigger("click");
    expect(game.readSent("NotebookWrite")).toEqual([[7, "Jakben: paid.\nRa'Jirr: 35 gold."]]);
    expect(status()).toBe("Writing it down...");

    await game.emit("Answer", "\"Varro's ledger\" is written.", true);
    await game.emit("State", state({ open: { ...LEDGER, text: "Jakben: paid.\nRa'Jirr: 35 gold." } }));
    expect(page.find(".notebook__status--done").text()).toBe("\"Varro's ledger\" is written.");
    expect(page.find("[data-rule]").text()).toBe("As it reads in the book.");
  });

  it("writes with Ctrl+Enter, and a plain Enter is a new line", async () => {
    await openLedger();
    await text().setValue("A new line");
    await text().trigger("keydown", { key: "Enter" });
    expect(game.readSent("NotebookWrite")).toEqual([]);
    await text().trigger("keydown", { key: "Enter", ctrlKey: true });
    expect(game.readSent("NotebookWrite")).toEqual([[7, "A new line"]]);
  });

  it("refuses markup and a picture the server does not offer before asking the server, marking the field", async () => {
    await openLedger();
    await text().setValue('Paid. <IMG ID="BOOK/SEAL.DDS">');
    await text().trigger("keydown", { key: "Enter", ctrlKey: true });
    expect(page.find('[role="alert"]').text()).toBe("A notebook takes no '<'.");
    expect(text().attributes("aria-invalid")).toBe("true");

    await text().setValue("{picture:imperial-seal}");
    expect(page.find('[role="alert"]').exists()).toBe(false);
    await text().trigger("keydown", { key: "Enter", ctrlKey: true });
    expect(page.find('[role="alert"]').text()).toBe("There is no such picture here. Pick one from the Picture bookmark.");
    expect(previewLines()[2].text()).toBe("{picture:imperial-seal}");
    expect(game.readSent("NotebookWrite")).toEqual([]);
  });

  it("refuses too many lines, naming the limit", async () => {
    await openLedger({ maxLines: 3 });
    await text().setValue("a\nb\nc\nd");
    await text().trigger("keydown", { key: "Enter", ctrlKey: true });

    expect(game.readSent("NotebookWrite")).toEqual([]);
    expect(page.find('[role="alert"]').text()).toBe("A notebook holds at most 3 lines.");
  });

  it("keeps what the reader types when the server sends the window again", async () => {
    await openLedger();
    await text().setValue("Half a thought");
    await game.emit("State", state({ open: LEDGER, gold: 500 }));
    expect(text().element.value).toBe("Half a thought");
  });

  it("goes back to the shelf, asking once first when the text is not written down", async () => {
    await openLedger();
    await page.find('[data-action="back"]').trigger("click");
    expect(page.find('[data-part="book"]').exists()).toBe(false);

    await page.find('[data-notebook="7"]').trigger("click");
    expect(game.readSent("NotebookOpen")).toEqual([[7]]);
    expect(page.find('[data-part="book"]').exists()).toBe(true);

    await text().setValue("Unfinished");
    window.dispatchEvent(new KeyboardEvent("keydown", { key: "Escape" }));
    await page.vm.$nextTick();
    expect(page.find('[role="alert"]').text()).toBe("This is not written down. Go back again to leave it unwritten.");
    expect(page.find('[data-part="book"]').exists()).toBe(true);

    window.dispatchEvent(new KeyboardEvent("keydown", { key: "Escape" }));
    await page.vm.$nextTick();
    expect(page.find('[data-part="book"]').exists()).toBe(false);
    expect(game.readSent("NotebookClose")).toEqual([]);

    await page.find('[data-notebook="7"]').trigger("click");
    expect(text().element.value).toBe(LEDGER.text);
  });

  it("buys a titled notebook with Enter and opens it as a book", async () => {
    await game.emit("State", state({ notebooks: [] }));
    expect(page.find(".notebook__none").text()).toBe("You carry no notebook.");
    expect(document.activeElement).toBe(title().element);

    await title().setValue("  Debts of the house  ");
    await title().trigger("keydown", { key: "Enter" });
    expect(game.readSent("NotebookCreate")).toEqual([["Debts of the house"]]);
    expect(status()).toBe("Buying a notebook...");

    await game.emit("Answer", "You bought the notebook \"Debts of the house\" for 10 gold. It is in your pack.", true);
    await game.emit("State", state({ notebooks: [{ id: 100, title: "Debts of the house" }], open: { id: 100, title: "Debts of the house", text: "" }, gold: 530 }));
    expect(page.find("[data-open-title]").text()).toBe("Debts of the house");
    expect(text().element.value).toBe("");
    expect(previewLines().map((line) => line.text())).toEqual(["Debts of the house"]);
  });

  it("refuses an empty title, and cannot buy with too little gold", async () => {
    await game.emit("State", state({ notebooks: [] }));
    await page.find('[data-part="new"]').trigger("submit");
    expect(game.readSent("NotebookCreate")).toEqual([]);
    expect(page.find('[role="alert"]').text()).toBe("Give the notebook a title.");

    await game.emit("State", state({ notebooks: [], gold: 4 }));
    expect(page.find('[data-action="buy"]').element.disabled).toBe(true);
    expect(page.find(".notebook__rule--held").text()).toBe("It costs 10 gold. You carry 4 gold.");
  });

  it("shows the server's refusal and leaves the text as typed", async () => {
    await openLedger();
    await text().setValue("Something new");
    await page.find('[data-action="write"]').trigger("click");
    await game.emit("Answer", "You no longer carry that notebook.", false);

    expect(page.find(".notebook__status--refused").text()).toBe("You no longer carry that notebook.");
    expect(text().element.value).toBe("Something new");
  });

  it("leaves on Esc and on Close from the shelf, and empties on the server's close", async () => {
    await game.emit("State", state());
    await page.find('[data-action="close"]').trigger("click");
    window.dispatchEvent(new KeyboardEvent("keydown", { key: "Escape" }));
    expect(game.readSent("NotebookClose")).toEqual([[], []]);

    await game.emit("Closed");
    expect(page.find(".notebook").exists()).toBe(false);
  });
});

describe("the notebook rules on the page", () => {
  it("check a title as the server does", () => {
    expect(checkTitle("", LIMITS)).toBe("title_empty");
    expect(checkTitle("a".repeat(41), LIMITS)).toBe("title_too_long");
    expect(checkTitle("Ledger <1>", LIMITS)).toBe("markup");
    expect(checkTitle("Tab\there", LIMITS)).toBe("control");
    expect(checkTitle("Varro's ledger", LIMITS)).toBeNull();
  });

  it("check a text as the server does: a tab only at a line's start, a capital the game paints", () => {
    expect(checkText("a".repeat(4001), LIMITS)).toBe("too_long");
    expect(checkText(Array(201).fill("x").join("\n"), LIMITS)).toBe("too_many_lines");
    expect(checkText(Array(200).fill("x").join("\n"), LIMITS)).toBeNull();
    expect(checkText("a < b", LIMITS)).toBe("markup");
    expect(checkText("a\u0085b", LIMITS)).toBe("control");
    expect(checkText("a\tb", LIMITS)).toBe("control");
    expect(checkText("\t\tb", LIMITS)).toBe("control");
    expect(checkText("\tCentred\none", LIMITS)).toBeNull();
    expect(checkText("{M}y debts\n\t{T}otal", LIMITS)).toBeNull();
    expect(checkText("{K}hajiit\n{q}uill\n{X}ivilai", LIMITS)).toBeNull();
    expect(checkText("a {K} inside", LIMITS)).toBeNull();
    expect(checkText("\t{picture:knight-painting}", LIMITS)).toBeNull();
    expect(checkText("{picture:imperial-seal}", LIMITS)).toBe("unknown_picture");
    expect(checkText("x\n\t{picture:spell-sun}", LIMITS)).toBe("unknown_picture");
    expect(checkText("{picture:imperial-seal}", ESCAPED)).toBeNull();
    expect(checkText("see {picture:imperial-seal}", LIMITS)).toBeNull();
  });

  it("read a book as the game shows it", () => {
    expect(readBook("Ledger", "", LIMITS)).toEqual([{ centred: true, initial: null, picture: null, blank: null, text: "Ledger" }]);
    expect(readBook("Ledger", "\t{t}otal\n{K}hajiit\n\t{picture:knight-painting}\n{picture:spell-sun}", LIMITS)).toEqual([
      { centred: true, initial: null, picture: null, blank: null, text: "Ledger" },
      { centred: false, initial: null, picture: null, blank: null, text: "" },
      { centred: true, initial: "T", picture: null, blank: null, text: "otal" },
      { centred: false, initial: "K", picture: null, blank: null, text: "hajiit" },
      { centred: true, initial: null, picture: "knight-painting", blank: null, text: "" },
      { centred: false, initial: null, picture: null, blank: null, text: "{picture:spell-sun}" },
    ]);
    expect(readBook("Ledger", "{M}y", ESCAPED)[2]).toEqual({ centred: false, initial: null, picture: null, blank: null, text: "{M}y" });
    expect(readBook("Ledger", "{picture:knight-painting}", ESCAPED)[2])
      .toEqual({ centred: false, initial: null, picture: null, blank: null, text: "{picture:knight-painting}" });
  });

  it("read a scratched picture as its empty room, and erase or write a kept picture line only whole", () => {
    expect(readBook("L", "\t{scratch:knight-painting}", LIMITS)[2])
      .toEqual({ centred: true, initial: null, picture: null, blank: "knight-painting", text: "" });
    expect(readBook("L", "{scratch:imperial-seal}", LIMITS)[2])
      .toEqual({ centred: false, initial: null, picture: null, blank: null, text: "{scratch:imperial-seal}" });

    const kept = "Wanted\n\t{picture:knight-painting}\nGray Fox";
    expect(paperErase(kept, 12, 13, kept.length).text).toBe("Wanted\n\t{scratch:knight-painting}\nGray Fox");
    expect(paperErase(kept, 0, kept.length, kept.length).text)
      .toBe("\u2003\u2003\u2003\u2003\u2003\u2003\n\t{scratch:knight-painting}\n\u2003\u2003\u2003\u2003 \u2003\u2003\u2003");
    const scratched = "a\n{scratch:knight-painting}\nb";
    expect(paperErase(scratched, 2, 6, scratched.length).text).toBe(scratched);
    expect(paperWrite(scratched, 3, "xyz", scratched.length)).toEqual({ text: scratched, caret: 3 });
    expect(paperWrite(kept, 8, "x", kept.length)).toEqual({ text: kept, caret: 8 });
  });

  it("read a picture only from a line that is nothing else", () => {
    expect(readPicture("{picture:knight-painting}")).toBe("knight-painting");
    expect(readPicture("{picture:}")).toBe("");
    for (const other of ["see {picture:knight-painting}", "{picture:knight-painting} here", "{picture:knight-painting}}", "{Picture:x}", ""])
      expect(readPicture(other)).toBeNull();
  });

  it("put a picture on an empty line, keeping its tab, or on a new line after the caret's", () => {
    expect(insertPicture("", 0, "spell-fire")).toEqual({ text: "{picture:spell-fire}", caret: 20 });
    expect(insertPicture("a\n\t\nb", 3, "spell-fire")).toEqual({ text: "a\n\t{picture:spell-fire}\nb", caret: 23 });
    expect(insertPicture("Wanted\nGray Fox", 2, "knight-painting")).toEqual({ text: "Wanted\n{picture:knight-painting}\nGray Fox", caret: 32 });
    expect(insertPicture("Wanted", 6, "knight-painting")).toEqual({ text: "Wanted\n{picture:knight-painting}", caret: 32 });
  });

  it("toggle the caret's line's centring and capital", () => {
    expect(toggleCentre("ab\ncd", 4)).toEqual({ text: "ab\n\tcd", caret: 5 });
    expect(toggleCentre("ab\n\tcd", 5)).toEqual({ text: "ab\ncd", caret: 4 });
    expect(toggleCentre("", 0)).toEqual({ text: "\t", caret: 1 });
    expect(isCentred("ab\n\tcd", 4)).toBe(true);
    expect(isCentred("ab\n\tcd", 1)).toBe(false);

    expect(capitalOf("\tmy", 2, INITIALS)).toBe("can");
    expect(toggleCapital("\tmy", 3, INITIALS)).toEqual({ text: "\t{M}y", caret: 5 });
    expect(capitalOf("\t{M}y", 5, INITIALS)).toBe("on");
    expect(toggleCapital("\t{M}y", 5, INITIALS)).toEqual({ text: "\tMy", caret: 3 });
    expect(capitalOf("Khajiit", 0, INITIALS)).toBe("can");
    expect(capitalOf("", 0, INITIALS)).toBe("none");
    expect(capitalOf("7 gold", 0, INITIALS)).toBe("none");
    expect(capitalOf("{picture:spell-fire}", 0, INITIALS)).toBe("none");
    expect(toggleCapital("Khajiit", 0, INITIALS)).toEqual({ text: "{K}hajiit", caret: 0 });
    expect(toggleCapital("7 gold", 0, INITIALS)).toEqual({ text: "7 gold", caret: 0 });
  });

  it("erase and write as paper over the kept text, as anywhere after it", () => {
    expect(paperErase("1500 due", 0, 2, 8)).toEqual({ text: "\u2003\u200300 due", caret: 0 });
    expect(paperErase("ab\ncd", 1, 4, 5)).toEqual({ text: "a\u2003\n\u2003d", caret: 1 });
    expect(paperErase("ab\ncdEF", 4, 6, 5)).toEqual({ text: "ab\nc\u2003F", caret: 4 });
    expect(paperErase("a b", 0, 3, 3)).toEqual({ text: "\u2003 \u2003", caret: 0 });
    expect(paperWrite("  00 due", 0, " 9", 8)).toEqual({ text: " 900 due", caret: 2 });
    expect(paperWrite("ab\ncd", 1, "xyz", 5)).toEqual({ text: "ax\ncd", caret: 2 });
    expect(paperWrite("ab", 2, "\nnew", 2)).toEqual({ text: "ab\nnew", caret: 6 });
    expect(paperToggleCentre(" ab", 2)).toEqual({ text: "\tab", caret: 2 });
    expect(paperToggleCentre("\tab", 2)).toEqual({ text: "\u2003ab", caret: 2 });
    expect(paperToggleCentre("\u2003ab", 2)).toEqual({ text: "\tab", caret: 2 });
    expect(paperToggleCentre("ab", 1)).toEqual({ text: "ab", caret: 1 });
  });

  it("clean a text to one kind of line end, nothing after the last line", () => {
    expect(cleanText("a\r\nb\rc\n\n  ")).toBe("a\nb\nc");
    expect(countLines("")).toBe(0);
    expect(countLines("a\nb")).toBe(2);
  });
});
