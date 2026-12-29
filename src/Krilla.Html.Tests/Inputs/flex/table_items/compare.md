# flex/table_items

# A table as a flex item

It takes the width and the height the container gives it. It kept its own, whatever `flex` said.

- **`#plain` to `#maxw`** are in a row: they grow, shrink, and have a width, margins and limits.
- **`#col` to `#colh`** are in a column, stretched across it or not.
- **`#absboth` to `#absstatic`** are absolute tables, which are not stretched between two offsets.
- **`#iflex`** is in an inline-flex.

In `#shrink`, `#noshrink` and `#two` some of the text is 1/64 of a pixel out.

**Boxes**: 240 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0002 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

