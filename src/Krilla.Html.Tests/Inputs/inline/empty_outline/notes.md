# An outline on an element with nothing in it

It is drawn, round a rectangle with no width that is as tall as the text would be.

- **`#e` to `#epv`** have nothing in them but their own margin, border and padding. **`#esp`**, **`#sp2`** and
  **`#enest`** hold a space that is gone, or another empty element.
- **`#estart`, `#eend` and `#eonly`** are at the ends of a line and alone. With nothing else on the line there is
  no line, and no outline.
- **`#br1` to `#br4`** hold a `<br>`, which leaves an empty piece on the line after it. That piece joins the
  outline of the line above where the two touch.
- **`#w1` to `#w5`** are where a line breaks.
- **`#fs`, `#va`, `#erel`, `#op`, `#hid` and `#two`** have a size, a `vertical-align`, a position, an opacity, are
  hidden, and are side by side.
- **`#ib`, `#ab` and `#fl`** hold an inline-block, an absolute box and a float with nothing else.
- **`#gen` to `#g8`** are a `::before` or an `::after` with an empty `content`. That is an empty inline element
  too, and makes a line taller that is there without it.

**Residual**: none.
