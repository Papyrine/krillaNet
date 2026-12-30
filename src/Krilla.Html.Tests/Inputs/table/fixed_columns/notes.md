# A `<col>` against the first row

With `table-layout: fixed` the columns come from the `<col>`s and the cells of the first row. A `<col>`
with a width wins. The larger of the two did.

- **`#colbig` to `#cellpct`** give both, in pixels and percentages.
- **`#colauto` and `#colzeropct`** have a `<col>` that says nothing, and the cell counts.
- **`#span` to `#spanthree`** and **`#padspan`** have a cell across columns, whose width is split equally
  over the ones with none of their own.
- **`#spacing` and `#pad`** have gaps, and padding on the cell.
- **`#group`** has a width on a `<colgroup>`.
