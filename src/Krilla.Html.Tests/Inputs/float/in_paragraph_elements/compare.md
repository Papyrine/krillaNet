# float/in_paragraph_elements

# A float in a word and in an element

- **`#inword` to `#first2`** and **`#eword` to `#eword3`** have the float inside a word. No line can break
  there, so if the word does not fit beside the float they both go down.
- **`#span` to `#ein`** have it in an element, some with padding. Padding that closes the element right after
  the float has to fit beside it as well: `#e3` does and `#e4` does not.
- **`#open` to `#opendw`** and **`#nestb`** have it at the start of an element. A line that breaks in front of
  the element takes the float down with it.
- **`#wordd`** has one in a word that is too wide for what is left.
- **`#hollow` to `#hollow3`** have nothing else in the element.
- **`#img` to `#imgb`** have a picture before and after.
- **`#nest3` to `#hol4`** are 3px and 4px floats where 3px is what is left, with two elements that end
  together, a space in front of the end and behind the float, an empty element, and a padded empty element.
  A space or an element after the float is not part of the sum.
- **`#holb22` and `#holb24`** have a padded empty element after the float.

**Boxes**: 287 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

