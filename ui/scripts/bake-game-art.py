"""Bakes the game's own UI textures into the pictures the pages' design system draws with (ui/rp/art/game).

The pages take the remaster's own pieces: the menu paper, its paper buttons and filter chips, the list's highlight, the
ornament under a title, the HUD's dark box and the boss bar's diamond tab, and the notebook's page the open book and the
painted capitals the game's books open with (ui/notebook/art). Some come as the game ships them, some as
masks the game colours at run time (the separator, the feather), which this colours once. Each is cut and sized for
1080p, where a page's px are, and saved as WebP to keep the pages under check-dist's budget.

    python -I scripts/bake-game-art.py "<export>/Art/UI"

<export> is a retoc export of the game's paks. The pictures it writes are committed with the pages, and the
notification's pieces with the Jobs mod's panel: run it again only after changing a cut or a colour below.
"""
import os
import shutil
import sys

import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(__file__), '..', 'rp', 'art', 'game')

# The notebook's book: the game's open book and the painted capitals its books open with, the letters it has one of.
BOOK_OUT = os.path.join(os.path.dirname(__file__), '..', 'notebook', 'art')
INITIALS = 'abcdefghijklmnopqrstuvwxyz'
INITIAL_HEIGHT = 72

# The game's own pictures a notebook may show, by the SDK's names (BookPicture.Names): a small copy of each for the
# editor. The sizes the book draws them at are the SDK's (BookPicture.Width and Height), kept in ui/notebook/pictures.json,
# which a test checks against the SDK.
PICTURES_OUT = os.path.join(BOOK_OUT, 'pictures')
PICTURE_LONGEST = 128
ICON_LONGEST = 64
PICTURE_QUALITY = 60
ILLUSTRATIONS = {
    'akaviri-diary-1': 'ms12akaviridiary01', 'akaviri-diary-2': 'ms12akaviridiary02', 'amber-armor': 'amberarmor',
    'bloody-page-1': 'ms02page01', 'bloody-page-2': 'ms02page02', 'courier-header': 'broadsheetheader01',
    'knight-painting': 'ndpainting', 'madness-armor': 'madnessarmor',
    'mysterium-xarxes-1': 'mysteriumxarxespg1', 'mysterium-xarxes-2': 'mysteriumxarxespg2',
    'stone-sketch-1': 'sq04sketches01', 'stone-sketch-2': 'sq04sketches02',
    }
BIRTHSIGNS = ('apprentice', 'atronach', 'lady', 'lord', 'lover', 'mage', 'ritual', 'serpent', 'shadow', 'steed', 'thief',
              'tower', 'warrior')
SCHOOLS = ('alteration', 'conjuration', 'destruction', 'illusion', 'mysticism', 'restoration')
# The spell icons, by the folder of their school, a name ending in the school's word (or "damage" for destruction).
SPELL_ENDINGS = {'alteration': 'alteration', 'conjuration': 'conjuration', 'destruction': 'damage', 'illusion': 'illusion',
                 'mysticism': 'mysticism', 'restoration': 'restoration'}
SPELL_NAMES = {'fortify-magicka': 'fortify_magicka_ultiplier'}
# Icons in the folders that the game's book table has no row of, so no book can show them.
SKIPPED_SPELLS = {'darkness', 'lock', 'paralyze-01', 'poison', 'reflect-damage', 'skeleton-archer', 'spell--absorption', 'vampirism'}

# The Jobs mod's progress panel is a notification too, a plain page shipped with that mod: it takes the same pieces.
JOBS_OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'mods', 'Jobs', 'Content', 'web', 'art')
JOBS_PIECES = ('plate.webp', 'plate-crown.webp', 'plate-foot.webp', 'notice-tab.webp')

INK = (43, 29, 14)
GOLD = (216, 180, 107)
ENTRY_TINT = (236, 222, 196)

# The HUD's box is black at 60% over the scene, too thin for 4.5:1 under white text in daylight. The boss bar's 80%,
# which the notifications take from, holds it.
PLATE_FILL_ALPHA = 204

WEBP_QUALITY = 84

# Where the clip lies on T_UI_PlayerMenu_Background (1024 square), and a stretch of wooden band beside it to paint over it.
CLIP_SPAN = (140, 900)
CLIP_BOTTOM = 80
BAND_TILE = (30, 140)

# One tab of T_Tab_1 (lowered) and of T_Tab_3 (raised, with the paper under it), both 1024 x 256.
TAB_DOWN = (433, 0, 604, 97)
TAB_UP = (432, 0, 600, 112)


