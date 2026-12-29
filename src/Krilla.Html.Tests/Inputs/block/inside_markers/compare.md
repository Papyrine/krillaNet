# block/inside_markers

# Where an inside marker goes

At the start of the line's content, wherever that is. It was always drawn at the edge of the item.

- **`#narrow`, `#two`, `#decimal`, `#indent` and `#image`** have no room for the word after the
  marker, which keeps the first line for itself. In **`#two`** there is a shorter word that fits.
- **`#nowrap`** does not wrap, so the word stays.
- **`#beside`, `#besidewide`, `#floated` and `#floateddecimal`** are beside a float.
- **`#intrinsic` and `#least`** size the list by its content.
- **`#indented` to `#right`** have an indent, or are aligned, and the marker goes along.
- **`#alone` and `#aloneright`** have a word wider than the list on the second line. Text that does
  not fit starts at the edge however it is aligned.
- **`#emptycentre` and `#emptyfloat`** have no content.
- **`#outcentre` and `#outfloat`** are `outside` markers. A float moves one and an alignment does not.

The pixels that differ are the edges of bullets, by up to 4 levels, or more in `#centre` and
`#right`, where the bullet starts at a fraction of a pixel.

**Boxes**: 103 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0003 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

