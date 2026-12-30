# A flex row that goes over a page

Every item of a row is broken by itself, at its own lines, and the container ends where the last item does. All of the row was
broken at one place.

1. **Three items**, stretched, in a container with a border.
2. **A row that wraps.** An item of its second line has no room, and all of that line goes overleaf.
3. **`align-items: center`.** An item goes on overleaf from its own first line there.
4. **Items with paragraphs in them**, one with padding.
5. **A picture that has no room**, beside lines that have. All of the row goes overleaf.
6. **A column**, which is broken as blocks are.
7. **A row that wraps, with gaps.**
8. **A row beside a float.**
9. **A page break inside an item.** It is of that item alone.

**Left out**: a flex container inside an item, and a float inside one. What is in an item is laid out before the page is known,
so neither gains or loses anything.

**Residual**: 1.0000 on all pages. Eight of them have up to three pixels one shade out, from the widths that PDFium
truncates.
