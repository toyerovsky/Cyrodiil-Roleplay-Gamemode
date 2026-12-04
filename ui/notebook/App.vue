<script setup>
import { computed, nextTick, onMounted, onUnmounted, ref, useId, useTemplateRef } from "vue";
import { RpButton, RpPanel } from "../rp/index.js";
import { fill, usePageTexts } from "../shared/locale.js";
import { isComposing, isHeldPress } from "../shared/press.js";
import {
  ALLOWED, capitalOf, checkText, checkTitle, cleanText, countLines, insertPicture, isCentred, lineAround, paperErase, paperToggleCentre,
  paperWrite, readBook, toggleCapital, toggleCentre,
} from "./rules.js";
import PICTURE_SIZES from "./pictures.json";

// The game's painted capitals, by letter.
const CAPITALS = Object.fromEntries(Object.entries(import.meta.glob("./art/initial-*.webp", { eager: true, import: "default" }))
  .map(([path, url]) => [path.slice(-6, -5).toUpperCase(), url]));
// Small copies of the game's book pictures, by the SDK's names, and the kinds the picker groups them in.
const PICTURES = Object.fromEntries(Object.entries(import.meta.glob("./art/pictures/*.webp", { eager: true, import: "default" }))
  .map(([path, url]) => [path.slice("./art/pictures/".length, -".webp".length), url]));
const PICTURE_KINDS = ["illustrations", "birthsigns", "emblems", "spells"];
const KIND_PREFIX = { birthsigns: "birthsign-", emblems: "emblem-", spells: "spell-" };
// The game draws a picture at its own size, in px of 1080p as the page's are.
const REM_PX = 16;

const props = defineProps({ bridge: { type: Object, required: true } });

const { t } = usePageTexts(props.bridge, "notebook");

// The window as the server last sent it, null while it is closed.
const window_ = ref(null);
// "shelf" picks or buys a notebook, "book" writes in the open one.
const screen = ref("shelf");
const text = ref("");
const title = ref("");
const caret = ref(0);
// The picture bookmark's drawer is open.
const picking = ref(false);
const problem = ref(null);
const answer = ref(null);
// Back was pressed once with the text not written down: a second press leaves it unwritten.
const leaving = ref(false);
// What the page waits for the server to answer: "writing", "buying", "opening" or null.
const pending = ref(null);
const textField = useTemplateRef("textField");
const titleField = useTemplateRef("titleField");
const preview = useTemplateRef("preview");
const fieldId = useId();
const problemId = `${fieldId}-problem`;

const open = computed(() => window_.value?.open ?? null);
const ornaments = computed(() => window_.value.ornaments === ALLOWED);
const changed = computed(() => !!open.value && cleanText(text.value) !== open.value.text);
// A notebook written in is paper: its kept text, as the server last sent it, is written over rather than edited.
const keptLength = computed(() => open.value?.text.length ?? 0);
const paper = computed(() => keptLength.value > 0);
const onKeptLine = computed(() => paper.value && lineAround(text.value, caret.value).start < keptLength.value);
const letters = computed(() => fill(t.value.count, { count: text.value.length, max: window_.value.maxLength }));
const lines = computed(() => fill(t.value.lines, { count: countLines(text.value), max: window_.value.maxLines }));
const priceLine = computed(() => fill(t.value.price, { price: window_.value.price, gold: window_.value.gold }));
const poor = computed(() => window_.value.gold < window_.value.price);
const book = computed(() => readBook(open.value.title, text.value, window_.value));
const centred = computed(() => isCentred(text.value, caret.value));
const capital = computed(() => capitalOf(text.value, caret.value, window_.value.initials));
const pictureGroups = computed(() => PICTURE_KINDS
  .map((kind) => ({ kind, names: window_.value.pictures.filter((name) => kindOf(name) === kind) }))
  .filter((group) => group.names.length > 0));
