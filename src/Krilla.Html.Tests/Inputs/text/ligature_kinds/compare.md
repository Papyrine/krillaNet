# text/ligature_kinds

# Which ligatures are used

`font-variant-ligatures` was not read. The font is one made for this, `Fonts/ligatures.py`, with one ligature
of each kind. `fi` is a common one, `oe` depends on what is round it, `ab` is an `a` that changes before a
`b`, `ct` is discretionary and `sl` historical. A letter is a block 8px wide, and two that are joined are a
frame of 11px.

- **`#plain` to `#shortcommon`** are the values, in the property and in the `font-variant` shorthand. The first
  three kinds are used when nothing is said, and `none` turns all of them off.
- **`#sheet`** has the shorthand in a rule, and **`#inherited`** and **`#back`** take it from outside.
- **`#wide` to `#zero`** have `letter-spacing`, which turns everything off, what was asked for included.
  `word-spacing`, in **`#words`**, turns nothing off.
- **`#wraps` to `#justify`** go by the width.
- **`#soft`** has a soft hyphen and a `<wbr>` inside a ligature, which stays.
- **`#before`** is generated content.

**Boxes**: 65 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

