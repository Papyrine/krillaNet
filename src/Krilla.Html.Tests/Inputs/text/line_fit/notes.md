# How much too narrow a line may be

A line takes 1/64 of a pixel more than there is room for. Every arrangement is here twice: in a box 2/64 too
narrow, where the last word goes down, and in one 1/64 too narrow, where it stays.

A piece of text is as wide as its glyphs rounded UP to 1/64. A length, as the width of an image or of padding or a
`text-indent`, is rounded DOWN. The rows are text in one element and in several, images, inline-blocks, a hyphen,
padding, `break-all`, `break-word`, letter spacing, floats, an indent, preserved spaces and text aligned right.

**Residual**: none.
