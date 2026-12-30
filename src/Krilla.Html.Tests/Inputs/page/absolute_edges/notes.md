# Absolute boxes at the end of a page

A page ends at the first line that has no room, which is above the end of the paper. An absolute box goes on to the end of
the paper, and overleaf it goes on from there. It was cut where the lines were, so a strip of it was on both pages.

There are five groups of two pages:

1. **Boxes with a height, and boxes with lines.** Each breaks at its own lines, and the text beside it stays where it
   is. A box that begins where its first line has no room still has its background there.
2. **Offsets.** A box is as far from its containing block as `top` or `bottom` says, counted in whole pages, so it is no
   nearer the top of the next page when this one ends early. Boxes in it go with it, clipped or faded or not.
3. **What cannot be moved.** Something that asks not to be broken is broken where the box begins with it, and so is a
   table row, and a picture that is absolute itself. After something else it is moved overleaf whole, and so is a
   picture that is in the box. A table repeats its header, and nothing beside it moves.
4. **After a forced break**, from the top and from the bottom.
5. **With no offsets**, where the box stands. One written on the line that goes overleaf goes with it, and one that is
   before that line stays.

**Left out**: a percentage in `top` or `bottom`. It is of the height of the containing block, and Chromium counts what is
left empty at the end of a page in that.

**Residual**: none.
