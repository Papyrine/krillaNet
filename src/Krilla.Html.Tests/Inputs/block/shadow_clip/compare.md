# block/shadow_clip

# An outer shadow is never under its own box

An outer `box-shadow` was drawn as a whole rectangle and the box painted over it. Under a box with no
background, or a translucent one, the shadow showed through. CSS clips it to outside the border box.

- **`#clear`, `#translucent` and `#opaque`** are the three kinds of background. Only the last one
  looks the same either way.
- **`#border` to `#dashed`** are the other places it showed: inside a border, through a translucent
  one, and through the gaps of a dashed one.
- **`#radius`, `#radiusfill`, `#radiushalf` and `#ellipse`** cut the shadow to a curve.
- **`#far`, `#back`, `#two` and `#layers`** are the offset, which may take the shadow clear of the
  box, and more than one shadow.
- **`#text`, `#table`, `#cell`, `#float` and `#moved`** are other boxes that cast one.
- **`#clipped`** is the odd one. Under an opaque background colour Chromium cuts the shadow one pixel
  inside the border box, to hide the seam. It does so even where `background-clip` keeps that colour
  away from the edge, and the pixel shows.
- **`#fraction`, `#fractionfill` and `#half`** put the box or the offset between two pixels. The box
  is snapped before the shadow is moved.

Geometry is exact. What is left of the pixels is antialiasing along the curves and the rotated edge,
at most 16 of 255, and one unit of alpha rounding under the translucent boxes.

**Boxes**: 65 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0072 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