def load(root, relative):
    return Image.open(os.path.join(root, relative)).convert('RGBA')


def save(image, name, lossless=False):
    image.save(os.path.join(OUT, name), 'WEBP', quality=WEBP_QUALITY, lossless=lossless, method=6)


def pixels(image):
    return np.asarray(image).astype(np.float32)


def picture(values):
    return Image.fromarray(np.clip(values + 0.5, 0, 255).astype(np.uint8), 'RGBA')


def tint(image, colour, strength):
    """Multiplies the picture's colour towards `colour`, its shading kept."""
    values = pixels(image)
    multiplied = values[..., :3] * np.array(colour, np.float32) / 255.0
    values[..., :3] = values[..., :3] * (1.0 - strength) + multiplied * strength
    return picture(values)


def dim(image, darken, keep_colour):
    """A disabled look of its own: greyer and darker, not faded (the pages never dim with opacity)."""
    values = pixels(image)
    grey = values[..., :3].mean(axis=2, keepdims=True)
    values[..., :3] = (values[..., :3] * keep_colour + grey * (1.0 - keep_colour)) * darken
    return picture(values)


def colour_mask(image, colour):
    """A white mask drawn in one colour, its alpha kept."""
    values = pixels(image)
    values[..., :3] = np.array(colour, np.float32)
    return picture(values)


def ornament_only(image):
    """Keeps the lit lines of a HUD piece and drops its black fill, so it can lie over a box's edge."""
    values = pixels(image)
    lit = values[..., :3].max(axis=2) > 24
    values[..., 3] = np.where(lit, values[..., 3], 0)
    return picture(values)


def thicken_fill(image):
    """Raises the black fill of a HUD piece to PLATE_FILL_ALPHA, its lines as they are."""
    values = pixels(image)
    fill = (values[..., :3].max(axis=2) <= 24) & (values[..., 3] > 100)
    values[..., 3] = np.where(fill, np.maximum(values[..., 3], PLATE_FILL_ALPHA), values[..., 3])
    return picture(values)


def lift_clip(board):
    """Paints the board's wooden band over where the clip lies, from the band beside it, tile by tile."""
    values = np.asarray(board).copy()
    left, right = CLIP_SPAN
    tile = values[:CLIP_BOTTOM, BAND_TILE[0]:BAND_TILE[1]]
    width = BAND_TILE[1] - BAND_TILE[0]
    for x in range(left, right, width):
        end = min(x + width, right)
        values[:CLIP_BOTTOM, x:end] = tile[:, :end - x]
    return Image.fromarray(values, 'RGBA')


