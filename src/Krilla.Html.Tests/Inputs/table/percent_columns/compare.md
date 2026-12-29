# table/percent_columns

# A percentage column in a table with no width

The table is as wide as makes the column that percentage of it: `ab` in a column of 20% asks for five
times the width of `ab`. The percentage was left out, so the column was as wide as its content.

- **`#one` to `#biggest`** are percentages that come to less than 100, to 100 and to more. At 100 the
  table fills its container if any other column has content.
- **`#empty` to `#emptyhundred`** have a column with nothing in it.
- **`#narrow` to `#squeeze`** have little room, where the longest word still counts.
- **`#width` to `#minw`** have a width or a limit.
- **`#float` to `#floated`** have a container sized by its content, or none.
- **`#nested` to `#flex`** are inside another table or a flex container.
- **`#spacing` to `#collapse`** have gaps, padding and borders.
- **`#rowsmax` to `#rowspxother`** have more than one row. The largest percentage counts.
- **`#span` to `#spanonly`** span columns. What the columns below do not take is shared by those that
  have no percentage.
- **`#col` to `#group`** are given by a `<col>`.

**Boxes**: 491 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

