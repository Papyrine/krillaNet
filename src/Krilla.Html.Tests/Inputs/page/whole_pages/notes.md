# What goes overleaf whole

A block whose first line has no room goes to the next page with its padding and its border, and with every block that
begins with it. The padding stayed behind.

1. **Padding above a line.**
2. **Padding above a box with nothing in it**, which has room for part of itself. Nothing is moved.
3. **Padding, a float and a paragraph.** The float goes with them.
4. **A flex container with padding.** The first line of its items has no room.
5. **A table** whose head has room and whose first row has not.
6. **A box with a height**, second in its container. Only that one goes.
7. **Three blocks**, each the first thing in the one before it.
8. **A list item**, with its marker.
9. **A border above two lines**, after a paragraph that stays.

**Residual**: none.
