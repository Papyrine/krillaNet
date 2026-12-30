# inline/fractional_lines

# Text at a fraction of a pixel

The baseline of a run is the top of its line on a whole pixel plus the rest on a whole pixel. The sum
was rounded instead, so a run could be one pixel off.

- **`#m25` to `#s90`** start at a fraction of a pixel, the number in the name being hundredths.
- **`#down25` to `#ib90`** have it in the `vertical-align`, the line height, or the boxes around.
- **`#back25` to `#back90`** have a background, whose edges are rounded each on its own.
- **`#sup3` to `#br3`** are several lines, one after the other.

The pixels that differ are the edges of the raised digits, and of the backgrounds.

**Boxes**: 229 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0005 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |
| **Page 2** | **Page 2. AE 0.0003 · SSIM 1.0000** |
| <img src="reference_0002.png" width="480"> | <img src="result%23page_0002.verified.png" width="480"> |

