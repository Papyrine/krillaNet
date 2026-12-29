# flex/absolute_static

# Where a flex container leaves an absolute child

An absolute child is not a flex item, and with no offsets it still goes where one would: aligned by
the container as though it were the only item in it (CSS Flexbox §4.1). It used to go to the corner
of the content box whatever the container said.

- **`#start` to `#evenly`** are the values of `justify-content` and `align-items`. With one item,
  `space-between` is `flex-start`, and `space-around` and `space-evenly` are `center`.
- **`#self` and `#selfend`** take `align-self` over the container's `align-items`.
- **`#rrev` to `#colrev`** and the three `#wrap` rows turn the axes. `align-content` reaches nothing.
- **`#margins` and `#mend`** align the MARGIN box, and **`#mauto`** shows an auto margin to be zero.
- **`#big` to `#bigbetween`** are larger than the container. The negative space is still shared, so
  a centred one hangs out at both ends.
- **`#left` and `#top`** give one offset, and the other axis keeps its alignment.
- **`#items`** has a real item in it, which changes nothing.
- **`#pad`** aligns in the content box, and **`#rel`** in a container that is not the containing block.
- **`#grow` and `#least`** align in the height the container ends up with, which is not known until
  its items have been laid out.
- **`#float`** moves the whole container afterwards.

**Boxes**: 66 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

