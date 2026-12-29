# block/overflow_positioned

# What `overflow` clips when the content paints apart

A positioned box, and one with a transform, is painted after the rest of the page rather than inside
the box holding it, and a float in a phase of its own. The clip around it has to go with it, and did
not: every green box here hung out of its frame.

- **Rows 1 to 6** are clipped to the 100x30 box: a relative child, a float, a float one level down, a
  relative float, a relative inline-block, and a transformed child.
- **Row 7** is an absolute box whose containing block is the clipping box, so it is clipped.
- **Row 8** is the exception. The clipping box is static and the containing block is outside it, so
  the clip is not on the way from one to the other and the box shows whole.
- **Row 9** has one of each: clipped by the 80px box that contains it, and not by the static one
  between them.
- **Row 10** is clipped by two boxes, and **row 11** at the padding edge.
- **`body`** has `overflow: hidden` and a height the rows overflow. Nothing is lost: with none on the
  root element that value belongs to the page, and the body box clips nothing.

**Boxes**: 39 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

