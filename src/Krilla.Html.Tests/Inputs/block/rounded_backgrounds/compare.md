# block/rounded_backgrounds

# A background under a rounded border

A background filled out to the edge of its box shows through where a rounded border covers half a pixel. A
browser keeps it from there.

- **`#r4` to `#r8`** have a border that hides the background all the way round, in five widths. It is filled only
  as far as the middle of that border. So are **`#btn`** to **`#sh`**, **`#small`**, **`#big`**, **`#one`** and
  **`#wid`**, and a gradient or an image (**`#grad`**, **`#img`**, **`#imgc`**).
- **`#trans`** has a border that does not hide it, and **`#side`** a border on one side only. The background goes
  to the edge, and the two are drawn together inside one rounded clip.
- **`#nor`** has no radius, and nothing changes.
- **`#clipp` and `#clipc`** say where the background ends themselves.
- **`#inl`** is an inline element, and its background does go to the outer edge.
- **`#two` and `#bev`** have edges of two colours.

**Residual**: 1,907 pixels. 1,512 are the gradient, by no more than two levels. 135, 139 and 62 are where two
edges of different colours or widths meet in `#two`, `#bev` and `#side`, by up to 19, and the rest are one level.

**Boxes**: 59 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0022 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

