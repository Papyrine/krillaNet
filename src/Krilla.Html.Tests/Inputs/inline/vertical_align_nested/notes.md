# What is inside a raised element

Only the element with the `vertical-align` was moved. An element nested in it stayed on the line's own
baseline, so the bold 2 of `x<sup><b>2</b></sup>` was not raised.

- **`#bold` to `#nestedlength`** are one element in another, raised, lowered, or aligned by its middle
  or its edges. The keywords use the font of the element around, not of the block.
- **`#image` to `#br`** hold an image, a box and a line break.
- **`#top` to `#topintop`** and **`#tbare` to `#bboxed`** are aligned with the top or the bottom of the
  line, and so is everything in them.
- **`#thin` to `#empty24`** have an element whose own content is smaller than it is. It counts towards
  the height of the line all the same.
- **`#before` to `#beforesup`** raise generated content.

The raised digits differ by up to 17 levels at their edges, their baseline being part of a pixel down. Where
it is more, up to 62, it is the `y` after them. PDFium cuts the widths in the PDF written here down to whole
numbers, which leaves some letters a hundredth of a pixel to the left, and it draws those a third of a pixel
over. `text/kerning` has the whole of it.
