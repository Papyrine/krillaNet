# table/percent_content

# A percentage height inside a cell

A percentage height in a cell stayed `auto` however tall the table made the cell. A browser lays the
cell out twice: once with every such percentage `auto`, which gives the rows their heights, and again
against the height the cell ended up with.

- **`#table` and `#half`** are the ordinary case, a table with a `height`.
- **`#neighbour` to `#stretched`** are what counts as a height. A `height` on the table does, even
  where the content is taller, and so does a height in pixels on the cell. A taller cell beside it,
  a height on the row, a `min-height` on the table and a stretching flex container do not.
- **`#content`, `#contentfull` and `#hidden`** give the box content. The rows were sized by that
  content, and do not shrink when the percentage comes to less.
- **`#nested`, `#nestedauto` and `#sibling`** chain two percentages, break the chain with an `auto`
  box between them, and put a box above the percentage.
- **`#minh` and `#maxh`** are the two limits.
- **`#top` and `#bottom`** align the content, at the height it has the second time.
- **`#over`, `#margin` and `#padded`** ask for more than the cell has, or have margins, or are of a
  cell with padding and a border. What is too tall hangs out of the bottom.
- **`#collapsed`** is the other border model, and **`#rowspan`** a cell across two rows.
- **`#inner` and `#innercollapsed`** are a table in a table, which is how old markup fills a page.
- **`#flex` to `#calc`** are the other kinds of box that can carry one.
- **`#moved` and `#movedcell`** are a relative box with `top: 50%`, which is of the same height.

**Boxes**: 312 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

