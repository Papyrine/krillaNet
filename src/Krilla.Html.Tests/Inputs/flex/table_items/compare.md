# flex/table_items

# A table as a flex item

It takes the width and the height the container gives it. It kept its own, whatever `flex` said.

- **`#plain` to `#maxw`** are in a row: they grow, shrink, and have a width, margins and limits.
- **`#col` to `#colh`** are in a column, stretched across it or not.
- **`#absboth` to `#absstatic`** are absolute tables, which are not stretched between two offsets.
- **`#iflex`** is in an inline-flex.

In `#shrink`, `#noshrink` and `#two` one letter each differs. PDFium cuts the widths in the PDF written here
down to whole numbers, which leaves some letters a hundredth of a pixel to the left, and it draws those a
third of a pixel over. `text/kerning` has the whole of it.

**Boxes**: 240 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0002 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

