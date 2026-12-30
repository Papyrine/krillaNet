# page/flex_pages

# A flex row that goes over a page

Every item of a row is broken by itself, at its own lines, and the container ends where the last item does. All of the row was
broken at one place.

1. **Three items**, stretched, in a container with a border.
2. **A row that wraps.** An item of its second line has no room, and all of that line goes overleaf.
3. **`align-items: center`.** An item goes on overleaf from its own first line there.
4. **Items with paragraphs in them**, one with padding.
5. **A picture that has no room**, beside lines that have. All of the row goes overleaf.
6. **A column**, which is broken as blocks are.
7. **A row that wraps, with gaps.**
8. **A row beside a float.**
9. **A page break inside an item.** It is of that item alone.

**Left out**: a flex container inside an item, and a float inside one. What is in an item is laid out before the page is known,
so neither gains or loses anything.

**Residual**: 1.0000 on all pages. Eight of them have up to three pixels one shade out, from the widths that PDFium
truncates.

**Boxes**: 128 matched, worst offset 0.00px, worst size 0.00px.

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

