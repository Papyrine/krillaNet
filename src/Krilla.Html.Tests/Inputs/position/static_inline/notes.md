# An absolute box on a line

With no offsets it stays where it was written, which is on the line. It went to the start of its block.

- Most rows come in pairs. A `span` goes where the next character would, level with the top of the line.
  A `div` goes under the line it was written on, at the edge of the block.
- **`#only` to `#onlyright`** and **`#indentonly`** have nothing else on the line, which still has an
  indent and an alignment.
- **`#wrap` to `#wrapin`** are where a line breaks, and **`#br` to `#brenddiv`** at a `<br>`.
- **`#img` to `#inlinediv`** are inline or not by what the element is and by what it declares.
- **`#left` to `#top`** have one offset, and stay put on the other axis.

The pixels that differ are the edges of the raised digit in `#sup`, by up to 10 levels.
