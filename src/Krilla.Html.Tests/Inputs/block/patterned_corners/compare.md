# block/patterned_corners

# Where two dashed or dotted edges meet

Two edges that are alike both paint the corner. Two that differ are each cut on the diagonal.

- **`#dr`, `#or`, `#or2`, `#dd1` and `#dd2`** have edges in three colours. **`#dw`** and **`#od`** have two widths
  as well, and **`#do`** a dashed edge beside a dotted one.
- **`#da` to `#oa6`** are translucent and all of one colour, in both patterns and several widths. The border is
  painted opaque and faded as one, or the corners would be painted twice and come out darker.
- **`#ds`, `#dsr` and `#in`** have a solid or an inset edge beside a dashed one. The dashed edge is not cut, and
  the other is painted over it.
- **`#dn` and `#dl`** have a side with no border, where there is nothing to cut.
- **`#bg`** has a background, **`#inl`** is an inline element and **`#hr`** a rule.

**Residual**: 22 pixels. 8 are the two corners of `#dsr` where solid edges of one colour meet, by 22 levels: the
edges are drawn apart here and as one shape there. The rest are one level.

**Boxes**: 54 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

