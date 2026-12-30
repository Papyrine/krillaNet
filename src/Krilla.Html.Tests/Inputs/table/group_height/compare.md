# table/group_height

# A height on a row group

A `height` on a `tbody`, a `thead` or a `tfoot` did nothing. It is the least height of the group, and
what the rows do not need is shared among them as a table shares it.

- **`#one` to `#small`** are one group: a row alone, two that share by height, a row with a height of
  its own, which keeps it, and a percentage row, which is of the group.
- **`#head`, `#foot` and `#bodies`** are the other groups and two at once.
- **`#percent`** is a percentage with nothing to be of, and does nothing.
- **`#tablefixed` to `#tableheadfixed`** give the table a height too. A percentage is then of that.
  The rest goes to a body before a head or a foot, and to a group with no height before one with.
- **`#spaced` and `#spacedbodies`** count the gaps between rows as part of the group, and
  **`#collapsed`** is the other border model.
- **`#min` and `#max`** are a `min-height` and a `max-height`, which do nothing.
- **`#empty` and `#emptyonly`** are a group with no rows.
- **`#span`** has a cell across two rows, and **`#child` and `#childtable`** a percentage in a cell.
  These cells declare a height, so it is of the one they end up with.
- **`#attribute` to `#attributehead`** are the `height` attribute, which a browser reads the same way.

`#collapsed` found that a collapsed table's rules were not snapped to whole pixels. A row takes a
share of its group, so its rule can fall anywhere.

**Boxes**: 260 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

