# What is still out at the end of a page

**These differ from Chromium.** The document is laid out as one long page and then cut, so nothing below the cut can move
because of it. Chromium lays out page by page. Every page here is right down to the line where it ends.

1. **A box in flow with a height**, and lines of its own. The box keeps its height on both pages together, so what the
   last line leaves empty comes out of the part overleaf. Here what follows is lower by that much, 30px.
2. **A float that ends a little above the end of the paper.** The text overleaf is beside nothing, and has the whole width. Here
   its first line was laid out beside the float.
3. **A float that goes over the page.** One line more is beside it here.
4. **A picture that floats and has no room.** It goes overleaf, and the text stays and has the whole width. Here the text
   goes with it.
5. **A float whose first line has no room**, though its padding has. It goes overleaf whole. Here its padding stays.

The box geometry is exact, for a browser reports that from one long page too.
