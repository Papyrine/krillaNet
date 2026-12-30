# block/marker_images_words

# A marker image that pushes the text down

An outside marker image that reaches higher than the first line pushes that line down. A float that the line
is beside is drawn as much lower. The lines after the first are laid out as though it had not moved, so
the second is not beside a 20px float that ends below its top.

- **`#m1` to `#n5`** have floats at the start of the text and in it, of several heights.
- **`#m5` and `#m6`** have one that the first word does not fit beside. The line goes under it, and only the
  line is pushed. **`#li9`** is the same with a wider one, and **`#li8`** has one that does fit.
- **`#m7` to `#m9`** have the text in a block, and that block is what moves, with everything in it.
- **`#li7`**, **`#li2`** and **`#ul0`** have a number inside the item and a bullet outside it, which push nothing.
- **`#k1` to `#k3`** have an absolute box and an empty element in front of a word that goes down.

The pixels that differ are the edges of two bullets, by up to 4 levels.

**Boxes**: 168 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

