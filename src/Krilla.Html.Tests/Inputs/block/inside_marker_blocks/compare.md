# block/inside_marker_blocks

# An inside marker before a block

An `inside` marker is the first thing on the first line of its item. Where the item starts with a block
there is no such line, so the marker gets one of its own, above. It was drawn beside the block.

- **`#p` to `#flex`** start with a block of one kind or another, with margins, floats and nested lists.
- **`#text` to `#textcentre`** have text first and share its line.
- **`#shrink` to `#shrinktext`** are lists sized by their content.
- **`#justify` to `#justifyspacedec`** stretch the gap after a number but not after a bullet, whose
  gap is not a space.
- **`#aloneright` to `#brdec`** leave the marker alone on its line. The space after a number is dropped
  there like any other at the end of a line.
- **`#emptyright` to `#emptybdec`** have nothing in them.

The pixels that differ are the edges of bullets, by up to 4 levels. In `#justifytwo` and `#justifytwodec`
the words are 1/64 of a pixel out.

**Boxes**: 240 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0008 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |
| **Page 2** | **Page 2. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0002.png" width="480"> | <img src="result%23page_0002.verified.png" width="480"> |

