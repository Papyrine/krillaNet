# Fitting an SVG into its box

An SVG with a `viewBox` is fitted into its box the way its `preserveAspectRatio` says. It was
stretched.

- **`#boxtall` to `#originwide`** are a tall and a wide box, for a drawing with a `viewBox` alone, with
  a size as well, with no `viewBox`, with `none`, with two kinds of `slice`, with a size of another
  shape than its `viewBox`, and with a `viewBox` that does not start at zero.
- **`#percenttall` and `#percentwide`** have `width="100%"`.
- **`#xminymin` to `#xminymidwide`** are the alignments.
- **`#fitcontain` to `#sizednone`** have an `object-fit`, which decides the size of the box the drawing
  is then fitted into.
- **`#inline` to `#inlineplain`** are written into the document. With no `viewBox` one is not scaled.
- **`#back` to `#backauto`** are backgrounds.
- **`#ipercent` to `#icss`** are written into the document with percentages.
- **`#ifit` to `#ifitpos`** give one an `object-fit` or `object-position`, which do nothing there.

The drawings have straight edges only. A curve in an SVG is up to 15 levels different along its edge.