// The preview's line the caret is on: the title and the empty line under it come first.
const caretLine = computed(() => 2 + countLines(text.value.slice(0, caret.value) + "x") - 1);
const status = computed(() => (pending.value ? t.value[pending.value] : (answer.value?.text ?? hint.value)));
const hint = computed(() => {
  if (screen.value === "book") return ornaments.value ? t.value.hint_book : t.value.hint_book_plain;
  return window_.value.notebooks.length ? t.value.hint_shelf : t.value.hint_new;
});
const capitalHint = computed(() => {
  if (onKeptLine.value) return t.value.capital_paper;
  if (capital.value === "none") return t.value.capital_none;
  return capital.value === "on" ? t.value.capital_off : t.value.capital_on;
});

// The limit each refusal names.
const LIMIT_OF = { title_too_long: "maxTitleLength", too_long: "maxLength", too_many_lines: "maxLines" };

function explain(code) {
  const limit = LIMIT_OF[code];
  return fill(t.value[`problem_${code}`], limit ? { max: window_.value[limit] } : {});
}

function clearSaid() {
  problem.value = null;
  answer.value = null;
  leaving.value = false;
}

function pick(notebook) {
  if (pending.value) return;
  clearSaid();
  if (open.value?.id === notebook.id) {
    showBook();
    return;
  }

  pending.value = "opening";
  props.bridge.open(notebook.id);
}

async function showBook() {
  screen.value = "book";
  await nextTick();
  textField.value?.focus();
  textField.value?.setSelectionRange(text.value.length, text.value.length);
  readCaret();
}

async function showShelf() {
  screen.value = "shelf";
  picking.value = false;
  clearSaid();
  text.value = open.value?.text ?? "";
  await nextTick();
  (page().querySelector("[data-notebook]") ?? titleField.value)?.focus();
}

function page() {
  return document.querySelector(".notebook");
}

function back() {
  if (pending.value) return;
  if (changed.value && !leaving.value) {
    problem.value = t.value.leave_unwritten;
    leaving.value = true;
    return;
  }

  showShelf();
}

function buy() {
  if (pending.value) return;
  const wanted = title.value.trim();
  const refused = checkTitle(wanted, window_.value);
  if (refused) {
    problem.value = explain(refused);
    titleField.value.focus();
    return;
  }

  clearSaid();
  pending.value = "buying";
  props.bridge.create(wanted);
}

function write() {
  if (pending.value || !open.value) return;
  const cleaned = cleanText(text.value);
  const refused = checkText(cleaned, window_.value);
  if (refused) {
    problem.value = explain(refused);
    textField.value.focus();
    return;
  }

  clearSaid();
  pending.value = "writing";
  props.bridge.write(open.value.id, cleaned);
}

// Puts the toggled text in the field and keeps the caret where the reader was.
async function apply(result) {
  if (result.text.length > window_.value.maxLength) {
    problem.value = explain("too_long");
    return;
  }

  text.value = result.text;
  onTyped();
  await nextTick();
  textField.value.focus();
  textField.value.setSelectionRange(result.caret, result.caret);
  caret.value = result.caret;
}

function centre() {
  const at = textField.value?.selectionStart ?? caret.value;
  const kept = paper.value && lineAround(text.value, at).start < keptLength.value;
  apply(kept ? paperToggleCentre(text.value, at) : toggleCentre(text.value, at));
}

function paintCapital() {
  if (capital.value === "none" || onKeptLine.value) return;
  apply(toggleCapital(text.value, textField.value?.selectionStart ?? caret.value, window_.value.initials));
}

function kindOf(name) {
  return PICTURE_KINDS.find((kind) => KIND_PREFIX[kind] && name.startsWith(KIND_PREFIX[kind])) ?? "illustrations";
}

// A scratched picture's room: as wide and tall as the picture was, and empty
function blankStyle(name) {
  const [width, height] = PICTURE_SIZES[name];
  return { width: `${width / REM_PX}rem`, aspectRatio: `${width} / ${height}` };
}

