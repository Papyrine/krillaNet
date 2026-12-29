# text/element_kerning

# Kerning from one element into the next

Text is kerned with what is next to it, whichever element that is in. Each element was shaped alone here, so
`<span>A</span>V` was over a pixel too wide.

- **`#s1` to `#s3`** are the plain case. **`#s4`**, **`#s5`** and **`#s10`** have padding between the two, which ends
  it, and **`#s6`** and **`#s7`** have it on the far side, which does not.
- **`#s8`** has a `vertical-align` and **`#s14`** and **`#s15`** another spacing, which end it.
- **`#s9` and `#s29`** have an empty element or an edge of no width between them, which does not. **`#s11`** has a
  `<wbr>`, **`#s12`** an absolute box and **`#s20`** an inline-block, which do.
- **`#s16` to `#s18`**, **`#s26`**, **`#s27`** and **`#s30`** to **`#s32`** differ in what does not change the font.
- **`#s21` and `#s22`** have a space between two letters that are both kerned with one.
- **`#s23` and `#s24`** have a ligature across the join. There is none: `of` and `fice` are drawn apart.
- **`#s25`** has a comment between them, **`#s28`** a `::before` and **`#s33`** three elements.

**Residual**: none.

**Boxes**: 130 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

