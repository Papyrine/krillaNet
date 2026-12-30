# A background on a row or a row group

It is painted behind each of the row's cells and nowhere else. It was painted as one rectangle, so
the row below covered the bottom of a cell spanning both, its border included.

- **`#span` to `#over`, `#missing` and `#fraction`** have cells spanning rows and columns, and rows
  with fewer cells than the table has columns.
- **`#alpha` and `#groupalpha`** are translucent, which shows anything painted twice.
- **`#spacing`, `#group` and `#stripes`** have gaps between the cells, which are left unpainted.
- **`#grad` to `#imagespan`, and `#wide` to `#norepeat`** have an image. It is positioned in the row,
  and repeats below it behind a cell that spans further.
- **`#collapse` and `#collapsegrad`** are the other border model.
- **`#radius` and `#radiusgroup`** ignore the radius, and **`#border`** the border.
- **`#hidden` to `#empty` and `#hiddengroup`** are about visibility, which is the cell's. A hidden row
  is painted behind a visible cell.
- **`#shadow`, `#inset`, `#insetspan` and `#hiddenshadow`** have shadows, which do go round the whole
  row.
- **`#relative` and `#cellmoved` to `#rowfaded`** are moved or faded, and their background goes along.

The pixels that differ are off by one level in the translucent and gradient rows. `#gradv` is off by
up to 15, where the browser smears the edge between two copies of a repeated gradient, as it does in
`block/background_repeat`.
