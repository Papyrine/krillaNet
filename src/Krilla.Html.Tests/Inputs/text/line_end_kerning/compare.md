# text/line_end_kerning

# The last letter before a space that is gone

`A`, `L`, `P`, `T` and `Y` are kerned with a space after them. Where the line ends there the space is dropped, and
a browser drops the kerning too, but only where it matters how wide the line is.

Four sets of the same twelve rows are aligned left (**`#l1`** to **`#l12`**), right (**`#r1`**), to the centre
(**`#c1`**) and justified (**`#j1`**). The left ones stay kerned, and the last line of the others does not. The
exceptions are the third of each set, whose space is in the next element, and the tenth, which is underlined and
is not kerned on the left either.

**`#m1` to `#m12`** have a background, a border, bold text next, a `text-align-last`, the `start` and `end`
keywords, a `<br>`, and a letter that is not kerned with a space.

**Residual**: none.

**Boxes**: 182 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

