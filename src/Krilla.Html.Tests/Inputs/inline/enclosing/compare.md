# inline/enclosing

# An inline element with no text of its own

An inline element round an image or an inline-block had no rectangle in the box dump, and its
background was not painted behind what it held.

- **`#em` to `#emwrap`** are round an inline-block, an image or a `<br>`. The element is as tall as its
  own font and as wide as the margin box of what it holds.
- **`#blockin` and `#blockonly`** have a block inside, and reach round it.
- **`#image` to `#hiddenimage`** have a background, a rounded one, a gradient or an underline. It is
  painted behind the image, hidden or not.
- **`#brback`** has a background round a `<br>` alone, which has no width.
- **`#stray`** has a stray table cell, and **`#longspan`** wraps.

The pixels that differ are the rounded corners, by up to 9 levels, and the gradient, by one.

**Boxes**: 110 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0004 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

