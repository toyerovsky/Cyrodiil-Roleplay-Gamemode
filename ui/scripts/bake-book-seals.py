"""Bakes the trade permits' wax seals for the books: the auction pages' seal (ui/rp/art/seal.webp) in each colour
RpSeal gives it with CSS filters (ui/rp/components.css), as PNGs the server registers as book pictures.

    python -I scripts/bake-book-seals.py

Run it again after changing the seal or a colour in components.css. It writes src/CyrodiilRP.Server/Permits/Seals.
"""
import math
import os

import numpy as np
from PIL import Image

HERE = os.path.dirname(__file__)
SEAL = os.path.join(HERE, '..', 'rp', 'art', 'seal.webp')
OUT = os.path.join(HERE, '..', '..', 'src', 'CyrodiilRP.Server', 'Permits', 'Seals')
SIZE = 128

# The filters of .rp-seal--freelance and .rp-seal--guild[data-city=...], in their order; a guild of no city keeps the
# seal's own red.
SEALS = {
    'freelance': [('grayscale', 1), ('brightness', 2.5), ('contrast', 0.75)],
    'none': [],
    'imperial-city': [('hue-rotate', 285), ('saturate', 0.9)],
    'anvil': [('hue-rotate', 215), ('saturate', 0.85)],
    'bravil': [('hue-rotate', 75), ('saturate', 0.55), ('brightness', 0.8)],
    'bruma': [('hue-rotate', 185), ('saturate', 0.6), ('brightness', 1.3)],
    'cheydinhal': [('grayscale', 1), ('brightness', 0.45), ('contrast', 1.2)],
    'chorrol': [('hue-rotate', 115), ('saturate', 0.8), ('brightness', 0.85)],
    'leyawiin': [('hue-rotate', 40), ('saturate', 1.2), ('brightness', 1.25)],
    'skingrad': [('saturate', 1.1), ('brightness', 0.7)],
}


def saturate_matrix(s):
    return np.array([
        [0.213 + 0.787 * s, 0.715 - 0.715 * s, 0.072 - 0.072 * s],
        [0.213 - 0.213 * s, 0.715 + 0.285 * s, 0.072 - 0.072 * s],
        [0.213 - 0.213 * s, 0.715 - 0.715 * s, 0.072 + 0.928 * s],
    ])


def hue_matrix(degrees):
    a = math.radians(degrees)
    c, s = math.cos(a), math.sin(a)
    return np.array([
        [0.213 + c * 0.787 - s * 0.213, 0.715 - c * 0.715 - s * 0.715, 0.072 - c * 0.072 + s * 0.928],
        [0.213 - c * 0.213 + s * 0.143, 0.715 + c * 0.285 + s * 0.140, 0.072 - c * 0.072 - s * 0.283],
        [0.213 - c * 0.213 - s * 0.787, 0.715 - c * 0.715 + s * 0.715, 0.072 + c * 0.928 + s * 0.072],
    ])


def apply(rgb, filters):
    """The CSS filter functions of the Filter Effects spec, on colours from 0 to 1, clamped after each as browsers do."""
    for name, amount in filters:
        if name == 'grayscale':
            rgb = rgb @ saturate_matrix(1 - amount).T
        elif name == 'saturate':
            rgb = rgb @ saturate_matrix(amount).T
        elif name == 'hue-rotate':
            rgb = rgb @ hue_matrix(amount).T
        elif name == 'brightness':
            rgb = rgb * amount
        elif name == 'contrast':
            rgb = (rgb - 0.5) * amount + 0.5
        else:
            raise ValueError(f'no filter {name}')
        rgb = np.clip(rgb, 0, 1)
    return rgb


def bake():
    os.makedirs(OUT, exist_ok=True)
    seal = Image.open(SEAL).convert('RGBA').resize((SIZE, SIZE), Image.LANCZOS)
    values = np.asarray(seal).astype(np.float64) / 255
    for name, filters in SEALS.items():
        out = values.copy()
        out[..., :3] = apply(values[..., :3], filters)
        Image.fromarray(np.round(out * 255).astype(np.uint8), 'RGBA').save(os.path.join(OUT, f'seal-{name}.png'), optimize=True)


if __name__ == '__main__':
    bake()
