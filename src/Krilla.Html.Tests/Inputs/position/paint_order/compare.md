# position/paint_order

# Paint order of positioned floats and inline-blocks

CSS 2.1 Appendix E paints everything positioned after the content around it, a float and an
inline-block included. They were painted in their own phase instead, so a later sibling covered one
that had been moved over it.

- **Rows 1 and 2** move a float and an inline-block over the sibling written after it. Both are on
  top.
- **Rows 3 and 4** give the same two `z-index: -1`, which puts them back underneath, and **row 5**
  stacks two floats against document order. `z-index` on either had reached nothing.
- **Rows 6 and 7** do it with `opacity`, which takes a box out of its phase the same way.
- **Row 8** has a positioned box inside a faded float. It is part of what fades.
- **Rows 9 to 14** are ties, settled by document order whatever kinds of box meet: an absolute box
  under a later relative one, and a moved float under a later absolute one. Collecting children,
  then floats, then lines, then absolute boxes gets four of the six the wrong way round.

**Boxes**: 45 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

