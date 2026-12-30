"""Makes Ligatures.ttf, the one face here with ligatures in it.

    python ligatures.py

The Liberation faces have none for Latin text, so nothing set in them can show whether a ligature is
used. Each letter here is a bar 500 units wide and each ligature a frame 700 wide, so a pair that is
joined is 300 units narrower than one that is not. One pair stands for each kind that CSS turns on
and off by itself. The contextual one is not joined: its first letter becomes the frame before the
second, and the pair is 200 units wider.
"""

from pathlib import Path

from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen

LETTERS = "abcefilostx"
LIGATURES = {
    "liga": ("f", "i"),
    "clig": ("o", "e"),
    "calt": ("a", "b"),
    "dlig": ("c", "t"),
    "hlig": ("s", "l"),
}


def rectangle(pen, left, bottom, right, top, clockwise=True):
    corners = [(left, bottom), (left, top), (right, top), (right, bottom)]
    if not clockwise:
        corners.reverse()

    pen.moveTo(corners[0])
    for corner in corners[1:]:
        pen.lineTo(corner)
    pen.closePath()


def bar(height):
    pen = TTGlyphPen(None)
    rectangle(pen, 100, 0, 400, height)
    return pen.glyph()


def frame():
    pen = TTGlyphPen(None)
    rectangle(pen, 100, 0, 600, 700)
    rectangle(pen, 200, 100, 500, 600, clockwise=False)
    return pen.glyph()


names = [".notdef", "space", *LETTERS, *LIGATURES]
advances = {name: 700 if name in LIGATURES else 500 for name in names}

builder = FontBuilder(1000, isTTF=True)
builder.setupGlyphOrder(names)
builder.setupCharacterMap({32: "space", **{ord(letter): letter for letter in LETTERS}})
builder.setupGlyf(
    {
        ".notdef": frame(),
        "space": TTGlyphPen(None).glyph(),
        **{letter: bar(300 + 40 * index) for index, letter in enumerate(LETTERS)},
        **{name: frame() for name in LIGATURES},
    }
)
builder.setupHorizontalMetrics({name: (advance, 0 if name == "space" else 100) for name, advance in advances.items()})
builder.setupHorizontalHeader(ascent=800, descent=-200)
builder.setupNameTable({"familyName": "Ligatures", "styleName": "Regular"})
builder.setupOS2(sTypoAscender=800, sTypoDescender=-200, usWinAscent=800, usWinDescent=200, sxHeight=500, sCapHeight=700)
builder.setupPost()
builder.addOpenTypeFeatures(
    "\n".join(
        f"feature {tag} {{ sub {first} {second} by {tag}; }} {tag};"
        for tag, (first, second) in LIGATURES.items()
        if tag != "calt"
    )
    # An alternate stands for one letter, so the second is what it is chosen by.
    + "\nfeature calt { sub a' b by calt; } calt;"
)
builder.font["head"].created = builder.font["head"].modified = 0
builder.font.recalcTimestamp = False
builder.save(Path(__file__).with_name("Ligatures.ttf"))
