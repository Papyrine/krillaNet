# image/limits_sized

# Limits on an image, combined

`image/limits` takes the limits one or two at a time. These are the combinations left over.

- **`#bothmax` to `#three`** are two on one side, two on opposite sides, and three with a height.
- **`#sized` to `#sizedwidth`** are `border-box`, with the picture's own ratio and with one given.
- **`#percentmax` and `#percentwidth`** mix a percentage of the width with a limit on the height.
- **`#heightmax`** has a height and a `max-width`, and is distorted.
- **`#autoratio`** is `aspect-ratio: auto 1/1`, which is only for a picture with no ratio of its own.
- **`#line`** has an image limited both ways between words.

**Boxes**: 27 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

