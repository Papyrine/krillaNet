# block/dashed_borders

# Dashed borders from 1px to 5px

- **`#d1w` to `#d5s`** are one box for each width, at three sizes: `w` is wide, `n` is 37px and `s` is
  4px. A dash is twice the width with a gap of the width, except under 3px, where it is three widths
  with a gap of two. The gap is then adjusted until a whole number of dashes fits.
- **`#one` and `#short`** have a border on one side.
- **`#span`** is a dashed border on an inline element, which was drawn solid.
- **`#nostyle` and `#init`** ask for a border and give it no style, which is no border. `initial` was
  taken for a style.
- **`#hr` to `#hrd`** are rules with a border of the author's. An `<hr>` is grey in a browser, by a rule
  of the user-agent sheet, so `border: 1px solid` on one is grey and not black. One inside coloured text
  is grey as well.

**Residual**: 46 pixels, none by more than one level. Chromium fills each dash as a rectangle and this
engine strokes one dashed line. The lengths in the two PDFs are the same.

**Boxes**: 53 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0001 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

