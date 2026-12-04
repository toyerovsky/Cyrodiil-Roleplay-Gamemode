// The server's checks of a title and a text (NotebookRules), so the page refuses before it asks, and the way the game's
// book reads a text, for the preview. A line that starts with a tab is centred. When the server allows ornaments, "{M}" at
// its start (after the tab) is the game's painted capital M, and a line that is just "{picture:knight-painting}" shows that
// picture of the game's books. Both stay as typed when the server escapes them.
const LINE_END = "\n";
export const CENTRE = "\t";
const INITIAL = /^\{([A-Za-z])\}/;
const INITIAL_LENGTH = 3;
const OPEN_PICTURE = "{picture:";
const OPEN_SCRATCH = "{scratch:";
const CLOSE_PICTURE = "}";

export const ALLOWED = "Allowed";
export const ESCAPED = "Escaped";

// As C#'s char.IsControl: U+0000 to U+001F and U+007F to U+009F.
function isControl(letter) {
  const code = letter.charCodeAt(0);
  return code < 0x20 || (code >= 0x7f && code <= 0x9f);
}

export function cleanText(text) {
  return text.replace(/\r\n?/g, LINE_END).trimEnd();
}

export function checkTitle(title, limits) {
  if (title.length === 0) return "title_empty";
  if (title.length > limits.maxTitleLength) return "title_too_long";
  if (title.includes("<")) return "markup";
  return [...title].some(isControl) ? "control" : null;
}

function bodyOf(line) {
  return line.startsWith(CENTRE) ? line.slice(1) : line;
}

// The capital "{m}" or "{M}" at the start of a line's body asks for, null when there is no such markup.
export function readInitial(body) {
  const found = INITIAL.exec(body);
  return found ? found[1].toUpperCase() : null;
}

export function checkText(text, limits) {
  if (text.length > limits.maxLength) return "too_long";
  const lines = text.split(LINE_END);
  if (lines.length > limits.maxLines) return "too_many_lines";
  if (text.includes("<")) return "markup";

  if (lines.some((line) => [...bodyOf(line)].some(isControl))) return "control";
  if (limits.ornaments !== ALLOWED) return null;
  const named = (line) => readPicture(bodyOf(line)) ?? readScratch(bodyOf(line));
  return lines.some((line) => named(line) !== null && !limits.pictures.includes(named(line)))
    ? "unknown_picture"
    : null;
}

// The picture a line that is only "{picture:name}" asks for, null for any other line.
export function readPicture(body) {
  return readWhole(body, OPEN_PICTURE);
}

// The scratched picture a line that is only "{scratch:name}" keeps the room of, null for any other line.
export function readScratch(body) {
  return readWhole(body, OPEN_SCRATCH);
}

function readWhole(body, open) {
  const whole = body.startsWith(open) && body.indexOf(CLOSE_PICTURE) === body.length - 1;
  return whole ? body.slice(open.length, -1) : null;
}

function isPictureLine(line) {
  return readPicture(bodyOf(line)) !== null || readScratch(bodyOf(line)) !== null;
}

export function pictureMarkup(name) {
  return `${OPEN_PICTURE}${name}${CLOSE_PICTURE}`;
}

export function countLines(text) {
  return text.length === 0 ? 0 : text.split(LINE_END).length;
}

// The lines the game's book shows: the title centred, an empty line, then the text. Each is {centred, initial, picture,
// blank, text}: initial the painted capital's letter or null, picture a picture's name or null, blank the name of the
// picture scratched out there, whose room stays empty, or null. A picture players may not use stays as typed, as the
// server builds it.
export function readBook(title, text, limits) {
  const plain = (centred, body) => ({ centred, initial: null, picture: null, blank: null, text: body });
  const lines = [plain(true, title)];
  if (text.length === 0) return lines;

  lines.push(plain(false, ""));
  for (const line of text.split(LINE_END)) {
    const centred = line.startsWith(CENTRE);
    const body = bodyOf(line);
    if (limits.ornaments !== ALLOWED) {
      lines.push(plain(centred, body));
      continue;
    }

    const picture = readPicture(body);
    const blank = readScratch(body);
    const initial = readInitial(body);
    if (picture !== null && limits.pictures.includes(picture)) lines.push({ centred, initial: null, picture, blank: null, text: "" });
    else if (blank !== null && limits.pictures.includes(blank)) lines.push({ centred, initial: null, picture: null, blank, text: "" });
    else if (initial) lines.push({ centred, initial, picture: null, blank: null, text: body.slice(INITIAL_LENGTH) });
    else lines.push(plain(centred, body));
  }

  return lines;
}

// The text with a picture on the caret's line when it is empty (keeping its tab), else on a new line after it, and the
// caret at the picture's end.
export function insertPicture(text, caret, name) {
  const { start, end } = lineAround(text, caret);
  const markup = pictureMarkup(name);
  const body = start === end ? "" : bodyOf(text.slice(start, end));
  if (body.length === 0) {
    const at = text.startsWith(CENTRE, start) ? start + 1 : start;
    return { text: text.slice(0, at) + markup + text.slice(end), caret: at + markup.length };
  }

  return { text: text.slice(0, end) + LINE_END + markup + text.slice(end), caret: end + 1 + markup.length };
}

