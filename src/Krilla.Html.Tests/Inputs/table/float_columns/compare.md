# table/float_columns

# A float in a cell counts towards its column

A cell holding only a float got a column of no width, and the float hung out of the table. Floats
were left out of a box's intrinsic widths altogether.

- **`#one` to `#margins`** are floats alone. Side by side they add up, on whichever side each is, and
  their margins count.
- **`#text` to `#words`** add text, which goes beside them. **`#break` and `#breaklong`** show that
  only its first line does.
- **`#blockwide` to `#blockbetween`** have a block in the cell. It overlaps a float rather than going
  beside it, so the two do not add up, and a float after it starts again.
- **`#context` to `#contextright`** have an `overflow` box, which does go beside a float. A margin on
  that side is the room the float is in and is not counted twice.
- **`#clear` to `#clearblock`** start a side again.
- **`#auto`, `#autos`, `#narrow` and `#narrowwords`** are the least width. Each float can go on a row
  of its own, so it is the widest of them.
- **`#float` to `#menu`** are the other boxes sized by their content, and the last of them is how a
  navigation bar is built.
- **`#empties` and `#spaced`** have white space between floats, which is nothing.

**Boxes**: 261 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

