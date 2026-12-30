# text/decoration_shorthand

# A thickness in the `text-decoration` shorthand

`text-decoration: underline 4px` drew no line, AngleSharp dropping the whole declaration. It is read out of the
stylesheet and out of the `style` attribute instead.

- **`#u1` to `#u24`** are the shorthand with a thickness in every place, unit and style. **`#u13`** and
  **`#u23`** are thin ones, and **`#u15`** to **`#u21`** have a longhand after it.
- **`#ca` to `#cd`** and **`#v4`** to **`#v7`** are rules that beat one another by order, by specificity and by
  `!important`. **`#v5`** and **`#x4`** have a colour of their own that beats the shorthand's.
- **`#v1` to `#v3`** are 30px text. The thickness in the font is 2.197px there and is not rounded, so the line is
  2px thick and as far down as one of 2.197px would be.
- **`#v8`** has an offset in percent, which is of the font size.
- **`#v9`, `#v10` and `#x8`** are not valid, and nothing is drawn.
- **`#x1` to `#x4`** are on a `::before` or an `::after`, **`#x5`** is inside `@media print`, **`#x6`** has a
  selector list, **`#x7`** inherits and **`#x9`** has smaller text in it.

**Residual**: none.

**Boxes**: 102 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

