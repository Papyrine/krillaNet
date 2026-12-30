# text/justify_preserved

# Justified text that keeps its spaces

With `pre-wrap` the spaces at the end of the line were counted as places to stretch, so the last word
stopped short of the edge.

- **`#one` to `#newlinespaces`** have one, two and three spaces between words, and a line break in the text.
- **`#tab` to `#tabcollapsed`** and **`#tabstretched` to `#tabbreak`** have tabs. A tab is a place to stretch, but
  not where it is the last thing in the text.
- **`#span` to `#spanspaces`** and **`#preservedin`** to **`#collapsedin`** have an element with the spaces in it.
- **`#ends` to `#longj`** are last lines that are justified too.
- **`#letters`** and **`#words`** have spacing of their own.

The letters that differ are a third of a pixel to the left, in eight rows. PDFium cuts the widths of the
letters down to whole thousandths of an em, which moves each of those by a hundredth of a pixel or two.

**Boxes**: 121 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0010 · SSIM 0.9998** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

