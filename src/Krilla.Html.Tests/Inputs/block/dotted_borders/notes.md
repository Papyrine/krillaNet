# Dotted borders with round dots

A dot is square up to 3px across and round above that. Each `#d` is one width from 4px to 12px.

Three things about how Chromium draws them had to be copied:

- Each dot is a filled circle. The usual way to ask a PDF for dots is a line of dashes with no length and
  a round cap, and PDFium makes such a dash a tenth of a pixel long, so every dot was that much further
  out than the one before.
- A circle is made of many short curves, by the rule `CornerCurve` has. PDFium draws a curve as straight
  lines and may be half a pixel out, so a circle made of four is visibly less round.
- The dots are a hundredth of a pixel nearer to each other than an even spacing comes to.

**Residual**: 30 pixels, none by more than one level.
