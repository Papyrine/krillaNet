# List items and blocks with nothing in them

- **`#liempty` to `#liinside`, and `#li`,** are items with nothing, white space, or an empty `<b>`.
  The marker makes them a line tall, 18px. They had no height, and the next item was drawn on top.
- **`#lifirst`** has a block after the empty element, and the marker goes on that block's line.
- **`#divspace` to `#divmark`** are blocks. White space alone is nothing at all, so the margins of all
  three collapse through.
- **`#cellspace`** is a cell with a space in it under `empty-cells: hide`.

The pixels that differ are the edges of bullets, by up to 4 levels.
