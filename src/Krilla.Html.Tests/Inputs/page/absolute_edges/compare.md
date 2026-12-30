# page/absolute_edges

# Absolute boxes at the end of a page

A page ends at the first line that has no room, which is above the end of the paper. An absolute box goes on to the end of
the paper, and overleaf it goes on from there. It was cut where the lines were, so a strip of it was on both pages.

There are five groups of two pages:

1. **Boxes with a height, and boxes with lines.** Each breaks at its own lines, and the text beside it stays where it
   is. A box that begins where its first line has no room still has its background there.
2. **Offsets.** A box is as far from its containing block as `top` or `bottom` says, counted in whole pages, so it is no
   nearer the top of the next page when this one ends early. Boxes in it go with it, clipped or faded or not.
3. **What cannot be moved.** Something that asks not to be broken is broken where the box begins with it, and so is a
   table row, and a picture that is absolute itself. After something else it is moved overleaf whole, and so is a
   picture that is in the box. A table repeats its header, and nothing beside it moves.
4. **After a forced break**, from the top and from the bottom.
5. **With no offsets**, where the box stands. One written on the line that goes overleaf goes with it, and one that is
   before that line stays.

**Left out**: a percentage in `top` or `bottom`. It is of the height of the containing block, and Chromium counts what is
left empty at the end of a page in that.

**Residual**: none.

**Boxes**: 117 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |
| **Page 2** | **Page 2. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0002.png" width="480"> | <img src="result%23page_0002.verified.png" width="480"> |
| **Page 3** | **Page 3. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0003.png" width="480"> | <img src="result%23page_0003.verified.png" width="480"> |
| **Page 4** | **Page 4. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0004.png" width="480"> | <img src="result%23page_0004.verified.png" width="480"> |
| **Page 5** | **Page 5. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0005.png" width="480"> | <img src="result%23page_0005.verified.png" width="480"> |
| **Page 6** | **Page 6. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0006.png" width="480"> | <img src="result%23page_0006.verified.png" width="480"> |
| **Page 7** | **Page 7. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0007.png" width="480"> | <img src="result%23page_0007.verified.png" width="480"> |
| **Page 8** | **Page 8. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0008.png" width="480"> | <img src="result%23page_0008.verified.png" width="480"> |
| **Page 9** | **Page 9. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0009.png" width="480"> | <img src="result%23page_0009.verified.png" width="480"> |
| **Page 10** | **Page 10. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0010.png" width="480"> | <img src="result%23page_0010.verified.png" width="480"> |

