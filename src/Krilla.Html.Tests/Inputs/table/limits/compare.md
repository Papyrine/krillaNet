# table/limits

# A minimum and maximum width on a table

- **`#min` to `#maxpercent`** are tables with no width. `max-width` cannot make one narrower than its
  columns' longest words.
- **`#width` to `#both`** have a width as well. The minimum wins over the maximum.
- **`#border` and `#content`** are the two values of `box-sizing`, a browser's own sheet choosing
  `border-box` for a table.
- **`#margins` and `#minmargins`** are centred at the limited width.
- **`#float` to `#innerwidth`** are floated, or in a float sized by them.
- **`#fixed`** is the fixed layout, **`#caption`** has a word wider than the limit, and **`#wide`** and
  **`#over`** are limited from a percentage and to more than there is room for.

**Boxes**: 106 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

