# text/float_kerning

# A float inside a word

`AVA` is kerned, and with a float between two of the letters those two are not. Nor do they make a
ligature.

- **`#left`** to **`#right`** and **`#inspan` to `#inspanfirst`** have the float in the word and in an element in it.
- **`#absolute`**, **`#absolutebox`** and **`#absoluteinspan`** have an absolute box instead, which changes
  nothing. Neither does anything in **`#gone`** to **`#comment`**.
- **`#narrow`**, **`#nowidth`** and **`#beforespace`** have it where nothing is kerned, with no width, and before a
  space.

The letters that differ are a third of a pixel to the left, for the reason `text/justify_preserved` gives.

**Boxes**: 53 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0012 · SSIM 0.9999** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