// The game stretches a picture to the size it is drawn at, whatever its texture's shape
function pictureStyle(name) {
  const [width, height] = PICTURE_SIZES[name];
  return { width: `${width / REM_PX}rem`, aspectRatio: `${width} / ${height}` };
}

async function togglePicker() {
  picking.value = !picking.value;
  await nextTick();
  if (picking.value) document.querySelector("[data-picture-name]")?.focus();
  else textField.value?.focus();
}

async function placePicture(name) {
  picking.value = false;
  const at = paper.value ? text.value.length : (textField.value?.selectionStart ?? caret.value);
  await apply(insertPicture(text.value, at, name));
}

// Over a written notebook the field writes as on paper (rules.js, paperWrite and paperErase): typing goes over the
// letters, taking out leaves blanks, a new line or a paste only after the kept text.
function onBeforeInput(event) {
  if (!paper.value) return;
  const field = textField.value;
  const start = field.selectionStart;
  const end = field.selectionEnd;
  const kept = keptLength.value;
  const type = event.inputType;
  if ((type === "insertFromPaste" || type === "insertFromDrop") && start >= kept) return;

  event.preventDefault();
  if (type === "insertText" || type === "insertReplacementText" || type === "insertLineBreak" || type === "insertParagraph") {
    const typed = type === "insertLineBreak" || type === "insertParagraph" ? "\n" : (event.data ?? event.dataTransfer?.getData("text/plain") ?? "");
    const erased = start === end ? { text: text.value, caret: start } : paperErase(text.value, start, end, kept);
    apply(paperWrite(erased.text, erased.caret, typed, kept));
  } else if (type.startsWith("delete")) {
    const backward = type.includes("Backward");
    const from = start !== end ? start : (backward ? Math.max(0, start - 1) : start);
    const to = start !== end ? end : (backward ? start : Math.min(text.value.length, start + 1));
    apply(paperErase(text.value, from, to, kept));
  }
}

function readCaret() {
  if (!textField.value) return;
  caret.value = textField.value.selectionStart;
  nextTick(keepCaretLineInView);
}

// The preview scrolls to the line the caret is on. The page is its lines' offset parent.
function keepCaretLineInView() {
  const page = preview.value;
  const line = page?.querySelector(`[data-line="${caretLine.value}"]`);
  if (!line) return;
  if (line.offsetTop < page.scrollTop) page.scrollTop = line.offsetTop;
  else if (line.offsetTop + line.offsetHeight > page.scrollTop + page.clientHeight) page.scrollTop = line.offsetTop + line.offsetHeight - page.clientHeight;
}

async function onState(view) {
  const opening = !window_.value;
  const shown = window_.value?.open?.id;
  window_.value = view;
  if (pending.value === "opening") pending.value = null;

  // Another notebook, or this one as just written: its text from the server. While the reader types, theirs stays.
  if (view.open && (view.open.id !== shown || opening || !changed.value)) text.value = view.open.text;
  if (opening) {
    screen.value = "shelf";
    clearSaid();
    pending.value = null;
    title.value = "";
  }

  // The server opens another notebook only when asked to, or when one was just bought.
  if (view.open && (opening || view.open.id !== shown)) {
    showBook();
    return;
  }
  if (!view.open && screen.value === "book") {
    showShelf();
    return;
  }

  if (!opening) return;
  await nextTick();
  (page()?.querySelector("[data-notebook]") ?? titleField.value)?.focus();
}

function onAnswer(said, done) {
  pending.value = null;
  answer.value = { text: said, done };
  if (done) title.value = "";
}

function close() {
  window_.value = null;
  answer.value = null;
  pending.value = null;
}

function leave() {
  if (window_.value) props.bridge.close();
}

