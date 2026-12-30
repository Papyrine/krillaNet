# Relative positioning on an inline element

`position: relative` did nothing on an inline element, so a superscript made with `top: -.5em`, which is
how most reset stylesheets make one, stayed on the baseline.

- **`#top` to `#em`** are the offsets. A percentage `left` is of the block round the element, and one
  `top` counts only where that block has a height (`#pctop` and not `#pcauto`).
- **`#nested` and `#twice`** have an element inside, which goes along, and one with an offset of its own.
- **`#sup` and `#sub`** are the two from normalize.css.
- **`#img` to `#pad`** move an image, an inline-block, and padding and a border.
- **`#wrap` and `#br`** are on two lines, and both parts move.
- **`#float`, `#block` and `#blockrel`** have a block or a float inside. Both go along.
- **`#over`, `#neg` and `#z`** are the painting order: over what follows, unless `z-index` says otherwise.
- **`#text` and `#later`** put the moved element over text of the same line, before it or after it.
- **`#sticky`** has no offset to apply, being far from the edge of its box.
- **`#cell` to `#indent`** are other places for one to be in. In **`#flex`** it is a flex item, and in
  **`#gen`** a `::before`.
