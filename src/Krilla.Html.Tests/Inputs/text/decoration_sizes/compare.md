# text/decoration_sizes

# Decorations at five font sizes

- **`#usol10` to `#sdot36`** are the three lines, at 10, 16, 20, 28 and 36 pixels: `u` under, `s` through and
  `o` over; `sol`, `dou`, `das` and `dot` for the style.
- **`#uo0` to `#uo0_4em`** declare an offset.
- **`#high16` to `#high28p`** are overlines with room above them.
- **`#das10b` to `#dot40c`** are other lengths, which is what shows how a pattern is fitted.
- **`#dasp0_8` and `#dotp0_8`** start at part of a pixel, and have a bold word in them. The pattern starts
  again with each piece of text.

A tenth of the font size is the thickness, and no less than one pixel. A solid line is drawn as thick as
the whole part of that. A dashed or a dotted one is stroked at exactly it, so at 16px a dash is 1.6px
thick and a little lighter than the text. Dashes are fitted to the text, the last one ending with it. So
are round dots, and square ones, which is those up to 3px, are not: the last is cut.

These replace two rules that were measured at 16px alone and are true of no other size: that a line's
place comes out of the font, and that a patterned line is twice as thick as a solid one.

**Residual**: ten pixels, none by more than one level.

**Boxes**: 182 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |
| **Page 2** | **Page 2. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0002.png" width="480"> | <img src="result%23page_0002.verified.png" width="480"> |

