# text/ligatures

Words that have ligatures in most fonts, at two sizes. This font has none for Latin text, so `fi` is
two letters here and what is measured is their kerning. `text/ligature_kinds` and
`text/ligature_breaks` have a font with ligatures in it.

**Residual**: SSIM 0.9982, the same cause `text/kerning` writes up in full — PDFium truncates the
fractional `/W` glyph widths krilla writes, so a run drifts left by up to a thousandth of an em per
glyph. This scenario shows it for the same reason that one does: its text is large, and the error
is proportional to the font size.

**Boxes**: 5 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0099 · SSIM 0.9982** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

