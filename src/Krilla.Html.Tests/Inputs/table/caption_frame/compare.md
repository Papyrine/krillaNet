# table/caption_frame

# What a table's frame goes round

A caption is outside the frame. The background, the border, its radius and the shadow go round the
grid alone, and used to go round the caption as well. An outline goes round both.

- **`#plain` and `#bottom`** are the background, with the caption at either end.
- **`#framed` to `#marginsbottom`** add a border, padding and margins on the caption. The caption is
  as wide as the grid's BORDER box, and its margins count towards the table's height.
- **`#wide`, `#widecap` and `#percent`** size one from the other: a caption's longest word widens the
  table, and a percentage on the caption is of the grid's width.
- **`#collapsed`** is the other border model.
- **`#round` and `#shadow`** are the rest of the frame, with an outline on the second.
- **`#relative` and `#centre`** move the table, and **`#only`** has a caption and no rows.
- **`#anchor`** is what an absolute box inside is placed against, which includes the caption.

`#round` leaves a few pixels a shade out on its outer corners. A `div` with that border and radius
leaves the same ones.

**Boxes**: 156 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0001 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

