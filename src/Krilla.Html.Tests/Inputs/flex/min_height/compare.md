# flex/min_height

# min-height and max-height on a flex container

Items were aligned in the height the content came to, and the limits were applied to the container
afterwards. So `min-height: 60px` with `align-items: center`, which is how a banner is centred, left
the item at the top.

- **`#centre` to `#baseline`** are the four alignments, and **`#small` to `#loose`** the ways the
  limit can be given or come to nothing.
- **`#column` to `#columnreverse`** are the main axis of a column. An item can grow into the room, and
  a reversed one starts from its end.
- **`#wrap` to `#wrapone`** are lines, which share the room out before anything is stretched.
- **`#max` to `#maxwrap`** are the other limit. A row's items are aligned in it and a column's are
  shrunk or wrapped to it.
- **`#both`** has a minimum above its maximum, and the minimum wins.
- **`#inline` to `#absolute`** are the same container placed in other ways.
- **`#child` to `#childgrow`** have a percentage inside. A `min-height` is not a height for one to be
  of, and nor is what an item grows to. An item stretched across a row is.
- **`#margins`, `#text` and `#static`** are an auto margin, bare text and an absolute child.

Geometry is exact. `#maxstretch` differs in pixels: Chromium lays its stretched item out 30px tall and
prints it 50px tall, so its printer disagrees with its own layout.

**Boxes**: 158 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0007 · SSIM 0.9992** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

