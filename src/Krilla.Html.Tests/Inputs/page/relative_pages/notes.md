# A relative position at the end of a page

A box is moved by its offsets on each page it is on, and no page ends any sooner for it. The pages were found with the box
moved already.

1. **Up from the top of a page.** It is at the foot of the page before.
2. **Down, over the end of a page.** Each part is lower on its own page.
3. **The same with a float in it.**
4. **Inline elements** on either side of the end.
5. **A box in a box**, both moved, the outer one with a height.
6. **A float that goes over the page.**

**Left out**: a line that the offset takes over the edge of the paper. Chromium cuts the line in two, with a part on each page.
Here the box is broken again where it went. `transform` is the same.

**Residual**: none.
