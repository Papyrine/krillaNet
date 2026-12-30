# inline/closing_edges

# The end of an element where a line breaks

An element's closing padding, border and margin stay on the line with what is before them. The line
broke in front of them, so the padding of `<span>xx A </span>` was drawn at the start of the next one.

- **`#fits` to `#margin`** have a space before the closing edge. The word is fitted without the edge and
  the space goes, so the edge can stick out of the box.
- **`#nested` to `#opentight`** have two elements ending together, a space on both sides of the edge, on the
  outside only, and another element after it.
- **`#only` to `#onlyfit`** and **`#spaceonly` to `#spaceonlytight`** are padded elements with only a space in
  them.
- **`#nowrapin` to `#wrapin`** have `white-space: nowrap` inside and outside.
- **`#pre` and `#prethree`** are `pre-wrap`, where the spaces stay and hang off the end.
- **`#right` to `#two`** are aligned lines, and lines that go on with a picture, a box, a `<br>`, an empty
  element, or nothing.
- **`#fit` to `#cellboth`** are sized by their content. The closing edge counts with the word before it.
- **`#dash`**, **`#wbr`** and **`#imageclosed`** have no space. The edge is part of the word there, and all of
  it goes down.
- **`#hollow` to `#hollowwithinfits`** have an element with padding and nothing in it. It stays on the line,
  room or not, unless it is inside another that goes down.
- **`#breakin`** and **`#breakbefore`** have a `<br>` in front of the edge and in front of the element.
- **`#breakall`** and **`#breakalllong`** can be cut anywhere.

**Boxes**: 224 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

