# table/height

# A declared height on a table

A height on a table was not honoured at all. It is the least height of the grid, and what the rows
do not need is shared among them.

- **`#one` to `#max`** are the height itself: with more and less content than it asks for, both
  values of `box-sizing`, `min-height`, and a `max-height` that caps the declaration.
- **`#fixedrow` to `#cellfixed`** show that a row with a height of its own takes none of the extra
  while another row can, and that a height on a cell counts as its row's.
- **`#groups` to `#headonly`** share among sections first. Bodies take all of it, in proportion to
  their heights, and a head and foot only when there is no body.
- **`#span` and `#spans`** have a cell across two rows.
- **`#caption` and `#captioned`** have a caption, which is outside a declared height and inside the
  one a flex container stretches a table to.
- **`#collapsed`** is the other border model, and **`#base`** the cells' alignment in a taller row.
- **`#pctrow` to `#sectfixed`** are percentages on rows. They are of the section's final height, and
  are served before any other row. `#shares` asks for more than all of it.
- **`#pct` and `#loose`** are a percentage on the table, with and without a height to be of.
- **`#item`, `#itemh` and `#abs`** are a table in a flex container, which stretches it, and between
  `top` and `bottom`, which does not.
- **`#attr`** is the attribute. **`#empty` to `#allnothing`** are rows with no height to be in
  proportion to: they take a share only when no other row can.

**Boxes**: 363 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

