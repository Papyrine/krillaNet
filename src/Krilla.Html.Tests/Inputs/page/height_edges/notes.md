# What moves because a page ends

The document is laid out as one long page. What a page that ends moves is moved while that is done, by `PageEnds`. All five were
wrong while the document was only cut afterwards.

1. **A box in flow with a height**, and lines of its own. The box keeps its height on both pages together, so what the
   last line leaves empty comes out of the part overleaf, and what follows is higher by that much.
2. **A float that ends a little above the end of the paper.** The text overleaf is beside nothing, and has the whole width.
3. **A float that goes over the page.** The lines overleaf are beside what is left of it there.
4. **A picture that floats and has no room.** It goes overleaf, and the text stays and has the whole width.
5. **A float whose first line has no room**, though its padding has. It goes overleaf whole.

The box geometry is of one long page, for a browser reports that too.

**Residual**: none.
