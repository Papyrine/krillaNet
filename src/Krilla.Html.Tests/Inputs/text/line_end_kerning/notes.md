# The last letter before a space that is gone

`A`, `L`, `P`, `T` and `Y` are kerned with a space after them. Where the line ends there the space is dropped, and
a browser drops the kerning too, but only where it matters how wide the line is.

Four sets of the same twelve rows are aligned left (**`#l1`** to **`#l12`**), right (**`#r1`**), to the centre
(**`#c1`**) and justified (**`#j1`**). The left ones stay kerned, and the last line of the others does not. The
exceptions are the third of each set, whose space is in the next element, and the tenth, which is underlined and
is not kerned on the left either.

**`#m1` to `#m12`** have a background, a border, bold text next, a `text-align-last`, the `start` and `end`
keywords, a `<br>`, and a letter that is not kerned with a space.

**Residual**: none.
