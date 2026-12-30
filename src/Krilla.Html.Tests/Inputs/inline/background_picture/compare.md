# inline/background_picture

# A background picture on an inline element

It was not painted. It is placed in all the lines of the element laid end to end, the way a gradient is, so
each line shows its own part.

- **`#once` to `#wrapright`** do not repeat. The picture is on the first line only, or on the last one where
  it is placed at the right.
- **`#size` to `#contain`** are the sizes.
- **`#pad` to `#borderonce`**, **`#clip`** and **`#origin`** have padding and a border, and say what the picture
  is placed in and cut by. **`#radius`** cuts its corners.
- **`#colour`** has a colour under it, and **`#nested`** another background over it.
- **`#icon`** and **`#wrapicon`** are the usual case, a small picture beside the text.
- **`#wrapsurround`** has a border that is open where the line breaks.
- **`#repx` to `#round`** are the other ways to repeat.

The pixels that differ are how the browser writes the picture in its PDF, and a block has the same ones:

- **`#right`** and **`#cover`** show part of the picture. The browser cuts that part out of it with a fraction of
  a pixel, which moves one column or row.
- **`#contain`** and **`#repx`** need a single row of the picture, and the browser draws its last row of pixels
  on past the end.
- **`#round`** is scaled twice, first as a picture and then as a pattern.
- **`#border`**, **`#radius`** and **`#image`** are up to 8 levels out along an edge.

**Boxes**: 95 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0012 · SSIM 0.9997** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

