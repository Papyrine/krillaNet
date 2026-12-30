# flex/image_sizes

# Images and boxes that shrink, or are limited, in a flex container

- **`#dmax` to `#dwrapauto`** are blocks in a column. A limit counts on the width a stretch gives, and
  a wrapping column sizes them by their content first.
- **`#ishrinkrow` to `#ishrinkcolh`** are images squeezed. The other side follows the ratio when it is
  not declared.
- **`#ibasisrow` to `#ibasisheight`** have a `flex-basis`.
- **`#ipercenth` to `#imaxpercent`** have percentages, and `#irowratio` to `#icolfit` an `aspect-ratio`
  or an `object-fit`.
- **`#isvgcolstart` to `#isvgsized`, and `#vrow` to `#vfloat`,** are drawings. One with only a
  `viewBox` takes all the room there is and does not shrink below it.
- **`#vsvg`** is written into the document, and does shrink.

The pixels that differ are one edge in `#vrowmin`, which falls on half a pixel and is rounded the
other way.

**Boxes**: 198 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |
| **Page 2** | **Page 2. AE 0.0001 · SSIM 0.9993** |
| <img src="reference_0002.png" width="480"> | <img src="result%23page_0002.verified.png" width="480"> |

