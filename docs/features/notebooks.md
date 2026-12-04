# Notebooks

## 1. What it is

A notebook is an item a character buys, names and writes in. It sits in the inventory like any book, and opened
there it shows what was written in the game's own book screen, in the game's font and ink. It can be given, traded,
dropped, looted or stolen, and whoever carries it may read it and write in it.

## 2. Rules (as the player sees them)

- **The shelf:** `/notebook` or Notebooks on the G wheel opens the shelf, the player menu's board: the notebooks the
  character carries and a blank one to buy by its title for 10 gold. A bought notebook is in the pack a moment later
  and opens at once.
- **The book:** a notebook opens as the game's open book. The left page is the text to change, the right page reads it
  live as the game's book will, in a book's font and brown ink (the game turns its pages itself, the preview scrolls).
  Bookmarks out of the top of the book: Notebooks (back to the shelf; with the text not written down it asks once),
  Centre, Capital and Write it down (Ctrl+Enter). Esc goes back, and Esc on the shelf closes it. A notebook holds 4000
  letters on at most 200 lines, a title 40 letters.
- **Centring:** a tab at the start of a line centres it, and counts as a letter. Tab in the text (or the Centre
  bookmark) centres the line the caret is on, Shift+Tab moves it back.
- **Painted capitals:** `{M}` at the start of a line (after its tab, if any) draws the game's painted capital M, as
  the game's own books open a chapter, and counts as three letters. The Capital bookmark puts the line's first letter
  in it, or takes it out. The game paints all 26 letters.
- **Pictures:** a line that is only `{picture:knight-painting}` (after its tab, if any, which centres it) shows that
  picture of the game's own books, at its size in the game (shrunk to fit a page, at most 560 by 660, as the book's page
  cannot place a wider one and would print its tag): illustrations and maps, the birthsigns, the six school
  emblems and the spell icons, 92 in all (listed below). The Picture bookmark opens a drawer of them and puts the one
  picked on the caret's line when it is empty, else on a new line under it. A server owner may keep some for the
  server's own documents (`hiddenPictures`), and then a player's notebook cannot use them.
- **Escaping:** a server owner may escape capitals and pictures (`ornaments`): `{M}` and `{picture:...}` then stay as
  typed and the page has no Capital or Picture bookmark.
- **Reading:** opened from the inventory, a notebook reads its title on top, centred, then its text, its lines centred
  and its capitals painted as written.
- **Who may write:** anyone who carries it. A ledger taken from a merchant can be read and changed: forgery is play.
- **Paper:** a notebook's first text is written freely. After that it is paper for everyone, its buyer too: a letter
  taken out leaves an em space (as wide as an M, so the gap shows in the book's proportional font), a letter typed goes over the one under the caret, the lines stay where they are, and new
  lines or a paste go only after the end. So "1500 due" forged to 900 reads " 900 due", its gap showing. A picture is scratched out only whole (one scratch): its line becomes
  `{scratch:name}`, which the book draws as an empty room of the picture's size (the SDK's `IBookPictures.Blank`, a
  transparent picture), so the page keeps its layout and nothing can be written there. A new line in the middle of
  written text is allowed, as scratching the words off and writing them again on it. The server marks a scratched letter so whatever blank the page sent (`NotebookRules.MarkScratches`). The editor
  writes that way (overwrite) and the server holds the same rule (`NotebookRules.CompareAsPaper`), refusing a change
  that changes a picture other than scratching it out.
- **What writing takes, unsaid:** writing letters needs a quill (`00023D63`) and an inkwell (`00023D61`) in the pack,
  scratching letters off a written notebook a knife (`00019117`), and one writing scratches at most `maxScratches`
  (40) letters, so no book is wiped at once. Without them, or past the limit, the change does not take, and the writer
  is answered as ever: nothing in the game says what it takes, players find it out.
