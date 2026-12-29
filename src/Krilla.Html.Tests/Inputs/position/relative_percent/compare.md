# position/relative_percent

# A percentage `top` or `bottom` on a relative box

Resolves against the containing block's HEIGHT, where every other percentage in the box model takes
its width. The frames are 380 wide and 44 tall, so the two readings are 95px and 11px and cannot be
confused.

- **`#block`, `#bottom`, `#float`, `#atomic`, `#item`, `#beside`, `#table`** each move 11px: one per
  route a box is laid out by. `#beside` is a formatting context narrowed by a float, which has a
  call of its own.
- **`#chained`** is inside a box of `height: 50%`, a definite height reached through a percentage,
  so its quarter is 5.5px.
- **`#auto` and `#minimum`** do not move. A height that came from the content is not definite, and
  neither is one that came from `min-height`, and the percentage is then `auto`.
- **`#falls`** shows what `auto` means here rather than zero: `top: 50%` gives way to the
  `bottom: 4px` beside it, and the box moves up.
- **`#cell` and `#row`** do not move, a row's height being a result of the table's own layout. The
  row declares one and still counts as auto.

**Boxes**: 46 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

