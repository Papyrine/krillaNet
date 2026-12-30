# page/relative_pages

# A relative position at the end of a page

A box is moved by its offsets on each page it is on, and no page ends any sooner for it. The pages were found with the box
moved already.

1. **Up from the top of a page.** It is at the foot of the page before.
2. **Down, over the end of a page.** Each part is lower on its own page.
3. **The same with a float in it.**
4. **Inline elements** on either side of the end.
5. **A box in a box**, both moved, the outer one with a height.
6. **A float that goes over the page.**

**Left out**: a line that the offset takes over the edge of the paper. Chromium cuts the line in two, with a part on each page.
Here the box is broken again where it went. `transform` is the same.

**Residual**: none.

**Boxes**: 51 matched, worst offset 0.00px, worst size 0.00px.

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
| **Page 11** | **Page 11. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0011.png" width="480"> | <img src="result%23page_0011.verified.png" width="480"> |
| **Page 12** | **Page 12. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0012.png" width="480"> | <img src="result%23page_0012.verified.png" width="480"> |

