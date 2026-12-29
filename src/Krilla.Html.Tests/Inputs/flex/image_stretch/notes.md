# An image stretched in a flex container

An image stretched to the width of a column keeps its proportions. It kept its own height instead,
190x32 where a browser has 190x95.

- **`#col` to `#colratio`** are the stretch with a height on the container, on the image, and limits,
  padding, margins and an `aspect-ratio`.
- **`#colstart` to `#colauto`** are not stretched, and `#colself` is by its own `align-self`.
- **`#colgrow` to `#colnoshrink`** grow and shrink as well.
- **`#coltext` to `#colfloat`** have a second item, and are sized by their content.
- **`#colwrap`** wraps. The line is as wide as the image and is stretched afterwards, and the height
  does not follow.
- **`#row` to `#rowbasis`** are the other direction. The width follows when the container's height is
  definite, and not from a taller neighbour or a `min-height`.
- **`#svgcol` and `#svgrow`** are drawings with a ratio and no size.
