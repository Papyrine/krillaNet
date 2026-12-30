# table/collapse_group_borders

# A row group's own borders, where two groups meet

Under `border-collapse` a row group's border takes part at the group's own edges. At the edge
between two groups neither of them did, so a rule under a `thead` declared on the `thead` was lost.

The order at that edge is the usual one: the widest, then the style, then a cell over a row over a
group. On a full tie the group above wins.

- **`#headbottom` and `#bodytop`** declare the border on either side, and **`#wider`, `#tie` and
  `#style`** on both.
- **`#inner`** has groups of two rows. A group's border is not drawn between its own rows.
- **`#three`** has three groups. Its horizontal rules differ in width from the uprights they cross,
  so it also measures how far a rule runs past a crossing: half the wider of the uprights above and
  below it.
- **`#cellties` to `#row`** set the group's border against a cell's, a row's and the table's, with
  `hidden` on a cell and on a group.
- **`#emptybody` to `#emptyend`** put a group with no rows between, alone and last. It contributes
  no border.
- **`#moved` and `#movedbody`** move one of the two groups. The rule between them belongs to the one
  above, as `table/collapse_group_moved` measures.
- **`#footfirst`** writes the `tfoot` first, so the order that counts is the one drawn.
- **`#twice`** is a flex item. Flex lays an item out more than once, and the borders must be halved
  only the first time.

**Boxes**: 304 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

