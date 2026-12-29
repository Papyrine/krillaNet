# page/header_band

# page/header_band

What is painted in the strip a repeated `thead` takes at the top of a continuation page, across five
tables and six sheets. `page/table_header` measures that the header is there. This measures that
nothing else is.

A repeated header is made room for by moving the whole of the page's content down, and what moves
with it is the row that ended on the page before: it used to land above the sheet, and now lands
exactly where the header goes. In `page/table_header` the header has a fill of its own and is drawn
afterwards, so the row under it is covered and nothing shows.

## What each table is for

Each one crosses one page boundary, and each takes away one of the things that hid the fault.

- **`#unfilled`**, onto page two. The header has no background, so whatever is under it shows. The
  body has a fill of its own that only the second column lets through: that box does not END at the
  break, it goes on past it, and Chromium resumes it below the header rather than behind it.
- **`#relative`**, onto page three. The header IS filled, and the table is positioned, so it paints
  after everything in flow. The header was being drawn with the page's in-flow content, which put
  it under the table's own background and under the row from the page before.
- **`#spaced`**, onto page four. The separated model with a border, a padding and a 3px gap above
  the header on page three. None of the three is there again on page four: Chromium puts the header
  flush with the top of the sheet and one `border-spacing` under it. The table's side borders and
  background do run on behind it.
- **`#spanning`**, onto page five. A cell spanning rows on both sides of the break, which is a
  fragment for the same reason the `tbody` above is one, and which carries text on the first of its
  two pages only.
- **`#collapsed`**, onto page six. One header cell over two columns, so there is a vertical rule
  under the header and none in it. Each row's vertical rules run half a line past the end of the
  row, so the last row's reached up through the header.

## The arithmetic

Every sheet but the last is filled to its edge by whole rows, so the page boundary falls exactly on a
row boundary each time. That is the arrangement where the row before ENDS at the page's top rather
than above it, and it is also what keeps three other differences at the FOOT of a page out of the
scenario, each of them a real one that this is not about.

`tr { break-inside: avoid }` is there because Chromium splits a row at the page edge and this engine
never does. `#spanning` drops it: under it, Chromium moves the whole group of spanned rows overleaf.

`table-layout: fixed` keeps the column algorithm out of it.

Exact on geometry, and pixel-identical on all six sheets.

What to look at: the top of every sheet from the second on. A strip of another colour behind a
header, or a second line of text through it, is the page before showing. A header missing from page
three is the paint order. A header a few pixels down from the top of page four is the table's border
or its gap being repeated with it.

**Boxes**: 109 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |
| **Page 2** | **Page 2. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0002.png" width="480"> | <img src="result%23page_0002.verified.png" width="480"> |
| **Page 3** | **Page 3. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0003.png" width="480"> | <img src="result%23page_0003.verified.png" width="480"> |
| **Page 4** | **Page 4. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0004.png" width="480"> | <img src="result%23page_0004.verified.png" width="480"> |
| **Page 5** | **Page 5. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0005.png" width="480"> | <img src="result%23page_0005.verified.png" width="480"> |
| **Page 6** | **Page 6. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0006.png" width="480"> | <img src="result%23page_0006.verified.png" width="480"> |

