# image/svg_sizes

# The size of an SVG that does not say

- **`#boxauto` to `#zeroauto`** are drawings at their own size. With a `viewBox` alone one is as wide as
  there is room for. With one side given as well, the other follows. With no `viewBox` a missing side
  is 300 or 150. A percentage counts as missing.
- **`#nonew` to `#widthnoneh`** have one side set by the stylesheet. There is no ratio to give the other
  without a `viewBox`, or with `preserveAspectRatio="none"` and no size.
- **`#barewide` to `#outsidetall`** have both set. What lies outside the `viewBox` shows where the
  drawing does not fill the box.
- **`#nonefitnone` to `#coverpos`** have an `object-fit`.
- **`#bautowide` to `#bsizednone`** are backgrounds.
- **`#iplain` to `#iplainpercent`** are written into the document, where the ratio of the `viewBox`
  counts even with `none`.
- **`#markboxout` to `#marksizedin`** are list markers. One with no size is fitted into half the font's
  ascent, 7px here and 14.5px at twice the size.

A `viewBox` with no extent is left out: a browser draws nothing for one, and this engine draws it
unscaled.

**Boxes**: 200 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |
| **Page 2** | **Page 2. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0002.png" width="480"> | <img src="result%23page_0002.verified.png" width="480"> |

