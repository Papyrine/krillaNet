# block/marker_images

# A marker image beside a block

An `outside` `list-style-image` was not drawn on an item that starts with a block, there being no line in
the item itself for it to hang from. Here the image is 32px tall, twice the height of the text.

A browser lays the marker out on a line of its own, with the image standing on the baseline, and puts
that line beside the item's first one so that the two baselines meet. Where the marker reaches higher it
is the content that moves down, so an item with 16px text is 36px tall.

- **`#text` to `#lipad`** are what the item can start with. In **`#h`** the first block has no line, and it
  stays where it is while the one after it moves down.
- **`#empty`, `#none`, `#abs` and `#hr`** have nothing for the image to stand beside, and it makes a line.
- **`#table` to `#flex`** start with something that is not an ordinary block. **`#ulsame`** has two images
  side by side, the inner item's and the outer one's.
- **`#float` and `#floatdiv`** start with a float, which does not move the image.
- **`#in`** is an `inside` image, and **`#center` to `#minh`** are the item's own properties.

**Boxes**: 167 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