def bake(root):
    os.makedirs(OUT, exist_ok=True)

    # Paper: the menus' page, its ragged edge drawn into it.
    save(load(root, 'Common/Backgrounds/T_UI_MenuRight.png').resize((512, 512), Image.LANCZOS), 'paper.webp')

    # A merchant's board: the player menu's wooden board with its paper, the brass clip lifted off so the board can
    # stretch under it, and the clip on its own to lie over the board's top at its own size.
    board = load(root, 'Common/Backgrounds/T_UI_PlayerMenu_Background.png')
    save(lift_clip(board).resize((640, 640), Image.LANCZOS), 'board.webp')
    save(load(root, 'Common/Backgrounds/T_UI_Clip.png').resize((512, 64), Image.LANCZOS), 'clip.webp')

    # Tabs: one lowered and one raised tab cut from the game's strips of five, so a row holds as many as a page needs.
    # The raised one keeps the paper it opens into.
    save(load(root, 'Common/Tabs/T_Tab_1.png').crop(TAB_DOWN), 'tab.webp')
    save(load(root, 'Common/Tabs/T_Tab_3.png').crop(TAB_UP), 'tab-on.webp')

    # Buttons: the paper button, a gold one for the main action, a grey one for a disabled button.
    button = load(root, 'Common/Buttons/T_UI_ButtonBcg1.png').resize((256, 128), Image.LANCZOS)
    save(button, 'button.webp')
    save(tint(button, GOLD, 0.85), 'button-gold.webp')
    save(dim(button, 0.86, 0.35), 'button-off.webp')

    # Chips: the inventory's filters, light at rest, the plain one under the pointer, the dark one picked.
    for name, source in (('chip', 'T_Filters_Light'), ('chip-hover', 'T_Filters'), ('chip-on', 'T_Filters_Dark')):
        save(load(root, f'Common/Buttons/{source}.png').resize((256, 64), Image.LANCZOS), f'{name}.webp')

    # A list's row picked, a little warmer and darker than the game's near-white, so a tall card is not a white block.
    entry = load(root, 'Common/Backgrounds/T_UI_EntrySelection.png').resize((512, 64), Image.LANCZOS)
    save(tint(entry, ENTRY_TINT, 0.55), 'entry.webp')

    # The ornament under a title, a white mask drawn in ink.
    save(colour_mask(load(root, 'Common/T_InventorySeparator.png'), INK), 'separator.webp', lossless=True)

    # The dark plate over the game: the HUD box's left and right halves, its crown and foot from the middle piece.
    left = load(root, 'Modern/HUD/T_UI_Box_Left.png')
    right = load(root, 'Modern/HUD/T_UI_Box_Right.png')
    plate = Image.new('RGBA', (64, 128))
    plate.paste(left.crop((0, 0, 32, 128)), (0, 0))
    plate.paste(right.crop((32, 0, 64, 128)), (32, 0))
    save(thicken_fill(plate), 'plate.webp', lossless=True)
    middle = ornament_only(load(root, 'Modern/HUD/T_UI_Box_Middle.png'))
    save(middle.crop((16, 0, 48, 10)), 'plate-crown.webp', lossless=True)
    save(middle.crop((16, 116, 48, 128)), 'plate-foot.webp', lossless=True)

    # A notification's tab: the boss bar's end with its diamond.
    tab = thicken_fill(load(root, 'Modern/HUD/T_UI_BossBcg_Side.png').crop((0, 0, 40, 64)))
    save(tab, 'notice-tab.webp', lossless=True)

    # The quill beside a field being written in, drawn in ink.
    feather = load(root, 'Common/T_UI_EditableText_FeatherIndicator.png').resize((32, 32), Image.LANCZOS)
    save(colour_mask(feather, INK), 'feather.webp', lossless=True)

    # The arrows either side of a button under the pointer, as the game's tabs mark the one picked.
    arrows = load(root, 'Common/T_Tab_arrow_on.png')
    half = arrows.width // 2
    for name, side in (('arrow.webp', (0, 0, half, arrows.height)), ('arrow-right.webp', (half, 0, arrows.width, arrows.height))):
        piece = arrows.crop(side)
        save(piece.crop(piece.getchannel('A').point(lambda alpha: 255 if alpha > 8 else 0).getbbox()), name, lossless=True)

    # The open book the notebook is written in, and its painted capitals.
    os.makedirs(BOOK_OUT, exist_ok=True)
    book = load(root, 'Modern/ModalLayer/book/T_UI_Book.png')
    book.resize((1536, 768), Image.LANCZOS).save(os.path.join(BOOK_OUT, 'book.webp'), 'WEBP', quality=WEBP_QUALITY, method=6)
    for letter in INITIALS:
        capital = load(root, f'Icons/Dynamic_Icons/menus/book/fancy_font/T_book_{letter}.png')
        capital = capital.crop(capital.getchannel('A').point(lambda alpha: 255 if alpha > 8 else 0).getbbox())
        width = round(capital.width * INITIAL_HEIGHT / capital.height)
        capital.resize((width, INITIAL_HEIGHT), Image.LANCZOS).save(
            os.path.join(BOOK_OUT, f'initial-{letter}.webp'), 'WEBP', quality=WEBP_QUALITY, method=6)

    bake_pictures(root)
    bake_architect(root)

    os.makedirs(JOBS_OUT, exist_ok=True)
    for name in JOBS_PIECES:
        shutil.copyfile(os.path.join(OUT, name), os.path.join(JOBS_OUT, name))


def picture_files():
    menus = 'Icons/Dynamic_Icons/menus'
    files = {name: f'{menus}/book/T_{file}.png' for name, file in ILLUSTRATIONS.items()}
    files.update({f'birthsign-{sign}': f'{menus}/birthsign/T_birthsign_the_{sign}.png' for sign in BIRTHSIGNS})
    files.update({f'emblem-{school}': f'{menus}/class/attributes/T_load_image_{school}_small.png' for school in SCHOOLS})
    return files


def spell_files(root):
    files = {}
    menus = 'Icons/Dynamic_Icons/menus/Icons/magic'
    for school, ending in SPELL_ENDINGS.items():
        folder = os.path.join(root, menus, f'{school}_icons')
        for file in sorted(os.listdir(folder)):
            stem = file[2:-4]
            if not stem.endswith(f'_{ending}'):
                continue
            plain = stem[:-len(ending) - 1]
            name = next((ours for ours, theirs in SPELL_NAMES.items() if theirs == plain), plain.replace('_', '-'))
            if name in SKIPPED_SPELLS:
                continue
            files[f'spell-{name}'] = f'{menus}/{school}_icons/{file}'
    return files


