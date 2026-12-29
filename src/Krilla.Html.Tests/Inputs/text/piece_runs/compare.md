# text/piece_runs

# One piece of text drawn in several runs

A character that the element's font has no glyph for is drawn in another one, and in a justified line each
word is placed by itself. A browser still takes all of it as one piece of text, and three things go by that:

- **Its width** is rounded up to 1/64 of a pixel once. **`#one`** to **`#spaced`** have the character in the
  middle, at both ends, twice and between spaces, on the left, on the right (`r`), in a float (`f`) and at
  13px (`s`).
- **Its decorations** are one rule. In **`#u`** to **`#strike`** a strike does not step where the font changes,
  and in **`#ju`** to **`#jo`** dashes and dots do not start again at each word of a justified line.
- **Its box** is as tall as the element's own font, whatever the character is drawn in. **`#bg`**, **`#round`**
  and **`#out`** show it.

**`#n`**, **`#nt`** and **`#nb`** have a `line-height` of `normal`, where the other font does count towards the
height of the line. It does not where the `line-height` is given, which the rows above have.

Three pixels differ, by 3 levels, where the edge of `#wrap` cuts a letter off.

**Boxes**: 160 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

