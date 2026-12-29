# table/inline_table

# A table on a line

`display: inline-table` made a table that filled a row of its own.

- **`#mid` to `#right`** are on the line, wrap and are aligned with the text.
- **`#margin` to `#heighttwo`** have margins, padding and sizes of their own.
- **`#top` to `#sub`** are aligned like any other box on the line.
- **`#caption` to `#break`** have a caption, nothing in them, text with no cell, or an image.
- **`#shrink`, `#cell` and `#squeeze`** have a container sized by its content, or too narrow.

In `#glued`, `#text` and `#nested` what follows a piece of text is 1/64 of a pixel out, which in `#nested`
moves the edge of the table by a whole one.

**Boxes**: 329 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0001 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |
| **Page 2** | **Page 2. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0002.png" width="480"> | <img src="result%23page_0002.verified.png" width="480"> |

