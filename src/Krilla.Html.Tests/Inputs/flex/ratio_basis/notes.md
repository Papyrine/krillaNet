# Growing, shrinking and a flex-basis with an aspect ratio

- **`#dbasis` to `#dgrowstretch`** are blocks with a ratio in a column. An item that is not stretched
  takes its width from the height it was flexed to.
- **`#igrow` to `#iwrapgrowstart`** are images.
- **`#zero` to `#two`** have a `flex-basis` below the height of their content, in a column with no
  height. They are raised to their content.
- **`#ratioshort` to `#ratiowordhidden`** put limits, padding and a long word against the ratio.

Two rows were measured and left out, because the browser's printed page disagrees with its own layout
there: a `flex-basis: 10px` with `overflow: hidden` or `min-height: 0` is 10px tall in its layout and
36px on paper. This engine agrees with the layout.
