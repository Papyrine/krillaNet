# float/in_paragraph_edges

# What is next to a float in a line

- **`#op15` and `#op43`** have an element that opens after the float, which does not count.
- **`#twof3`** and **`#absf4`** have another float and an absolute box between the float and the end of its
  element. The end still counts.
- **`#holc33` and `#holc34`** and **`#hs33` to `#clsp4`** are either side of the width that is left.
- **`#neg50` and `#neg54`** have an element that ends with a negative margin.
- **`#sub1`, `#comma35` and `#comma36`** have a letter straight after the element.
- **`#spc43` to `#spd44`** have two spaces around it, and **`#imgs4`** a picture before it.
- **`#lead2`** and **`#lead9`** start a line with one inside an element.
- **`#empty1`** has nothing but a float in the paragraph.
- **`#wbr` and `#shy`** have one next to a `<wbr>` and a soft hyphen.
- **`#openc` to `#fopenf`** have it at the start of an element with nothing, a space, an empty element or a second
  float after it.
- **`#dopen` and `#dopenw`** are after a dash and in a word.
- **`#closep`** has an element that ends before it.
- **`#cen`, `#ind`, `#jus` and `#va`** are centred, have a negative indent, are justified, and have a `<sup>`.

**Boxes**: 275 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

