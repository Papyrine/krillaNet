# table/group_shares

# How a table's height is shared among its groups

`table/group_height` has one group with a height at a time, in cells that declare a height of their
own. These have several, of every kind, and cells sized by their content.

- **`#mixed` to `#whole`** are the order. A percentage group takes its share first. Groups with no
  height take what is left, then groups with one in proportion to it. Percentages that come to more
  than the table are squeezed in proportion to how far each would grow.
- **`#headover` to `#headfoot`** mix heads and feet in. A percentage on a head counts like any other,
  and one in pixels waits until there is no body to take the rest.
- **`#over`, `#five` and `#hundred`** ask for too much and too little.
- **`#spaced` and `#spacedempty`** leave the gaps out of what is shared.
- **`#emptyfixed` to `#emptypercent`** are groups with no rows, which take a share as the others do.
- **`#rows`** gives the rows heights as well.
- **`#child` and `#childrow`** are a percentage in a cell with no height of its own. The group's is
  not one it can be of.
- **`#minimum` and `#unsized`** are a percentage on a group whose table has a `min-height`, or nothing.
- **`#nested` and `#inner`** put such a table in a cell.

**Boxes**: 237 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

