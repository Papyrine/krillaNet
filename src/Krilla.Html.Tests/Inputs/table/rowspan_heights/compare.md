# table/rowspan_heights

# What a cell across several rows does to their heights

A cell taller than the rows it covers makes them taller, and the extra height was shared equally. A
browser gives all of it to the first of these that there are:

1. the rows after its first that another spanning cell starts in, equally;
2. the rows that have some height and declared none, in proportion to it;
3. the rows that have some height, in proportion to it;
4. the last row.

There is nothing for a percentage to be of yet, so a row with one has declared nothing.

- **`#twoempty` to `#firstnone`** are rows with something in them beside rows with nothing, which get
  nothing.
- **`#two` to `#nest4`** are several spanning cells. The one that ends first goes first.
- **`#height1` to `#pccell`** have heights on the rows or the cells.
- **`#tableh` to `#tablehnone`**, and **`#tb`** to **`#tb3`**, have one on the table.
- **`#spacing` to `#sections`** are the spacing, the other border model and the row groups.
- **`#content` to `#zero`** get their height from content rather than from a declaration. **`#beyond`**
  spans more rows than there are.
- **`#ord1` to `#origc`** settle what order the cells go in, and which row a cell STARTS in counts.
- **`#pcind` to `#emptycell0`** are percentages of nothing, heights of 0, and rows that are all empty.

**Residual**: two rows. In **`#basel`** the smaller letter is printed against the top of its cell where the
same browser's own rectangles have it on the baseline, which `table/cell_baseline` records. In
**`#collapse`** Chromium paints one pixel past the bottom left corner.

**Boxes**: 572 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0002 · SSIM 0.9997** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

