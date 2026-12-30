# A minimum or maximum beside a declared width

`min-width` and `max-width` were ignored beside a `width` when a parent was sized by its content, so
the parent was as wide as the declaration.

- **`#plain` to `#padded`** are blocks in a float. A percentage limit counts for nothing while the
  parent is being sized, and applies afterwards.
- **`#image` to `#flexitem`** are the other boxes that can have one.
- **`#cellmax` to `#cellnarrow`, `#cellmaxword` and `#cellminwide`** are table cells. A cell is no
  narrower than its longest word.
- **`#incell` and `#incellmin`** are inside a cell, **`#absolute`** and **`#table`** in and on others.
- **`#percentwidth` and `#percentmin`** have a percentage for the width itself.
- **`#fixedcell` and `#fixedmax`** are the fixed layout, where a cell's `max-width` counts and its
  `min-width` does not.