def bake_pictures(root):
    os.makedirs(PICTURES_OUT, exist_ok=True)
    files = picture_files() | spell_files(root)
    for name in sorted(files):
        small = load(root, files[name]).copy()
        longest = ICON_LONGEST if name.startswith(('spell-', 'emblem-')) else PICTURE_LONGEST
        small.thumbnail((longest, longest), Image.LANCZOS)
        small.save(os.path.join(PICTURES_OUT, f'{name}.webp'), 'WEBP', quality=PICTURE_QUALITY, method=6)

# The architect's icons, by what they stand for, from the game's own menus: drawn at 24 px, kept at twice that.
ARCHITECT_OUT = os.path.join(os.path.dirname(__file__), '..', 'architect', 'art')
ARCHITECT_ICON = 48
ARCHITECT_ICONS = {
    'architect': 'Icons/Icon_Category/T_Category_LocalMap.png',
    'pieces': 'Icons/Icon_Category/T_Category_All_items.png',
    'on-plot': 'Icons/Icon_Stats/T_Property_1_sorting.png',
    'builders': 'Icons/Icon_Category/T_Category_OnSelf.png',
    'home': 'Icons/Dynamic_Icons/menus/map/World/T_world_map_icon_settlement.png',
    'look': 'Icons/Icon_Category/T_Category_All.png',
    'plots': 'Icons/Icon_Category/T_Category_WorldMap.png',
    'leave': 'Icons/Icon_Dialog/T_dialog_button_goodbye.png',
    'undo': 'Icons/Icon_Dialog/T_dialog_button_barter.png',
    'tools': 'Icons/Icon_Category/T_Category_Misc.png',
    'size': 'Icons/Icon_Stats/T_Property_1_Range.png',
    'height': 'Icons/Icon_Character/T_CharacterIcon_levelUp.png',
    }
# A key of the keyboard as the game's prompts draw one: its left end, middle and right end side by side, 16 px each.
KEY_PIECES = ('Left', 'Middle', 'Right')
# The mouse with one button lit, for the keys the mouse gives.
MOUSE_ICONS = {'mouse': 'T_Icon_Mouse', 'mouse-left': 'T_Icon_Mouse_LeftClick', 'mouse-right': 'T_Icon_Mouse_RightClick',
               'mouse-middle': 'T_Icon_Mouse_MiddleClick'}
MOUSE_SIZE = 64
# The quest journal's flowers either side of a title and its separator under one, in the ink the titles are.
ORNAMENT_INK = (74, 57, 37)


def trimmed(image):
    return image.crop(image.getchannel('A').point(lambda alpha: 255 if alpha > 8 else 0).getbbox())


def bake_architect(root):
    os.makedirs(ARCHITECT_OUT, exist_ok=True)
    for name, relative in ARCHITECT_ICONS.items():
        icon = trimmed(load(root, relative))
        icon.thumbnail((ARCHITECT_ICON, ARCHITECT_ICON), Image.LANCZOS)
        icon.save(os.path.join(ARCHITECT_OUT, f'{name}.webp'), 'WEBP', quality=WEBP_QUALITY, method=6)

    ends = [load(root, f'Icons/Icons_Inputs/PC/T_Input_Backgound_{side}.png') for side in KEY_PIECES]
    key = Image.new('RGBA', (sum(end.width for end in ends), ends[0].height))
    for index, end in enumerate(ends):
        key.paste(end, (index * end.width, 0))
    save(key, 'key.webp', lossless=True)
    for name, source in MOUSE_ICONS.items():
        mouse = trimmed(load(root, f'Icons/Icons_Inputs/PC/{source}.png'))
        mouse.thumbnail((MOUSE_SIZE, MOUSE_SIZE), Image.LANCZOS)
        save(mouse, f'{name}.webp')

    quest = 'Modern/GameMenuLayer/Quest/QuestHistory'
    for side in ('Left', 'Right'):
        flower = trimmed(load(root, f'{quest}/T_QuestHistory_FlowerDecoration_{side}.png'))
        save(colour_mask(flower, ORNAMENT_INK), f'flower-{side.lower()}.webp', lossless=True)
    save(colour_mask(trimmed(load(root, f'{quest}/T_QuestHistory_DecoratedSeparator.png')), ORNAMENT_INK), 'separator-decorated.webp', lossless=True)


if __name__ == '__main__':
    if len(sys.argv) != 2:
        sys.exit('usage: python -I scripts/bake-game-art.py "<export>/Art/UI"')
    bake(sys.argv[1])
