# block/anonymous_inherit

# What an anonymous block inherits

The text beside a block is in a box of its own, which inherits what the container has. It took the
initial value of `text-indent`, `text-align-last` and `visibility`.

- **`#indent`** indents the first line of the container only, not the text after the block.
- **`#last`, `#hidden` and `#lineheight`** are the others.
- **`#flex` and `#flexlast`** make the text a flex item, and each item is indented.
- **`#table` to `#rowhide`** make it a cell.
- **`#width`** sizes a float by it.

**Boxes**: 31 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

