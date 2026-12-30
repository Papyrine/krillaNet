# The baseline of a table

An inline-table is on the line by its first row.

- **`#pad` to `#lowest`** have no cell aligned by its text. The row's baseline is then the bottom of the
  lowest content.
- **`#span` to `#onebase`** have a cell across rows, which counts only where it is aligned by its text.
- **`#head` to `#emptytbody`** have their groups in another order, or a first one with nothing in it.
- **`#captiononly`** has no row, and is on the line by its bottom margin.
- **`#ibtable` to `#ibinline`** put a table in an inline-block, whose baseline is its last line of text.
  A table has none to give, so with nothing else it is on the line by its bottom margin.
- **`#flex` and `#flexitem`** are aligned by it in a flex container.
- **`#tbm` to `#fbm`** have margins and too little room.
