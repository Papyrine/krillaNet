# image/rounded

# A picture with rounded corners

`border-radius` did nothing to a picture. It clips it now, to the content box, with the radii less whatever
border and padding there is.

- **`#plain` to `#sq`** and **`#one` to `#none`** are the radii: one, percentages, one corner, an ellipse, and
  each with an `object-fit`.
- **`#bord` to `#padb`** have a border or padding. **`#padp`** has enough padding above for no corner to be left
  there.
- **`#flt`, `#abs`, `#fxi` and `#txt`** float, are absolute, are in a flex container and are in a line.
- **`#sh`, `#shb`, `#shin`, `#ol` and `#rot`** have a shadow, an inset one, an outline or a transform.
- **`#big`** asks for more than fits, and **`#side`** has a border on one side only.
- **`#svg` and `#svgb`** are drawings in the document.
- **`#bgi` and `#clip`** are not pictures: a background image, and an `overflow` box with a picture in it, are
  clipped by the same curve.

**Residual**: 202 pixels, none by more than eight levels, all on a rounded edge.

**Boxes**: 64 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0002 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

