# float/flow_position

# Where a float starts, and one with no height

- **`#after`** follows a box with a bottom margin and starts below that margin. It started at the
  box's bottom edge, which for a float after a paragraph is a whole margin too high.
- **`#between`** is the same with a box after it, and `#next` shows the two margins around the float
  still collapsing into the larger.
- **`#escaping`** is ahead of the first child of a box whose margin leaves through the top. That
  margin has already moved the box and is not added again.
- **`#empty`** has no height and is still placed beside the float before it. A range with no extent
  overlaps nothing, so it went to the edge as though the line were clear. **`#second`** is beside
  the same float rather than beside `#empty`, which takes up no room, and **`#unmoved`** agrees.
- **`#right`** is that on the other side, and **`#dropped`** has no room beside the float and goes
  below it, empty or not.
- **`#cancelled`** has a height and a margin that cancels it. The MARGIN box is what is placed.

**Boxes**: 27 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