// Where the caret's line starts and ends in the text.
export function lineAround(text, caret) {
  const start = text.lastIndexOf(LINE_END, caret - 1) + 1;
  const found = text.indexOf(LINE_END, caret);
  return { start, end: found === -1 ? text.length : found };
}

// The text with the caret's line centred, or no longer centred, and where the caret goes.
export function toggleCentre(text, caret) {
  const { start } = lineAround(text, caret);
  if (text.startsWith(CENTRE, start)) return { text: text.slice(0, start) + text.slice(start + 1), caret: Math.max(start, caret - 1) };
  return { text: text.slice(0, start) + CENTRE + text.slice(start), caret: caret + 1 };
}

export function isCentred(text, caret) {
  return text.startsWith(CENTRE, lineAround(text, caret).start);
}

// "on" when the caret's line opens with a capital's markup, "can" when its first letter has a painted capital, "none"
// when it has not (K, Q, X, a digit or nothing).
export function capitalOf(text, caret, initials) {
  const { start, end } = lineAround(text, caret);
  const body = bodyOf(text.slice(start, end));
  if (readInitial(body)) return "on";
  return body.length > 0 && /[A-Za-z]/.test(body[0]) && initials.includes(body[0].toUpperCase()) ? "can" : "none";
}

// The text with the caret's line's first letter in a capital's markup, or out of it, and where the caret goes.
export function toggleCapital(text, caret, initials) {
  const { start } = lineAround(text, caret);
  const at = text.startsWith(CENTRE, start) ? start + 1 : start;
  const state = capitalOf(text, caret, initials);
  if (state === "on") {
    const letter = text[at + 1];
    const moved = caret > at ? Math.max(at, caret - (INITIAL_LENGTH - 1)) : caret;
    return { text: text.slice(0, at) + letter + text.slice(at + INITIAL_LENGTH), caret: moved };
  }
  if (state === "can") {
    const marked = `{${text[at].toUpperCase()}}`;
    return { text: text.slice(0, at) + marked + text.slice(at + 1), caret: caret > at ? caret + INITIAL_LENGTH - 1 : caret };
  }
  return { text, caret };
}

// What a scratched letter leaves: an em space, as wide as an M, so the gap shows (NotebookRules.ScratchMark).
export const SCRATCH = " ";

function isBlank(letter) {
  return letter === " " || letter === SCRATCH;
}

// Paper: a notebook written in keeps its text, the first keptLength letters of the field, as on paper. A letter taken
// out leaves a blank, a letter typed goes over the one under the caret, and the lines stay where they are; past the kept
// text, what is written edits as anywhere until it is written down. The server holds the same rules (CompareAsPaper).

// The text with start to end taken out, and the caret at start: kept letters become scratch marks (a line end stays), a
// kept picture is scratched out whole and keeps its room, what was written past the kept text goes.
export function paperErase(text, start, end, keptLength) {
  let out = text;
  if (end > keptLength) out = out.slice(0, Math.max(start, keptLength)) + out.slice(end);
  if (start >= keptLength) return { text: out, caret: start };

  const keptEnd = Math.min(end, keptLength);
  const letters = out.split("");
  let lineStart = out.lastIndexOf(LINE_END, start - 1) + 1;
  while (lineStart < keptEnd) {
    const found = out.indexOf(LINE_END, lineStart);
    const lineEnd = found === -1 ? out.length : found;
    const line = out.slice(lineStart, lineEnd);
    if (readPicture(bodyOf(line)) !== null) {
      const open = lineStart + line.indexOf(OPEN_PICTURE);
      for (let i = 0; i < OPEN_SCRATCH.length; i++) letters[open + i] = OPEN_SCRATCH[i];
    } else if (readScratch(bodyOf(line)) === null) {
      for (let i = Math.max(start, lineStart); i < Math.min(keptEnd, lineEnd); i++) if (!isBlank(letters[i])) letters[i] = SCRATCH;
    }
    lineStart = lineEnd + 1;
  }
  return { text: letters.join(""), caret: start };
}

// The text with what was typed written at the caret, and where the caret goes. Over the kept text a letter replaces the
// one under the caret, and a line end or the end of a kept line stops the writing.
export function paperWrite(text, caret, typed, keptLength) {
  let out = text;
  let at = caret;
  for (const letter of typed) {
    if (at >= keptLength) {
      out = out.slice(0, at) + letter + out.slice(at);
      at += 1;
      continue;
    }
    const { start, end } = lineAround(out, at);
    if (letter === LINE_END || out[at] === LINE_END || isPictureLine(out.slice(start, end))) break;
    out = out.slice(0, at) + letter + out.slice(at + 1);
    at += 1;
  }
  return { text: out, caret: at };
}

// Centring a line of the kept text: its leading tab becomes a blank, or a leading blank a tab; any other line stays.
export function paperToggleCentre(text, caret) {
  const { start } = lineAround(text, caret);
  if (text[start] === CENTRE) return { text: text.slice(0, start) + SCRATCH + text.slice(start + 1), caret };
  if (isBlank(text[start])) return { text: text.slice(0, start) + CENTRE + text.slice(start + 1), caret };
  return { text, caret };
}
