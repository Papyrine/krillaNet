# page/clear_break

# `clear` on a `<br>` beside a float that goes over a page

Where the float goes on overleaf, Chromium begins that page with an EMPTY line, and clears the float after it. So what comes
next is no higher than one line down, however little of the float is left there.

1. **14px left of the float**, and lines of 18px.
2. **34px left**, which is more than a line.
3. **4px left**, and lines of 30px.
4. **Nothing after it.** The block goes down past the empty line, and the next one is below that.
5. **Two of them.** The second has a line of its own under the empty one.
6. **The float in the line, and another after it.** That is below the empty line too.
7. **A box with a height**, which has the same height on both pages together.
8. **One in larger text.** The empty line is as tall as that makes it.
9. **A float over three pages.**
10. **A picture that has no room**, and is moved overleaf whole. The empty line is beside it.
11. **`right`**, with only a float on the left. There is no empty line.
12. **A box with padding round both.**
13. **One on the first line that has no room**, with nothing after it.

**Left out**: `widows`. Chromium does not count the lines after such a break where the float it clears goes on overleaf. So a
paragraph with more lines after it can have one line fewer on the page before.

**Residual**: none.

**Boxes**: 86 matched, worst offset 0.00px, worst size 0.00px.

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
| **Page 13** | **Page 13. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0013.png" width="480"> | <img src="result%23page_0013.verified.png" width="480"> |
| **Page 14** | **Page 14. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0014.png" width="480"> | <img src="result%23page_0014.verified.png" width="480"> |
| **Page 15** | **Page 15. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0015.png" width="480"> | <img src="result%23page_0015.verified.png" width="480"> |
| **Page 16** | **Page 16. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0016.png" width="480"> | <img src="result%23page_0016.verified.png" width="480"> |
| **Page 17** | **Page 17. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0017.png" width="480"> | <img src="result%23page_0017.verified.png" width="480"> |
| **Page 18** | **Page 18. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0018.png" width="480"> | <img src="result%23page_0018.verified.png" width="480"> |
| **Page 19** | **Page 19. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0019.png" width="480"> | <img src="result%23page_0019.verified.png" width="480"> |
| **Page 20** | **Page 20. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0020.png" width="480"> | <img src="result%23page_0020.verified.png" width="480"> |
| **Page 21** | **Page 21. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0021.png" width="480"> | <img src="result%23page_0021.verified.png" width="480"> |
| **Page 22** | **Page 22. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0022.png" width="480"> | <img src="result%23page_0022.verified.png" width="480"> |
| **Page 23** | **Page 23. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0023.png" width="480"> | <img src="result%23page_0023.verified.png" width="480"> |
| **Page 24** | **Page 24. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0024.png" width="480"> | <img src="result%23page_0024.verified.png" width="480"> |
| **Page 25** | **Page 25. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0025.png" width="480"> | <img src="result%23page_0025.verified.png" width="480"> |
| **Page 26** | **Page 26. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0026.png" width="480"> | <img src="result%23page_0026.verified.png" width="480"> |
| **Page 27** | **Page 27. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0027.png" width="480"> | <img src="result%23page_0027.verified.png" width="480"> |

