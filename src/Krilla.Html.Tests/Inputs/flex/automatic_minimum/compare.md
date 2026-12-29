# flex/automatic_minimum

# How far a flex item can be squeezed

The least size of an item is that of its content, or its declared size where that is smaller. In a
column the content was not measured when a height was declared, so such an item did not shrink.

- **`#declared` to `#ratio`** declare a height, on items with no content, less content than that, and
  content of several kinds. A picture keeps the height it declares.
- **`#basis`, `#minimum` and `#none`** are a `flex-basis`, a `min-height` and `flex-shrink: 0`.
- **`#hidden`, `#hiddenauto` and `#row`** clip. Nothing holds up an item with an `overflow`, on either
  axis, and **`#rowvisible`** is the same row without one.
- **`#zero` to `#grown`** grow from a basis, past the height that was declared.
- **`#limit`** is squeezed by a `max-height`.
- **`#percent` to `#percentdefinite`** have a percentage inside an item that has been grown or shrunk.
  It is of the final height where the container has one, or where the item declared one. Otherwise
  the item's height is not one a percentage can be of.
- **`#growncentre` and `#grownend`** put a flex container in such an item. It aligns its own items in
  that height all the same.
- **`#lines` to `#linesmaximum`** are wrapped lines in a container with a height. They share the room
  out first, and items are stretched to the result.

**Boxes**: 138 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

