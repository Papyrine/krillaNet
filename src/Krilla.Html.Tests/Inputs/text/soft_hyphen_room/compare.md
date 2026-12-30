# text/soft_hyphen_room

# A soft hyphen with no room for its hyphen

The line ends at an earlier place, if there is one. This engine drew the hyphen outside the box.

- **`#h1` to `#h9`** are `one&shy;two` and longer words, in boxes a little too narrow for the hyphen and wide enough.
- **`#i1` to `#i5`**, `#y1` and `#y3` also have `break-all` or `break-word`. The last cut that fits is taken, and where that is a soft hyphen
  with no room the line is filled again in the room less the hyphen.
- **`#i6`** is aligned right. **`#p1` and `#p2`** have padding, and `#p6` has the soft hyphen at the end of an element.

**Left out**: a soft hyphen at the very start of an element's text, which offers no place to break here.

**Residual**: none.

**Boxes**: 63 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

