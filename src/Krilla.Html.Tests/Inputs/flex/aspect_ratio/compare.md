# flex/aspect_ratio

# aspect-ratio on a flex item

- **`#word` and `#basis`** are a row item with a height. Its width comes from it, and it is no
  narrower than its longest word.
- **`#stretch`** is stretched across a container with a height, and that height counts as its own. In
  **`#stretchmin`** the container has only a `min-height`, and it does not. Nor does it in
  **`#start`**, which is not stretched, or **`#wrap`**, where the line could have been any height.
- **`#shrink` to `#shrinkzero`** are squeezed. The width the ratio gives is a floor until a
  `min-width` is written.
- **`#max` to `#width`** are the limits and a declared width.
- **`#columnmin` to `#columnwidth`** are a column, where the ratio decides the cross size of an item
  that is not stretched.

**Boxes**: 53 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

