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

The digits that are raised differ by up to 16 levels at their edges. Where it is more, up to 65, the text
after them starts 1/64 of a pixel further along. Chromium rounds the width of each piece of text up to
that, so ` y` in `#length` is at 604.90625 there and at 604.8984 here.
