# inline/shadows

# A `box-shadow` on an inline element

It was not drawn. It goes behind each line of the element, and is cut away under the element itself.

- **`#plain` to `#neg`** are one shadow, with and without a background, padding, a border and a radius.
  **`#two`** has two, and **`#rgba`** and **`#cur`** a translucent one and one with no colour, which takes the
  colour of the text.
- **`#ins` and `#insb`** are inset.
- **`#wrap`, `#wrapp`, `#wrapi` and `#just`** go over several lines. The shadow stops where the line does, the
  element having no edge there, and an inset one has no band there either.
- **`#nest`, `#next` and `#sib`** have a neighbour, painted over it or under it by which comes first.
- **`#rel`** is moved. **`#emp`** has nothing in it but padding, and **`#empz`** nothing at all.
- **`#low`** reaches over the next line, **`#tr`** has a background that can be seen through, and **`#imgin`**
  holds a picture.

`#insb` is also what showed that an inset shadow was filled up to the edge it is clipped to and no further. Both
are antialiased there, so a rounded box had a faint ring on the sides with no shadow.

**Residual**: 23 pixels on rounded corners, none by more than five levels.

**Boxes**: 60 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

