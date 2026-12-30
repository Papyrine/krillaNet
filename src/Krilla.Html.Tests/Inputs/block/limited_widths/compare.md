# block/limited_widths

# A minimum or maximum beside a declared width

`min-width` and `max-width` were ignored beside a `width` when a parent was sized by its content, so
the parent was as wide as the declaration.

- **`#plain` to `#padded`** are blocks in a float. A percentage limit counts for nothing while the
  parent is being sized, and applies afterwards.
- **`#image` to `#flexitem`** are the other boxes that can have one.
- **`#cellmax` to `#cellnarrow`, `#cellmaxword` and `#cellminwide`** are table cells. A cell is no
  narrower than its longest word.
- **`#incell` and `#incellmin`** are inside a cell, **`#absolute`** and **`#table`** in and on others.
- **`#percentwidth` and `#percentmin`** have a percentage for the width itself.
- **`#fixedcell` and `#fixedmax`** are the fixed layout, where a cell's `max-width` counts and its
  `min-width` does not.

**Boxes**: 120 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

