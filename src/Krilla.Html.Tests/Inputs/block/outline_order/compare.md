# block/outline_order

# Outlines over what comes after

An outline is painted after all the content around it. It was painted with its own box, so the
background of the next one covered it.

- **`#sibling` to `#two`** are over a sibling, a child and text, and one over the other.
- **`#float` to `#floatedtext`** and **`#float2`** have floats.
- **`#relafter` to `#transform`** have boxes that are painted later still, which cover it.
- **`#overflow` to `#overflowin`** clip. A box does not clip its own.
- **`#ib` to `#visiblein`** are on other kinds of box, or hidden ones.
- **`#radius`, `#radiusbig` and `#radiusin`** follow the rounded corners.
- **`#fract` and `#fractoff`** have a width and an offset with a fraction, which are rounded down.
- **`#inner`, `#text` and `#big`** are inside the box. One gets no further than the middle.

The pixels that differ are the edges of the rounded corners, by up to 14 levels, the bullets in `#li`,
and the ring in `#trans`, by 1.

**Boxes**: 221 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0012 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

