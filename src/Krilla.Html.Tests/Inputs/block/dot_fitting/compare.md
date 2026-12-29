# block/dot_fitting

# Dots and dashes along every length

Each row is a border on the left and a rule of a collapsed table beside it, 40 to 51 pixels long, in dots and
then dashes of 1, 2 and 3 pixels.

A square dot and the space after it are both as wide as the border, in whole pixels. What the length leaves over
goes to the ends, a pixel at a time and not always the same way: at 1px the first dot is longer, at 2px it is
the first or the last space that is shorter or longer, and at 3px either. The table in `PdfPainter.SquareDots`
is what these rows gave. Dashes are fitted by their spaces instead, which are all alike.

**Residual**: 71 pixels, all by one level.

**Boxes**: 506 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0001 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

