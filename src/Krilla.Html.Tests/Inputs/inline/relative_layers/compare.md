# inline/relative_layers

# What a moved inline element leaves behind, and what it is painted over

An element painted apart from its line, by `position`, `opacity` or `transform`, is taken out of the line
and put back over it. The line keeps the room, and everything round the element has to come out as though
it had never moved.

- **`#plain` to `#onlybg`** have the moved element inside another one. The outer element's background goes
  behind the room and not behind the moved text, and its height is that of its own font.
- **`#op`, `#opin` and `#opabs`** are faded, and **`#trans`** is transformed. A faded element fades as one,
  overlapping pieces included, and is NOT what an absolute box in it is placed against. A transformed one
  does not exist: `transform` does nothing to an inline element.
- **`#blockend` to `#blockbr`** have a block in a positioned element, and an absolute box beside it.
- **`#floatin` and `#flt`** have a float in it or before it.
- **`#pcpad` to `#pcanon`** are percentages, with padding and with an anonymous block in between.
- **`#empt`, `#emptc` and `#emptm`** have nothing in them but an absolute box, which makes no line.
- **`#relabs`** has an absolute box with no offsets, which goes where the text would.
- **`#over`** is clipped by a block with `overflow: hidden`.
- **`#hid`** is hidden, with visible text in it.
- **`#stick`** is a sticky image.

**Boxes**: 121 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

