# Generated content under a media query

A `::before` or an `::after` whose rule is inside `@media print` or `@media screen`. A PDF is print, so
the first kind applies and the second does not.

AngleSharp answers for a pseudo-element with the device the document was opened on, which is a screen,
and so it was the other way round: `#print` and `#box` had nothing generated, and `#screen` did. The
style of the element itself was always asked for with the right one.
