# inline/outline

# An outline on an inline element

It was not drawn at all, and neither was one on an image in a line, so a focus ring or a highlighted word
had none.

One outline goes round the whole element. Where the element is on two lines that touch it is one ring with
a step in it, and where they do not it is two.

- **`#one` to `#bg`** are on one line: the offsets, a radius, padding and a background.
- **`#wrap` to `#wrapradius`** are on two lines or three, **`#wraptall`** with room between them.
- **`#nested` to `#nestedpad`** have another element inside. It adds nothing, however large it is.
- **`#img` to `#br`** have something in them that is not text. The ring goes round an image and an
  inline-block.
- **`#imgown` to `#ibown`** have the outline on the image or the inline-block itself.
- **`#over` and `#order`** are the painting order, which is last of all.
- **`#alpha`** is translucent.
- **`#float`** goes round the float in it, and **`#block`** not round the block in it.
- **`#stair` to `#stairgap`** are on two lines that share only part of their width.

A ring round one rectangle is stroked along its middle, and one round several is filled through two clips.
Both are Chromium's construction, and filling a ring instead is 17 levels out at a rounded corner.

**Residual**: 56 pixels on rounded corners, none by more than one level.

**Boxes**: 92 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0001 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

