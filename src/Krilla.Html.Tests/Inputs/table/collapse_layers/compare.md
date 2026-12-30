# table/collapse_layers

# Backgrounds of collapsed cells painted apart from their table

Under the collapsing model a cell's border box reaches the middle of every rule around it, and so does
its background. That is invisible while the rules are painted over it. A cell, a row or a group that
is positioned or transformed is painted after them, and would cover half of each.

- **Rows 1 and 2** move one cell. Its background stops at its own padding edge, which is where the
  rules would have cut it, so it is narrower than the gap it left by a rule's width.
- **Rows 3 and 5** move a row, one by an offset and one by a transform. The row's background is cut
  around EACH cell, so the frame shows between them where the rule was.
- **Rows 4, 6 and 7** move nothing and are the common case: a positioned group, cell and sticky cell,
  with the black grid unbroken in front of all three.

A positioned GROUP that moves is not here. Chromium takes the rules inside it along, where a row or a
cell leaves them behind, and this engine leaves them behind for all three.

**Boxes**: 56 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

