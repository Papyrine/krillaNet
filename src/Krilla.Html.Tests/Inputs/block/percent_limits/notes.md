# A percentage limit on a box sized by its content

`max-width: 50%` and `min-width: 50%` did nothing on such a box. The percentage is of the container, as
everywhere.

- **`#fmax` to `#fbox`** are on a float: the two limits, both with a margin, one with padding, and one
  with `border-box`.
- **`#imax` to `#ibox`** are the same on an inline-block, **`#tmax` to `#tbox`** on an inline-table and
  **`#xmax` to `#xbox`** on an inline-flex.
- **`#amax` to `#abox`** are on an absolute box, **`#almax` to `#albox`** on one with a `left`, and
  **`#armax` to `#arbox`** on one between a `left` and a `right`.
