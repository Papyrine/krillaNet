# block/limited_height_margins

# A last child's margin, when a limit sets the height

A box's bottom margin joins its last child's only when its height is its content's (CSS 2.1 §8.3.1).
`min-height` and `max-height` were not looked at, so a margin stopped by either got out anyway.

Each row is a 17px block with a 9px margin in a box, and the red bar is where flow resumes.

- **Rows 1 to 5** raise `min-height`. The margin escapes until the limit is more than 17px, and after
  that is gone: it is not added inside the box either, whose height is the limit.
- **Rows 6 to 10** lower `max-height`, the same way.
- **Row 11** has both, and **rows 12 to 15** give the box a margin of its own, which it keeps.
- **Rows 16 and 17** add padding. Under the child it stops the margin by itself.
- **Rows 18, 19 and 22** are limits that change nothing, or half a pixel.
- **Rows 20 and 21** have an `aspect-ratio`, which stops the margin even where it asks for exactly
  the content's height.
- **Rows 23 to 25** nest a box inside the limited one and the other way round.
- **Rows 26 and 27** hold an empty block, whose two margins collapse through it.

**Boxes**: 113 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

