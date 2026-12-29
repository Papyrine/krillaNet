# block/border_widths

# Border widths that are not whole pixels

A browser rounds the width of a border down to a whole pixel, but to no less than one where it is more
than nothing. So `1pt`, which is 1.33px, is 1px, and `0.2px` is 1px as well. These were kept as they were
written, so a table ruled in points had blurred lines and every box in it was a fraction out.

Each letter is one width: `a` 0.5px, `b` 0.2px, `c` 1.5px, `d` 1pt, `e` 0.75pt, `f` 0.5pt, `g` 2.25pt,
`h` 1.9px, `i` 0.1em, `j` 2.99px, `k` thin, `l` 1.5pt and `m` 0.04px. After it:

- nothing is a border on a block, and **`s`** one on a span;
- **`x`** is a collapsed table, where a rule is rounded before it is halved;
- **`o`** is an outline, whose offset is cut to a whole pixel too, towards zero.

**`#spacing`** and **`#pad`** are the control: `border-spacing` and padding are not rounded. **`#radius`**
is a rounded border, **`#neg`** an outline inside the box, and **`#decor`** the thickness of an
underline, which is rounded to the nearest instead.

A `calc()` in the `border` shorthand is not here. AngleSharp drops the declaration.

**Boxes**: 229 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

