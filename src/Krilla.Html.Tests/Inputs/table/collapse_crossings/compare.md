# table/collapse_crossings

# Which rule has the crossing

Where rules cross, the edge that no other beats takes all of the crossing and the others stop at its side. What
beats what is the width, then the style, then what the border is on, and then which box is first in the document.
Both edges of one box go through.

- **`#own`, `#ownr` and `#ownd`** have four colours on every cell, which shows who has each piece. Where two cells
  are equal the one that comes first in the document has the edge between them.
- **`#ins1` to `#rdg2`** are the four carved styles. An `inset` rule is drawn as `ridge` and an `outset` one as
  `groove`, which is what CSS says of the collapsing model.
- **`#rgs`, `#rgg` and `#rgdb`** are translucent. No crossing is darker for having two rules in it.
- **`#frac` and `#fracd`** are between two pixels.
- **`#styl`, `#stylb`, `#wide` and `#tabo`** have rules of two styles or widths.
- **`#rowb`, `#cr` and `#grow`** have borders on rows, on a group and on the table.
- **`#hid`** has a `hidden` edge, **`#miss`**, **`#missr`**, **`#missc`** and **`#emp`** have fewer cells in the
  second row than in the first, and **`#attr`** is `<table border="1">`.

**Residual**: none.

**Boxes**: 271 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

