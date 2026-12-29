# float/beside_margins

# Margins beside a float

What `float/beside` leaves out, all identical to the browser's pixels.

- **`#mrfit` to `#mlover`** have a margin on one side that fits, or does not.
- **`#autoright` to `#autopast`** have an `auto` margin on the other, which takes what is left.
- **`#negative` to `#negativefit`** have a negative margin, which counts as nothing here.
- **`#hr` to `#hrauto`** are rules. One with `overflow: visible` lies under the float.
- **`#inside` to `#insidehidden`** have the float in the same block as the box, and **`#wrappedpad`
  to `#wrappedsecond`** have it outside. The box's top margin leaves through its parent's only while
  the box fits where that margin puts it.
- **`#previous` and `#previousfits`** follow a paragraph's bottom margin.
- **`#emptyafter` to `#empty`** have no height, which does not excuse them.
- **`#imagemargin` to `#tablefull`** are images and tables with percentages and limits.
- **`#three` to `#heighttaller`** are beside several floats, where the height decides as well.

**Boxes**: 182 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |
| **Page 2** | **Page 2. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0002.png" width="480"> | <img src="result%23page_0002.verified.png" width="480"> |

