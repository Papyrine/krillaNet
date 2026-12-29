# flex/image_stretch

# An image stretched in a flex container

An image stretched to the width of a column keeps its proportions. It kept its own height instead,
190x32 where a browser has 190x95.

- **`#col` to `#colratio`** are the stretch with a height on the container, on the image, and limits,
  padding, margins and an `aspect-ratio`.
- **`#colstart` to `#colauto`** are not stretched, and `#colself` is by its own `align-self`.
- **`#colgrow` to `#colnoshrink`** grow and shrink as well.
- **`#coltext` to `#colfloat`** have a second item, and are sized by their content.
- **`#colwrap`** wraps. The line is as wide as the image and is stretched afterwards, and the height
  does not follow.
- **`#row` to `#rowbasis`** are the other direction. The width follows when the container's height is
  definite, and not from a taller neighbour or a `min-height`.
- **`#svgcol` and `#svgrow`** are drawings with a ratio and no size.

**Boxes**: 140 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |
| **Page 2** | **Page 2. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0002.png" width="480"> | <img src="result%23page_0002.verified.png" width="480"> |

