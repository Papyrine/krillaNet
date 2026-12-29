# inline/inline_block_alone

# An inline-block with no text beside it

An inline-block between two blocks was not drawn, and its content went with it. A run of inline
content is dropped when nothing in it survives white-space collapsing, and only text, images and
forced breaks were counted.

- **`#after` to `#twospaced`** put one before, after and between blocks, with and without white
  space round it, and two together.
- **`#empty`, `#zerowidth`, `#zeroheight` and `#hidden`** are how little is enough. An inline-block
  with no content and no size still makes a line 18px tall.
- **`#padded`, `#edge` and `#border`** are an empty inline element with horizontal padding, a margin
  or a border, any of which makes a line too.
- **`#words` and `#flex`** have content, and the second is an `inline-flex`.
- **`#wbr`** is a `<wbr>` alone. It makes a line too, 18px of nothing.
- **`#centre`, `#margins` and `#relative`** align one, give it margins and move it.
- **`#cell`, `#item`, `#float` and `#pre`** are other containers it can be alone in.

A `<b></b>` with no horizontal padding makes no line, in a browser and here. It is not in the
scenario because a browser reports a rectangle for it and the box dump does not.

**Boxes**: 101 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

