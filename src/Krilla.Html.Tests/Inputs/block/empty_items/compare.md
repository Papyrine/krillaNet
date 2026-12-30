# block/empty_items

# List items and blocks with nothing in them

- **`#liempty` to `#liinside`, and `#li`,** are items with nothing, white space, or an empty `<b>`.
  The marker makes them a line tall, 18px. They had no height, and the next item was drawn on top.
- **`#lifirst`** has a block after the empty element, and the marker goes on that block's line.
- **`#divspace` to `#divmark`** are blocks. White space alone is nothing at all, so the margins of all
  three collapse through.
- **`#cellspace`** is a cell with a space in it under `empty-cells: hide`.

The pixels that differ are the edges of bullets, by up to 4 levels.

**Boxes**: 49 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0002 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

