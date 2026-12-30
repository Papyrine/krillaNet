# block/shrink_padding

# Percentage padding on a box sized by its content

A percentage padding was measured as nothing, and then taken out of the width that gave. The content
was left too little room and wrapped.

- **`#float`, `#inline`, `#absolute`, `#item` and `#column`** are the boxes sized that way. The
  padding goes round the content.
- **`#itemgrown`** is flexed, so its padding comes out of a width already settled.
- **`#declared` and `#sized`** declare a width, under each `box-sizing`.
- **`#narrow` and `#max`** have less room than the content and the padding want.
- **`#nested`** has the padding on a child. The float does not know its own width yet when it measures
  that, so the padding does count as nothing there and the words wrap.
- **`#one`** is padded on one side.

**Boxes**: 32 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

