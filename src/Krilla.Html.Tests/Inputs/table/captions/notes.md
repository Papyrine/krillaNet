# More than one caption

Only the last caption of a table was laid out, and the others were dropped with their content.

- **`#two` and `#three`** stack them in document order, each on its own side, and **`#ends` to
  `#mixed`** divide them between top and bottom.
- **`#margins` and `#bmargins`** give them margins, which add up rather than collapse.
- **`#width` and `#widthbottom`** have a wide one second and first. The table is at least as wide as
  the widest of them, whichever side it is on.
- **`#late`** writes them after the rows.
- **`#frame`** has a border and padding, which go round the grid alone.
- **`#tall` and `#stretched`** have a declared height, which the captions are outside, and a flex
  container, whose height they are inside.
- **`#collapsed`** is the other border model, **`#norows`** has captions alone, and **`#divs`** makes
  them with `display: table-caption`.
