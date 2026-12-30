# float/full_width

# A float as wide as its container, or wider

- **`#closed` and `#closedbr`** leave no room, and everything is below, a line with nothing but a
  `<wbr>` included.
- **`#overwide` to `#overempty`** have a float wider than the container, which is the same.
- **`#order`** has three floats. The second does not fit beside the first and drops, and the third,
  which would fit higher up, starts no higher than the second.

**Boxes**: 27 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

