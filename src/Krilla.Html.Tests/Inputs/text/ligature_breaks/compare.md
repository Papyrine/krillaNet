# text/ligature_breaks

# A line or an element that ends inside a ligature

The font is the one in `text/ligature_kinds`, in which `f` and `i` make one frame.

- **`#all8` to `#all36`** and **`#word8` to `#word36`** are `fififi` in boxes too narrow for it, cut by `break-all`
  and by `break-word`. A cut between the two letters of a pair draws both by themselves.
- **`#none20` and `#none28`** have no ligatures to cut, and **`#apart28` to `#after40`** have other letters round
  them.
- **`#across` to `#coloured`** have the `i` in an element of its own. The two are still joined, whatever the
  colour and the position. All of the width is the first element's, and the second one is there with none.
  With padding between them, or other ligatures asked for in **`#differs`**, they are not joined.
- **`#softall` to `#wbr28`** have a soft hyphen or a `<wbr>` between them.

**Boxes**: 79 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

