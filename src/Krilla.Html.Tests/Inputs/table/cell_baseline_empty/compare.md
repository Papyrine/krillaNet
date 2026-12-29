# table/cell_baseline_empty

# The baseline of a cell with no line

CSS puts the baseline of a cell with no line box at the bottom of its CONTENT. It was put at the
bottom of the cell's border box, so padding under the content, or a height declared on the cell,
pushed the rest of the row down.

Every cell has more padding below than above, and every row but `#empty` and `#percentnone` has text
in it as well.

- **`#short` and `#deep`** have content shorter and taller than the text, and a cell with nothing.
- **`#tall` and `#declared`** are in a table with a height, and have a height on the cell itself.
- **`#empty`** has no text at all, and **`#middle`** a cell that is not baseline aligned.
- **`#percent` to `#percentdeclared`** have a percentage height, so the content is laid out a second
  time and the baseline with it.
- **`#rows` and `#spanned`** have two rows, and a cell across both.

Every box is where Chromium's layout puts it. The pixels differ because Chromium's PRINTER does not
apply `vertical-align: baseline`, and draws those cells against the top of the row it made for them:
the same difference `table/cell_baseline` records.

**Boxes**: 119 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0064 · SSIM 0.9872** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

