# position/static_around

# What is around an absolute box with no offsets

- **`#wide` to `#widemargin`** have more text than fits. The room there is goes from where the box is
  to the far edge of its containing block, so a box further along wraps sooner.
- **`#cell` to `#inabs`** are inside another box that is moved as a whole.
- **`#margins` to `#margint`** have margins above, which count in full.
- **`#indentafter` to `#indentafterx`** come after a block, where there is no indent.
- **`#emptyb` to `#wbr`** come after what takes no room.
- **`#tcell` to `#itable`** are parts of a table, which an absolute box cannot be.

The pixels that differ are the edges of the bullets in `#list`, by up to 4 levels.

**Boxes**: 164 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

