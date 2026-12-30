# float/trailing

# Out-of-flow boxes after the last child

A float or an absolute box written after two or more siblings, with nothing in flow behind it, was
never placed. It came out at the corner of the page with no size. The loop that places them was
handed the number of floats where it wanted the number of children, and the two agree only when
there is about one of each.

- **Rows 1 to 3** put a float after one, two and three blocks. Only the first was right.
- **Row 4** ends on one to each side.
- **Rows 5 and 6** end on an absolute box, alone and behind a float.
- **Row 7** has one part way down as well as one at the end.
- **Row 8** nests the arrangement in a box with a margin.
- **Row 9** has a block after the floats, which was always right.
- **Row 10** clears.
- **The last four boxes** are the same thing at the end of the document.

**Boxes**: 59 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

