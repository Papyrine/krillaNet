# table/floats

# Floats in a table

A float that is a child of a table, a row group or a row goes into a cell, one of its own or the same one
as the words beside it, and it counts in the width of that cell. A cell, a row or a caption with `float` is a
block that does the same.

- **`#t1` to `#t3`**, **`#tf` and `#tg`** are floats beside words, alone, and in a table sized by its content.
- **`#t4` to `#t6`** and **`#te`** are beside cells in a table, and **`#t7` to `#ta`** in and after a row.
- **`#tb` to `#td`** are a `<td>`, a `<tr>` and a `<caption>` that float.

Where the picture differs, in `#t4` to `#t8` and `#te`, Chromium disagrees with itself. The cells are aligned by
their baselines, and that of a cell with only a float in it is at the bottom of the float. Its boxes say so,
and its printed page has everything at the top of the row. `table/cell_baseline` has the same.

**Boxes**: 109 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0037 · SSIM 0.9955** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

