# Absolute boxes in a block that goes over a page

An offset in percent, and a box between two offsets, are of the height that the containing block has on paper. That has
what is left empty under the last line of each page in it.

1. **`top: 50%`.**
2. **`top: 0` with `bottom: 0`.** It is as long as the block on both pages.
3. **`height: 100%`.**
4. **`bottom: 25%`.**
5. **A box between two offsets, with `top: 75%` inside it.**
6. **`top: 75%` in a float.**
7. **`top: 10%` with `bottom: 10%`**, and `auto` margins that centre a box.

**Residual**: none.
