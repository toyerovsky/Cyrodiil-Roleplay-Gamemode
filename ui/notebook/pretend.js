import notebook from "../../locales/en/notebook.json";
import sizes from "./pictures.json";

const ANSWER_MS = 50;
const LIMITS = { price: 10, maxTitleLength: 40, maxLength: 4000, maxLines: 200, ornaments: "Allowed", initials: "ABCDEFGHIJKLMNOPQRSTUVWXYZ", pictures: Object.keys(sizes) };

const LEDGER =
  "\tDebts owed to the house of Varro\n\n" +
  "{J}akben of Bruma, 200 gold for silks, due the last Loredas of Frostfall.\n" +
  "Ra'Jirr of the Elven Gardens, 35 gold, pays late but pays.\n" +
  "Dovesi Dran, 120 gold for a cart of Colovian wine. Never pays without the Watch at his door.\n\n" +
  "\tCollect in person. Show this book and the house seal.";

const POSTER = "{picture:courier-header}\n\tWanted\n\t{picture:knight-painting}\n\tFor the theft of the Elder Scroll, 1000 gold.";

const CARRIED = [{ id: 7, title: "Varro's ledger" }, { id: 8, title: "Field notes" }];
const MANY = Array.from({ length: 14 }, (_, index) => ({ id: 20 + index, title: `Ledger of the season, book ${index + 1}` }));

// #book: the ledger open. #plain: the same on a server that writes {M} as typed. #poster: a notebook of pictures. #new: nothing carried, a blank one to
// buy. #poor: too little gold for one. #full: a notebook at its last letter. #many: more notebooks than the shelf shows.
const SCENARIOS = {
  "": { notebooks: CARRIED, open: null, gold: 540 },
  book: { notebooks: CARRIED, open: { id: 7, title: "Varro's ledger", text: LEDGER }, gold: 540 },
  plain: { notebooks: CARRIED, open: { id: 7, title: "Varro's ledger", text: LEDGER }, gold: 540, ornaments: "Escaped", pictures: [] },
  poster: { notebooks: [{ id: 9, title: "Wanted" }], open: { id: 9, title: "Wanted", text: POSTER }, gold: 540 },
  new: { notebooks: [], open: null, gold: 540 },
  poor: { notebooks: [], open: null, gold: 4 },
  full: { notebooks: [{ id: 9, title: "A long confession" }], open: { id: 9, title: "A long confession", text: "a".repeat(LIMITS.maxLength) }, gold: 0 },
  many: { notebooks: MANY, open: null, gold: 90 },
};

export function pretendGame(readym) {
  const scenario = SCENARIOS[location.hash.slice(1)] ?? SCENARIOS[""];
  const state = { ...LIMITS, ...scenario, notebooks: [...scenario.notebooks] };
  const texts = { 7: LEDGER, 8: "", ...(scenario.open ? { [scenario.open.id]: scenario.open.text } : {}) };
  let nextId = 100;

  const send = () => setTimeout(() => readym.emit("State", JSON.stringify(state)), ANSWER_MS);
  const answer = (text, done) => setTimeout(() => readym.emit("Answer", text, done), ANSWER_MS);
  const show = (id) => {
    const found = state.notebooks.find((notebook) => notebook.id === id);
    state.open = found ? { ...found, text: texts[id] ?? "" } : null;
  };

  readym.onSend((name, args) => {
    if (name === "NotebookReady") send();
    if (name === "NotebookClose") setTimeout(() => readym.emit("Closed"), 0);

    if (name === "NotebookOpen") {
      show(args[0]);
      send();
    }

    if (name === "NotebookCreate") {
      const title = args[0].trim();
      if (state.gold < state.price) {
        answer(notebook["notebook.poor"].replace("{price}", state.price), false);
        return;
      }
      state.gold -= state.price;
      const id = nextId++;
      state.notebooks = [...state.notebooks, { id, title }];
      show(id);
      answer(notebook["notebook.created"].replace("{title}", title).replace("{price}", state.price), true);
      send();
    }

    if (name === "NotebookWrite") {
      const [id, text] = args;
      texts[id] = text.replace(/\r\n?/g, "\n").trimEnd();
      show(id);
      answer(notebook["notebook.written"].replace("{title}", state.open.title), true);
      send();
    }
  });
}
