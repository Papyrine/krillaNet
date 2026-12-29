# inline/empty_elements

# An empty inline element

A browser reports a rectangle with no width for one, as tall as its font, where it would have been.
The box dump reported nothing.

- **`#empty` to `#emptyinline`** are beside text, before it, after it, and with no line at all, where
  the rectangle has no height either.
- **`#emptybr` and `#emptybrafter`** follow a `<br>`. Nothing after one makes no line.
- **`#emptyline`, `#emptysup`, `#taller` and `#tallend`** make a line taller that is there without
  them, and in **`#tallalone`** make none.
- **`#emptypad` to `#emptymargin`** have a surround. Only a horizontal one makes a line.
- **`#wrapafter` to `#dash`** are where a line breaks.
- **`#right` to `#centrebr`** are aligned.
- **`#margins` to `#marginlast`** are between blocks, whose margins collapse as though it were not
  there.
- **`#padempty` to `#divtable`** are in other containers.

**Boxes**: 180 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