function onKeydown(event) {
  if (!window_.value || isComposing(event)) return;
  if (isHeldPress(event)) {
    event.preventDefault();
    return;
  }

  const inText = event.target === textField.value;
  if (event.key === "Escape") {
    event.preventDefault();
    if (picking.value) togglePicker();
    else if (screen.value === "book") back();
    else leave();
  } else if (event.key === "Enter" && event.ctrlKey && inText) {
    event.preventDefault();
    write();
  } else if (event.key === "Tab" && inText && !event.ctrlKey && !event.altKey && (event.shiftKey ? centred.value : !centred.value)) {
    event.preventDefault();
    centre();
  } else if (event.key === "Enter" && event.target === titleField.value) {
    event.preventDefault();
    buy();
  }
}

function onTyped() {
  problem.value = null;
  leaving.value = false;
  readCaret();
}

onMounted(() => {
  props.bridge.onState(onState);
  props.bridge.onAnswer(onAnswer);
  props.bridge.onClosed(close);
  window.addEventListener("keydown", onKeydown);
  document.addEventListener("selectionchange", readCaret);
  props.bridge.signalReady();
});

onUnmounted(() => {
  window.removeEventListener("keydown", onKeydown);
  document.removeEventListener("selectionchange", readCaret);
});
</script>

