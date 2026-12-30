# Where the last letter of a line keeps its kerning

`text/line_end_kerning` is about the alignment. This is about everything else.

- **`#p1` to `#p10`** have something on the element, aligned left. A background, a shadow, an underline or a border
  on any side undoes the kerning with the dropped space. A radius, an outline, a colour and a position do not.
- **`#q1` to `#q3`** have it on the element round that one. An underline still counts, as it is handed on, and a
  background does not. **`#q4`** to **`#q6`** have a `text-align-last`.
- **`#r1` to `#r8`** break without a space: after a hyphen, at a soft one, at a `<wbr>` and inside a word. The
  letter is never kerned with what is on the next line.
- **`#t1` to `#t3`** and **`#u1`** to **`#u6`** are sized by the text. A space at the end of the block or before a
  `<br>` is gone before anything is kerned. A space the line could break at is not.
- **`#v1` to `#v7`** have the space in one element or another, and more than one of them.
- **`#w0` to `#z3`** are boxes a kerning wider and narrower than the text, aligned left and right. The kerning that
  would be undone counts when the browser asks whether a word fits.

**Residual**: none.
