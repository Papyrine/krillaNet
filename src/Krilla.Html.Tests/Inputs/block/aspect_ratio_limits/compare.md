# block/aspect_ratio_limits

# The limits on a width taken from an aspect-ratio

`block/aspect_ratio_width` has the ordinary cases. These are the limits, and the boxes placed by rules
of their own.

- **`#minpercent` and `#maxpercentwidth`** are percentages of the container.
- **`#words` to `#wordsinline`** are the least width, which is the longest word. `min-width: auto` is
  the same as none, and a `max-width` beats it.
- **`#max` to `#maxfloat`** are a `max-height` or a `min-height` with no height. A block stops at the
  width the limit gives. A float is as wide as its content, held to the same.
- **`#cell`** is a cell, which ignores the property.
- **`#padded` to `#paddedauto`** are the height out of a width, under each `box-sizing`.
- **`#minwide` to `#maxdeclared`** are more of those limits, with padding, with `margin: auto`, with a
  word wider than the limit allows, and in percentages.
- **`#floatpadded` and `#floatpercent`** are padded floats.
- **`#absolutepercent` to `#absolutecentre`** are absolute boxes. With an offset on all four sides the
  width is taken from the sides and the height from the ratio.
- **`#inlinepercent` to `#shrinkpadded`** are inline-blocks, and floats round such a box.

**Boxes**: 133 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

