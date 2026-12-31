# float/clear_break_inline

# `clear` on a `<br>` in an inline element

A `<br>` that an inline element ENDS with clears nothing in Chromium, and one with something after it in the element does.
No specification says so.

- **`#inside`** is in the middle of the element, and clears.
- **`#end` to `#end-last`** are at the end: with white space after it, in two elements, with padding, with text in the outer
  one, and with nothing before it. None clears. Neither do **`#end-link`**, **`#end-relative`** and **`#end-hidden`**, whose
  `display: none` counts as nothing.
- **`#end-again`** has a second one after the element, which does.
- **`#empty` to `#pre-line`** have something after it that is enough: an empty element, a float, an absolute box, a
  `::after`, a `<wbr>`, a preserved space and a preserved line break.
- **`#blocks`** ends a block that is in the element, and clears.
- **`#element`**, **`#element-end`**, **`#span`**: `clear` on the inline element itself does nothing.
- **`#spaces`** has only white space either side of it.
- **`#p-empty` to `#p-absolute-last`** have an empty element or an absolute box after it in the block, which are below the
  float with it. **`#li`** has a marker on the line.

**Residual**: none.

**Boxes**: 130 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

