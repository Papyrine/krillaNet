# Columns with a width, a percentage or neither

- **`#toowide` to `#toowidewords`** ask for more than the container has, and are squeezed. A width on a
  column was the least it could have where the table declared none.
- **`#order` to `#orderrevw`** have a width on one cell of a column and more content in another. Of the
  second only the longest word counts, whichever comes first.
- **`#mix40` to `#mix190`** have a column of each kind in a table of the width in the name. Percentages
  are served first, then widths, then the rest.
- **`#held40` to `#held190`** have a percentage and a width with nothing to take up what is left. The
  width takes it.
- **`#over60` to `#funder190`** have percentages that come to more than 100, or less.
- Those with an `f` before the name have `table-layout: fixed`.
- **`#spanfix` to `#spancons`** share a cell across two columns by the same rules.
- **`#colpx` to `#colrows`** have a `<col>`.

The pixels that differ are one edge in `#fover190`, by up to 3 levels.
