# page/height_edges

# What is still out at the end of a page

**These differ from Chromium.** The document is laid out as one long page and then cut, so nothing below the cut can move
because of it. Chromium lays out page by page. Every page here is right down to the line where it ends.

1. **A box in flow with a height**, and lines of its own. The box keeps its height on both pages together, so what the
   last line leaves empty comes out of the part overleaf. Here what follows is lower by that much, 30px.
2. **A float that ends a little above the end of the paper.** The text overleaf is beside nothing, and has the whole width. Here
   its first line was laid out beside the float.
3. **A float that goes over the page.** One line more is beside it here.
4. **A picture that floats and has no room.** It goes overleaf, and the text stays and has the whole width. Here the text
   goes with it.
5. **A float whose first line has no room**, though its padding has. It goes overleaf whole. Here its padding stays.

The box geometry is exact, for a browser reports that from one long page too.

**Boxes**: 30 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |
| **Page 2** | **Page 2. AE 0.0289 · SSIM 0.9842** |
| <img src="reference_0002.png" width="480"> | <img src="result%23page_0002.verified.png" width="480"> |
| **Page 3** | **Page 3. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0003.png" width="480"> | <img src="result%23page_0003.verified.png" width="480"> |
| **Page 4** | **Page 4. AE 0.0066 · SSIM 0.9897** |
| <img src="reference_0004.png" width="480"> | <img src="result%23page_0004.verified.png" width="480"> |
| **Page 5** | **Page 5. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0005.png" width="480"> | <img src="result%23page_0005.verified.png" width="480"> |
| **Page 6** | **Page 6. AE 0.0022 · SSIM 0.9954** |
| <img src="reference_0006.png" width="480"> | <img src="result%23page_0006.verified.png" width="480"> |
| **Page 7** | **Page 7. AE 0.0047 · SSIM 0.9893** |
| <img src="reference_0007.png" width="480"> | <img src="result%23page_0007.verified.png" width="480"> |
| **Page 8** | **Page 8. AE 0.0084 · SSIM 0.9839** |
| <img src="reference_0008.png" width="480"> | <img src="result%23page_0008.verified.png" width="480"> |
| **Page 9** | **Page 9. AE 0.0020 · SSIM 0.9985** |
| <img src="reference_0009.png" width="480"> | <img src="result%23page_0009.verified.png" width="480"> |
| **Page 10** | **Page 10. AE 0.0032 · SSIM 0.9953** |
| <img src="reference_0010.png" width="480"> | <img src="result%23page_0010.verified.png" width="480"> |

