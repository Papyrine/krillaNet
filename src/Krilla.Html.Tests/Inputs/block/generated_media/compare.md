# block/generated_media

# Generated content under a media query

A `::before` or an `::after` whose rule is inside `@media print` or `@media screen`. A PDF is print, so
the first kind applies and the second does not.

AngleSharp answers for a pseudo-element with the device the document was opened on, which is a screen,
and so it was the other way round: `#print` and `#box` had nothing generated, and `#screen` did. The
style of the element itself was always asked for with the right one.

**Boxes**: 8 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

