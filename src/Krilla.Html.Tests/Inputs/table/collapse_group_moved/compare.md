# table/collapse_group_moved

# A row group moved out of a ruled table

A relatively positioned row group takes its rules with it. They belong to the table and used to stay
behind, leaving bare cells in one place and an empty grid in the other.

- **Row 1** is the table with nothing moved.
- **Rows 2 to 4** move the body, the head and the foot. A rule between two groups belongs to the
  group ABOVE it, so it goes with the head and stays when the foot leaves.
- **Rows 5 and 6** move the body along one axis at a time.
- **Rows 7 to 9** have rules of two widths. Where the groups part, an upright of the lower one starts
  at the top of the joint if it is wider than the rule there, and under that rule if it is not.
- **Row 10** moves the body with a `transform`, which leaves the rules where they were.
- **Rows 11 and 12** are a cell spanning two rows of a moved body, and a body moved up and left.
- **Row 13** moves a row inside a moved body. The rules go with the group and not with the row.

**Boxes**: 279 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