<template>
  <div v-if="window_" class="notebook" :class="`notebook--${screen}`">
    <RpPanel v-if="screen === 'shelf'" class="notebook__shelf" variant="board" :title="t.title">
      <nav class="notebook__carried" :aria-label="t.list">
        <ul v-if="window_.notebooks.length" class="notebook__list">
          <li v-for="notebook in window_.notebooks" :key="notebook.id">
            <button
              type="button"
              class="notebook__entry rp-entry"
              :aria-busy="pending === 'opening' ? 'true' : undefined"
              :data-notebook="notebook.id"
              @click="pick(notebook)"
            >
              {{ notebook.title }}
            </button>
          </li>
        </ul>
        <p v-else class="notebook__none">{{ t.none }}</p>
      </nav>

      <form class="notebook__new" novalidate data-part="new" @submit.prevent="buy">
        <h2 class="notebook__heading">{{ t.new_heading }}</h2>
        <label :for="`${fieldId}-title`" class="notebook__label">{{ t.title_label }}</label>
        <input
          :id="`${fieldId}-title`"
          ref="titleField"
          v-model="title"
          class="notebook__field"
          :maxlength="window_.maxTitleLength"
          spellcheck="false"
          autocomplete="off"
          :aria-invalid="problem ? 'true' : undefined"
          :aria-describedby="problem ? problemId : undefined"
          data-field="title"
          @input="onTyped"
        >
        <p v-if="problem" :id="problemId" class="notebook__problem" role="alert">{{ problem }}</p>
        <div class="notebook__acts">
          <p class="notebook__rule" :class="{ 'notebook__rule--held': poor }" data-rule>{{ priceLine }}</p>
          <RpButton variant="primary" type="submit" :disabled="!!pending || poor" :aria-busy="pending === 'buying'" data-action="buy">{{ t.buy }}</RpButton>
        </div>
      </form>

      <p class="notebook__status" :class="answer && !pending && (answer.done ? 'notebook__status--done' : 'notebook__status--refused')" role="status">
        {{ status }}
      </p>
      <div class="notebook__footer">
        <RpButton data-action="close" @click="leave">{{ t.close }}</RpButton>
      </div>
    </RpPanel>

    <section v-else-if="open" class="notebook__book" :aria-label="open.title" data-part="book">
      <div class="book">
        <div class="book__marks book__marks--left" role="toolbar" :aria-label="t.marks">
          <button type="button" class="book__mark" data-action="back" @click="back">{{ t.back }}</button>
          <button
            type="button"
            class="book__mark"
            :aria-pressed="centred ? 'true' : 'false'"
            :title="t.centre_hint"
            data-action="centre"
            @mousedown.prevent
            @click="centre"
          >
            {{ t.centre }}
          </button>
          <button
            v-if="ornaments"
            type="button"
            class="book__mark"
            :aria-pressed="capital === 'on' ? 'true' : 'false'"
            :aria-disabled="capital === 'none' || onKeptLine ? 'true' : undefined"
            :title="capitalHint"
            data-action="capital"
            @mousedown.prevent
            @click="paintCapital"
          >
            {{ t.capital }}
          </button>
          <button
            v-if="ornaments && window_.pictures.length"
            type="button"
            class="book__mark"
            :aria-expanded="picking ? 'true' : 'false'"
            aria-controls="notebook-pictures"
            :title="t.picture_hint"
            data-action="picture"
            @mousedown.prevent
            @click="togglePicker"
          >
            {{ t.picture }}
          </button>
        </div>
        <div class="book__marks book__marks--right">
          <button
            type="button"
            class="book__mark book__mark--write"
            :disabled="!!pending || !changed"
            :aria-busy="pending === 'writing'"
            data-action="write"
            @click="write"
          >
            {{ t.write }}
          </button>
        </div>

        <form class="book__page book__page--left" novalidate data-part="write" @submit.prevent="write">
          <h2 class="book__title" data-open-title>{{ open.title }}</h2>
          <label :for="fieldId" class="book__label">{{ t.text_label }}</label>
          <textarea
            :id="fieldId"
            ref="textField"
            v-model="text"
            class="book__field"
            :maxlength="window_.maxLength"
            spellcheck="false"
            :aria-invalid="problem && !leaving ? 'true' : undefined"
            :aria-describedby="problem ? problemId : `${fieldId}-hint`"
            data-field="text"
            @beforeinput="onBeforeInput"
            @input="onTyped"
            @click="readCaret"
            @keyup="readCaret"
          />
          <p :id="`${fieldId}-hint`" class="book__counts">
            <span data-count>{{ letters }} · {{ lines }}</span>
            <span v-if="paper" data-paper>{{ t.paper }}</span>
            <span data-rule>{{ changed ? t.unsaved : t.saved }}</span>
          </p>
        </form>

        <div ref="preview" class="book__page book__page--right" role="document" :aria-label="t.preview" tabindex="0" data-part="preview">
          <p
            v-for="(line, index) in book"
            :key="index"
            class="book__line"
            :class="{ 'book__line--centred': line.centred, 'book__line--title': index === 0, 'book__line--caret': index === caretLine }"
            :data-line="index"
          >
            <img
              v-if="line.picture"
              class="book__picture"
              :src="PICTURES[line.picture]"
              :alt="line.picture"
              :style="pictureStyle(line.picture)"
              data-picture
            ><span v-else-if="line.blank" class="book__blank" :style="blankStyle(line.blank)" data-blank /><template v-else><img v-if="line.initial" class="book__initial" :src="CAPITALS[line.initial]" :alt="line.initial" data-initial>{{ line.text || " " }}</template>
          </p>
        </div>

        <div v-if="picking" id="notebook-pictures" class="book__pictures" role="dialog" :aria-label="t.pictures" data-part="pictures">
          <p class="book__pictures-hint">{{ t.pictures_hint }}</p>
          <section v-for="group in pictureGroups" :key="group.kind" class="book__pictures-group">
            <h3 class="book__pictures-heading">{{ t[`pictures_${group.kind}`] }}</h3>
            <ul class="book__pictures-list" :class="`book__pictures-list--${group.kind}`">
              <li v-for="name in group.names" :key="name">
                <button
                  type="button"
                  class="book__pictures-choice"
                  :data-picture-name="name"
                  @click="placePicture(name)"
                >
                  <img :src="PICTURES[name]" alt="">
                  <span>{{ name }}</span>
                </button>
              </li>
            </ul>
          </section>
        </div>
      </div>

      <p v-if="problem" :id="problemId" class="notebook__problem notebook__problem--book" role="alert">{{ problem }}</p>
      <p
        v-else
        class="notebook__status notebook__status--book"
        :class="answer && !pending && (answer.done ? 'notebook__status--done' : 'notebook__status--refused')"
        role="status"
      >
        {{ status }}
      </p>
    </section>
  </div>
</template>
