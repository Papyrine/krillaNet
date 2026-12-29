# flex/paint_order

# Flex items over one another

Each item is painted whole before the next, as an inline-block is. They were painted in phases, so the
text of one was over the background of the next.

- **`#text` to `#order`** overlap by overflowing, by a margin, and in the order `order` gives.
- **`#sib` and `#sibafter`** are blocks beside a flex container, where the phases do apply.
- **`#float` and `#floatin`** have a float outside and inside.
- **`#nested` to `#inlineflex`** have a flex container in an item, a moved box, bare text, a column, an
  item that clips, and an inline-flex.

**Boxes**: 66 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

