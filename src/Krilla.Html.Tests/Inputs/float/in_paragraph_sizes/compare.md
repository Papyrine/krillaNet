# float/in_paragraph_sizes

# Boxes with a float in their text

- **`#m0` to `#m9`** are sized by their content. A float counts on the line it was written on, and a `<br>` ends
  that line. In `#m9` the second float clears the first, so the widths of the two are not added up.
- **`#c1` and `#c2`** are cells, the second as narrow as it can be.
- **`#d1` to `#d8`** and **`#bi`** have blocks after the text. A float hanging out of the text is beside those,
  and a box with `overflow` contains it.
- **`#r1`** and **`#r2`** have the float in an element with a position and one with `opacity`. It moves and fades
  with the element.
- **`#fl`**, **`#ibin`**, **`#ibf`** and **`#jn`** are in a flex item and next to an inline-block.
- **`#two2`, `#sec`, `#neg3`, `#blk2` and `#lh`** have more lines, a second paragraph, a negative margin at the top,
  a float before the text, and a tall line.
- **`#ff`** has a float in a float.
- **`#brf`** has one on either side of a `<br>`.
- **`#osp` and `#osp3`** have a space after it in the element it starts.

The one letter that differs, in `#r2`, is a third of a pixel to the left, for the reason `text/justify_preserved`
gives.

**Boxes**: 321 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0001 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

