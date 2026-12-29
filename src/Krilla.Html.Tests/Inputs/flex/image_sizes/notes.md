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
