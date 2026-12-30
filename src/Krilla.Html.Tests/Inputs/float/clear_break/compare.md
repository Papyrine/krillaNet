# float/clear_break

# `clear` on a `<br>`

What comes after a `<br>` with `clear` begins below the floats that it names. It stayed beside them.

- **`#left` to `#none`** have the property. **`#a-left` to `#a-junk`** have the attribute, where `all` is `both` and
  capitals do not matter. In `#a-css` both are there, and the property wins.
- **`#last`**, **`#only`**: nothing comes after it, and the block goes down to the end of the float all the same.
- **`#first`**: it is alone on its line, which is above the float's end. **`#twice`**: the second one has a line of its own
  below the float. **`#empty-line`**: that line is beside it.
- **`#nothing`**, **`#after`**: there is no float yet when the line ends.
- **`#tall`**, **`#beside`**: a float that comes after it goes below as well.
- **`#p` to `#p-other`** clear a float of another block. **`#p-margin`** keeps the margin under its block, **`#p-height`** its
  height, and **`#p-least`** grows.
- **`#block`** has `display: block`, which changes nothing.
- **`#half`**, **`#short`**: a float that ends between two pixels, and one that ends above the end of the line.
- **`#under`**: a float that had no room beside the line is cleared too.
- **`#wbr`**: a `<wbr>` clears nothing.

**Residual**: none.

**Boxes**: 145 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

