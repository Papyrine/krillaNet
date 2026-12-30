# `clear` on a `<br>`, with widths and alignment

- **`#w1` to `#w8`** are as wide as their content asks for. A `<br>` ends a row of floats there whether it clears or not, so
  `#w1` is as wide as `#w2`, and `#w3` as `#w4`. **`#w5`** has a float on each of three lines.
- **`#w9`** is too narrow for a word beside the float.
- **`#justify` to `#indent`**: the line before is the last of its paragraph, and is not stretched. The one after has the whole
  width, and no indent.
- **`#pre`**: a line break in the text itself clears nothing.
- **`#nowrap`**, **`#tall-lines`**, **`#large`**: lines that do not wrap, taller ones, and one of another size.
- **`#contained`**: the box holds its float anyway. **`#picture`**: what comes after is a picture.
- **`#atomic`**: one in an inline-block has nothing there to clear. **`#moved`**: one in an element with an offset.

**Residual**: five pixels at the edge of a letter and of the picture, up to four levels out of 255.
