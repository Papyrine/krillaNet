# `clear` on a `<br>` beside a float that goes over a page

Where the float goes on overleaf, Chromium begins that page with an EMPTY line, and clears the float after it. So what comes
next is no higher than one line down, however little of the float is left there.

1. **14px left of the float**, and lines of 18px.
2. **34px left**, which is more than a line.
3. **4px left**, and lines of 30px.
4. **Nothing after it.** The block goes down past the empty line, and the next one is below that.
5. **Two of them.** The second has a line of its own under the empty one.
6. **The float in the line, and another after it.** That is below the empty line too.
7. **A box with a height**, which has the same height on both pages together.
8. **One in larger text.** The empty line is as tall as that makes it.
9. **A float over three pages.**
10. **A picture that has no room**, and is moved overleaf whole. The empty line is beside it.
11. **`right`**, with only a float on the left. There is no empty line.
12. **A box with padding round both.**
13. **One on the first line that has no room**, with nothing after it.

**Left out**: `widows`. Chromium does not count the lines after such a break where the float it clears goes on overleaf. So a
paragraph with more lines after it can have one line fewer on the page before.

**Residual**: none.
