import { existsSync, readdirSync, readFileSync, statSync } from "node:fs";
import { extname, join, relative, resolve, sep } from "node:path";
import { PAGES } from "../pages.js";

const DIST = resolve(import.meta.dirname, "../dist");
// The preview's own names. __readym as a whole word: a page may wrap the game's own __readym_cursor (shared/cursor.js).
const PREVIEW_ONLY = [
  { name: "pretendGame", pattern: /pretendGame/ },
  { name: "__readym", pattern: /__readym(?!\w)/ },
];
const KB = 1024;
// Every player downloads the pages with the mod: past this, something big came in unnoticed (a font's every subset).
// The guides' eleven pictures take about 430 KB of it, the fishing's twenty painted ones about 290 KB, the architect page
// about 34 KB, the zone's name with the face that stands in for the game's about 30 KB, the trade permits' seals and
// terms about 5 KB, the notebooks' book about 670 KB (the game's open book, its 26 painted capitals, small copies of
// the 92 pictures of the game's books for the picture drawer and the EB Garamond the book is written in), the chooser of
// a plot's home about 4 KB.
const MOST_BYTES = 3000 * KB;
// The dice board apart (vite.config.js puts its files under dice/): three.js, the board, four dice and twelve sets of
// their pictures, about 5.5 MB.
const DICE = "dice";
const DICE_MOST_BYTES = 7168 * KB;

function listFiles(dir) {
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    return statSync(path).isDirectory() ? listFiles(path) : [path];
  });
}

const all = listFiles(DIST);
const problems = PAGES.filter(({ name }) => !existsSync(join(DIST, name, "index.html"))).map(({ name }) => `${name}/index.html is missing`);
for (const board of ["board", "board-negative"])
  if (!existsSync(join(DIST, `dice/models/${board}.js`))) problems.push(`dice/models/${board}.js is missing`);
for (const path of all) {
  if (extname(path) === ".woff") problems.push(`${relative(DIST, path)} is a woff copy of a woff2 font`);
  if (![".js", ".html"].includes(extname(path))) continue;
  const content = readFileSync(path, "utf8");
  for (const { name, pattern } of PREVIEW_ONLY) if (pattern.test(content)) problems.push(`${relative(DIST, path)} carries the browser preview (${name})`);
}

const isDice = (path) => relative(DIST, path).split(sep)[0] === DICE;
const sizeOf = (paths) => paths.reduce((sum, path) => sum + statSync(path).size, 0);
const bytes = sizeOf(all.filter((path) => !isDice(path)));
const diceBytes = sizeOf(all.filter(isDice));
if (bytes > MOST_BYTES) problems.push(`the pages are ${(bytes / KB).toFixed(0)} KB, more than ${MOST_BYTES / KB} KB`);
if (diceBytes > DICE_MOST_BYTES) problems.push(`the dice board is ${(diceBytes / KB).toFixed(0)} KB, more than ${DICE_MOST_BYTES / KB} KB`);

if (problems.length) {
  console.error(`The built pages are not fit to ship:\n${problems.join("\n")}`);
  process.exit(1);
}

console.log(`dist checked: ${PAGES.length} pages, ${all.length} files, ${(bytes / KB).toFixed(0)} KB and the dice board ${(diceBytes / KB).toFixed(0)} KB`);
