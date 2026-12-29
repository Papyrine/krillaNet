# image/limits

# min and max limits on an image

A limit on an image's height did not rescale its width, so `max-height` on a photograph squashed it.
And an `aspect-ratio` on an image was ignored.

- **`#maxheight` to `#minbothwidth`** are CSS 2.1 §10.4's table. Of two limits on the same side, the
  one broken by more decides, and the other dimension follows it.
- **`#minwidthmaxheight` and `#maxwidthminheight`** pull opposite ways. Both are kept and the picture
  is distorted.
- **`#widthmax` to `#widthmaxwidth`** give one dimension. The other follows it, after its own limits,
  and then takes its limits without changing the first.
- **`#padded` to `#looseminimum`** are padding, `border-box` and percentages, one of which has nothing
  to be of.
- **`#block` to `#shrink`** are the places an image can be.
- **`#ratio` to `#ratioblock`** give a ratio, which replaces the picture's own. Under `border-box` it
  is the ratio of the border box, where the picture's own is always of the picture.
- **`#zero` and `#maxzero`** limit it to nothing.
- **`#svg` to `#svgminimum`** are drawings, with and without a size of their own.

Two of the drawings carry `preserveAspectRatio="none"`. A drawing in a box of another shape is
otherwise fitted inside it by a browser and stretched here, which is not what this measures.

**Boxes**: 102 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

