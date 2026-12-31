# A box with a height that goes over a page

A page ends at the first line that has no room, which is above the end of the paper. A box with a height has that height on
all its pages together, down to the end of the paper on each. So what the last line leaves empty comes out of the part
overleaf, and what follows the box is higher by that much. Each of the eight has two pages of its own:

1. **`height`.**
2. **`min-height`.**
3. **`aspect-ratio`.**
4. **A flex column**, with an item that grows.
5. **A box in another**, both with a height and both over the page.
6. **`border-box`**, with padding and a border.
7. **A page break inside the box.** What is left of the height is overleaf.
8. **A picture** that is moved overleaf in it, and a float after it.

**Residual**: none.
