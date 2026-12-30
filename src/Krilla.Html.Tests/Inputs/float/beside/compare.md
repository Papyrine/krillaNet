# float/beside

# A table or a formatting context beside a float

A table was drawn over the float. It goes beside it, as a box with an `overflow` does, and below it
when it does not fit.

- **`#table` to `#rightwide`** are tables with and without a width. A percentage is of the container.
- **`#margin` to `#autoleft`** have margins, which are measured from the container, with the float
  inside them.
- **`#caption`** has one, **`#below`** starts part of the way down the float, and **`#cleared`** is
  below it whatever its size.
- **`#hidden` to `#almost`** are the same with an `overflow` box, and its padding and limits.
- **`#flex` to `#hr`** are the other boxes that go beside: a flex container, an image, and a rule,
  which has `overflow: hidden` in a browser's own sheet.
- **`#stairs` and `#stairsfixed`** are beside two floats of different widths.
- **`#margins` to `#wrappedfits`** have a top margin. When the box moves down, its margin stops
  collapsing with its parent's.
- **`#centred` and `#rightalign`** are aligned in what the float leaves.
- **`#ratio` and `#ratiotall`** have an `aspect-ratio`, and **`#two`** is three tables in a row.

The pixels that differ are the edges of one bullet, by up to 4 levels.

**Boxes**: 243 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |
| **Page 2** | **Page 2. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0002.png" width="480"> | <img src="result%23page_0002.verified.png" width="480"> |

