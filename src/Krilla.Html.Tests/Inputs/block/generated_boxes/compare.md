# block/generated_boxes

# A `::before` or `::after` that is a box of its own

One with any `display` but `inline`, or with a `position` or a `float`, is laid out as an element with the
same style would be. It was put in the line with the text whatever it said, unless it was a block in a block.

- **`#abs` to `#badge`** are absolute, against the cell and against the element they belong to. **`#line`**,
  **`#over`** and **`#under`** are stretched between offsets, the last under the text by its `z-index`, and
  **`#arrow`** is nothing but a border.
- **`#li`, `#num` and `#td`** are in a list item and in a table cell, `#num` with a counter it adds to.
- **`#flex` to `#flexa`**, **`#fxt`** and **`#fxb`** are in a flex container, where one in flow is an item and
  an absolute one is not.
- **`#fl` to `#fli`**, **`#fla`** and **`#cnt`** float, from a block and from a `span`.
- **`#ib` to `#ibr`** are inline-blocks. **`#ifl`** and **`#itb`** are an inline flex container and an inline
  table, **`#tb`** is the table that ends floats, and **`#cell`** a lone cell.
- **`#ibb` and `#ibba`** are blocks in a `span`.
- **`#wid`, `#shr` and `#neg`** are about how wide an absolute one is and where it goes with no offset.
- **`#ow` and `#owr`** have an `overflow` round them, which clips the second only.
- **`#both` and `#bothr`** have a `position` on the element and the same one on its `::before`. The two agree
  in every value and the second is still positioned: what counts is that a rule for it says so.

**Residual**: none.

**Boxes**: 111 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

