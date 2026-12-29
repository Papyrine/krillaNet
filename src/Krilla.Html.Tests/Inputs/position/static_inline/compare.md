# position/static_inline

# An absolute box on a line

With no offsets it stays where it was written, which is on the line. It went to the start of its block.

- Most rows come in pairs. A `span` goes where the next character would, level with the top of the line.
  A `div` goes under the line it was written on, at the edge of the block.
- **`#only` to `#onlyright`** and **`#indentonly`** have nothing else on the line, which still has an
  indent and an alignment.
- **`#wrap` to `#wrapin`** are where a line breaks, and **`#br` to `#brenddiv`** at a `<br>`.
- **`#img` to `#inlinediv`** are inline or not by what the element is and by what it declares.
- **`#left` to `#top`** have one offset, and stay put on the other axis.

The pixels that differ are the edges of the raised digit in `#sup`, by up to 10 levels.

**Boxes**: 213 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0001 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |
| **Page 2** | **Page 2. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0002.png" width="480"> | <img src="result%23page_0002.verified.png" width="480"> |

