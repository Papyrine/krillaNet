# table/caption_block

# A block narrower than the caption holding it

The user-agent rule for a caption is `-webkit-center`, not the plain keyword, so it centres a narrower
block as well as text. `ua/align_blocks` measures the keyword; this measures that a caption has it.

- **`#default`** is centred and **`#margin`** has what is left after its own margin shared.
- **`#left`** and **`#plain`** declare an alignment. Either plain keyword aligns text alone, so
  `text-align: center` on a caption puts the block at the LEFT, which is the surprising one.
- **`#nested`** is a table, which is centred like any block, and **`#within`** shows the keyword
  stopping there: a table resets it.

**Boxes**: 46 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