- **What it takes:** plain letters, line ends, a tab only at a line's start, and the markup of capitals and pictures. No
  `<` (the book screen would read it as the game's own markup), no other special characters, and no picture the
  server does not offer. A picture the server hides after it was written reads as typed.
- A notebook not carried cannot be read from the window. One lying on the ground reads to anyone within about 28 m of
  it, as the game lets a book be read before it is picked up; one in another's pack reads once taken.

## 3. Ways in

| Way in | What it does | Code |
|---|---|---|
| `/notebook`, G wheel Notebooks | Opens or closes the window | `Notebooks/NotebookWindows` |
| The window's New notebook | Buys a notebook by its title | `Notebooks.Create` |
| The window's Write it down | Keeps the new text of a carried notebook | `Notebooks.Write` |
| The game's inventory | Reads a notebook | the SDK's `IBookTexts` |

## 4. How it works

- **Each notebook is a custom item** (`ICustomItems`): the key `cyrodiilrp.notebook.<id>`, a copy of "Brief Journal"
  (`0x0008239F`, a book with no script and no skill lesson) named by its title, worth nothing.
- **Its text goes through the SDK's `IBookTexts`**: the server sends a book's text only to the players who carry it,
  and again when it changes. The client gives it to the game's book screen as it opens that book.
- **Database:** `notebooks` (title, text, who bought it and when, who wrote it last and when; migration `Notebooks`).
  No foreign key ties a notebook to a character: it outlives the one who wrote it. At start every notebook is defined
  again with its text.
- **Lines, capitals and pictures:** `NotebookRules.BuildBook` turns each line into an SDK `BookLine`: its alignment
  and, for `{M}`, the initial `M` and the rest of the line, or for `{picture:name}`, the SDK's `BookPicture` of that
  name. A picture is a row of the remaster's `DT_BookImageSet` (`/Game/UI/Legacy/ModalLayer/book`), the table its book
  screen draws pictures from, by the path the original game's book text named it with; `BookPicture` names each row
  but the capitals. The hook writes it as the same picture tag. The client's native book hook puts the game's own picture tag for the
  capital before the line, written as the game's own books write it:
  `<IMG ID="BOOK/FANCY_FONT/M_65X62.DDS" width="desired" height="desired"/>` (without the closing `/>` the book prints
  the tag as letters). The page's `rules.js` mirrors the checks and the reading.
- **The page:** `ui/notebook/`, the shelf on `RpPanel` `board`, the book on `notebook/art/book.webp` (T_UI_Book) with
  the capitals `initial-<letter>.webp` from the game's `book/fancy_font` and small copies of the pictures in
  `notebook/art/pictures` with their sizes in `notebook/pictures.json`, all baked by `ui/scripts/bake-game-art.py`,
  the bookmarks the menu paper (T_UI_MenuRight) squashed, the text in EB Garamond.
- **Config:** `notebooks` (`price`, `maxTitleLength`, `maxLength`, `maxLines`, `ornaments`, `hiddenPictures`), see `DEVELOPMENT.md`. A setting that
  would let a notebook grow past what a book holds (16 KB) stops the mod at start.
- **Audit:** `notebook.create` and `notebook.write` (the notebook, its title, the text's length).

## 5. The pictures by name

- **Illustrations and maps:** `akaviri-diary-1`, `akaviri-diary-2`, `amber-armor`, `bloody-page-1`, `bloody-page-2`, `courier-header`, `knight-painting`, `madness-armor`, `mysterium-xarxes-1`, `mysterium-xarxes-2`, `stone-sketch-1`, `stone-sketch-2`.
- **Birthsigns:** `birthsign-apprentice`, `birthsign-atronach`, `birthsign-lady`, `birthsign-lord`, `birthsign-lover`, `birthsign-mage`, `birthsign-ritual`, `birthsign-serpent`, `birthsign-shadow`, `birthsign-steed`, `birthsign-thief`, `birthsign-tower`, `birthsign-warrior`.
- **School emblems:** `emblem-alteration`, `emblem-conjuration`, `emblem-destruction`, `emblem-illusion`, `emblem-mysticism`, `emblem-restoration`.
- **Spell icons:** `spell-absorb`, `spell-attribute`, `spell-bound-armor`, `spell-bound-weapon`, `spell-burden`, `spell-calm`, `spell-chameleon`, `spell-charm`, `spell-clannfear`, `spell-command`, `spell-cure`, `spell-daedroth`, `spell-demoralize`, `spell-detect-life`, `spell-disintegrate`, `spell-dispel`, `spell-drain`, `spell-dremora`, `spell-dremora-lord`, `spell-feather`, `spell-fire`, `spell-fire-shield`, `spell-flame-atronach`, `spell-fortify`, `spell-fortify-magicka`, `spell-frenzy`, `spell-frost`, `spell-frost-atronach`, `spell-frost-shield`, `spell-ghost`, `spell-gloom-wraith`, `spell-headless-zombie`, `spell-invisibility`, `spell-lich`, `spell-light-eye`, `spell-lightning-shield`, `spell-night-eye`, `spell-open`, `spell-paralyze`, `spell-rally`, `spell-reflect`, `spell-resist`, `spell-restore`, `spell-scamp`, `spell-shield`, `spell-shock`, `spell-silence`, `spell-skeleton`, `spell-soul-trap`, `spell-spider-daedra`, `spell-storm-atronach`, `spell-stunted-magicka`, `spell-sun`, `spell-telekinesis`, `spell-turn-undead`, `spell-water-breathing`, `spell-water-walking`, `spell-weakness`, `spell-wraith`, `spell-xivilai`, `spell-zombie`.

The table has seven more, the wanted poster, the maps of Pale Pass, Gratham's cave and the wayshrines, the test of
patience, the Umbacano sketch and the Elder Scroll: their textures are 1024 wide, the original game showed them in
notes and scrolls, and the book page cannot place them at any size (it prints their tag as letters).

## 6. Not built yet

- A first-time guide card for the window.
- The staff reading a notebook from the panel (the database and the audit hold everything).
- Documents the mode issues with pictures, such as a guild's seal, which a player's notebook can never carry.
