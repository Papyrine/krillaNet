# table/unstarted_columns

# Columns that no cell starts in

A column that cells only go across is not a column in the automatic layout. It has no width, and the
gap beside it goes too.

- **`#all` to `#widthcrossed`** have such columns first, second, third and in pairs, with a width on the table
  and without.
- **`#spacing` to `#collapsepairs`** have wide gaps, and rules in place of gaps.
- **`#fixed` to `#fixedcell`** and **`#colfix`**, **`#colfixw`** and **`#fixedover`** are the fixed layout, where all of
  them are columns.
- **`#col` to `#colpercent`**, **`#colmany`** and **`#colpct` to `#groupwidth`** have `<col>`s. One with a width is a
  column even where there is no cell. One that says nothing, or `0`, is not.
- **`#cellwidth`**, **`#pinned`** and **`#percentspan`** have a width on a cell that goes across. It does not
  become the width of the one column that is left.
- **`#over` to `#overspacing`** have a cell that goes further than the table does.
- **`#none` and `#norow`** have a `<col>` and no cells, and a `<col>` and an empty row.
- **`#midzero` to `#captioned`** are about where a browser says a `<col>` is that has no column.

**Boxes**: 490 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

