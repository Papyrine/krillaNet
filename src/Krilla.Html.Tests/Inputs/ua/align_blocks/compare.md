# ua/align_blocks

# ua/align_blocks

The half of `align` that is not about text. In Chromium the `-webkit-center`, `-webkit-right` and
`-webkit-left` keywords of `text-align` mean their plain counterparts for a line of text and ALSO
align a block-level child narrower than its container — which is what centres a table inside
`<div align="center">`, `<center>` or `<td align="center">`, and so is how legacy HTML centres
anything at all. Before this the engine aligned the text and left every such table at the left
edge, and reported nothing.

It is a `ua/` scenario because it has to be: `flatten.css` writes `text-align`-free author rules
that would still beat a presentational hint on the margins it zeroes, and the point is what the
attribute and the `center` element do on their own.

## What was measured

Every rule below was probed out of Chromium one arrangement at a time before anything was written,
and every row here is one of those arrangements:

- `#table_centre`, `#box_centre`, `#table_right`, `#box_right`, `#box_middle` — `align` on a `div`,
  which AngleSharp.Css maps onto the `-webkit-` keyword itself. A table and a fixed-width box are
  aligned alike, and `middle` is `center`.
- `#table_center_element`, `#box_center_element` — `<center>` behaves exactly as
  `<div align="center">`. AngleSharp's sheet and `UserAgentStyles.Corrections` both said the plain
  `center`, which centres the text and leaves the table where it was; it is `-webkit-center` now,
  Chromium's own rule.
- `#margin_left`, `#margin_right` — the author's margins are KEPT, and it is the MARGIN box that is
  aligned. What is left after both margins is added to the left one, so a 200px box with
  `margin-left: 40px` in an 800px centred container sits at 320, not at 300 (border box centred) and
  not at 40 (margin honoured, alignment ignored). A right-aligned box keeps its `margin-right` the
  same way and ends forty pixels short of the edge.
- `#auto_right`, `#auto_left` — an `auto` margin on EITHER side switches the alignment off, and the
  ordinary auto-margin rule applies instead: `margin-right: auto` keeps the box at the left edge
  inside a centred container, `margin-left: auto` pushes it right.
- `#grandchild`, `#nested_left`, `#own_left` — it inherits with `text-align`, so a grandchild is
  aligned in its full-width parent; an inner `align="left"` overrides it; and it is the
  CONTAINER's value that places a box, so a box declaring `text-align: left` for itself is still
  centred.
- `#cell_table`, `#row_box` — `align` on a cell and on a row, which AngleSharp also maps onto the
  `-webkit-` keywords. A nested layout table inside a centred cell is the commonest form of all.
- `#inherited_table`, `#table_text`, `#plain_table_text` — the rule nobody would guess. An HTML
  `<table>` RESETS a `-webkit-` keyword to the initial value, inherited or declared — Chromium's
  style adjuster, not CSS. So a table inside `<div align="center">` is centred, but a table in one
  of its cells sits at the cell's left edge and the cells' text is left-aligned; a plain
  `text-align: center` on the same container inherits through the table as any inherited value does,
  centring the text and aligning no table at all.
- `#display_table` — that reset is by ELEMENT, not by `display`: a `div` with `display: table`
  keeps the keyword and its descendant is centred.
- `#paragraph_centre`, `#paragraph_right`, `#heading` — `<p align>` aligns a `display: block` child
  and `<h3 align>` does not: Chromium maps a paragraph's attribute onto the `-webkit-` keyword and a
  heading's onto the plain one. AngleSharp gives the paragraph the PLAIN keyword, so
  `PresentationalHints` replaces it — see the limitation below.
- `#image`, `#capped`, `#overflowing` — a block-level image is aligned like any block; so is a box
  whose auto width `max-width` clamped; and a box wider than its container stays at the start edge,
  only what is left OVER being shared.

And what is NOT aligned, each measured at the start edge:

- `#author_plain` — an author `text-align: center` beats the attribute, and the plain keyword aligns
  no block. Inline style here, but any author rule does it.
- `#justified` — `justify` has no `-webkit-` form.
- `#rule` — an `<hr>` inside `<div align="right">` stays CENTRED: its user-agent margins are `auto`,
  and an auto margin switches the alignment off.
- `#header_cell` — a `th`'s own centring is Chromium's `-internal-center`, which centres text and
  aligns no block.
- `#floated`, `#absolute`, `#flex_item` — a float, an absolutely positioned box and a flex item are
  each placed by a rule of their own.

## Results

Geometry exact on all 109 boxes, and pixel-identical.

## Known limitations, deliberately not rows here

- **An author rule restating a paragraph's alignment in the plain spelling loses to the
  attribute.** `<p align="center" style="text-align: center">` aligns a `display: block` child here
  and not in Chromium. AngleSharp's own mapping of the attribute and the author's declaration arrive
  as the same string, so the value test `PresentationalHints` makes cannot tell them apart — the
  same limitation its `defaults` table carries. Confined to the paragraph, because a `div` and the
  table parts already arrive with the `-webkit-` keyword and need nothing replaced; and a paragraph
  reaches a block child only through `display`.
- **A fixed-width box that establishes a formatting context beside a float** is aligned against the
  container's full width rather than the band beside the float. That is not this feature: such a box
  is not moved beside the float at all, aligned or not, which `BlockLayout.Place` already records.
- **The 1/64 pixel grid.** Chromium truncates the halved slack to a LayoutUnit, so a centred table
  can land a hundredth of a pixel left of where this puts it. Far inside the comparison's half-pixel
  tolerance, and below anything a rasteriser can show.

## What to look at when it moves

A table or box at the left edge in a centred row is the alignment not reaching `Place`, or the
container's `BlockAlign` coming back null — most likely an AngleSharp upgrade changing which
keyword it maps `align` onto, which `ParseTextAlign` has to recognise. `#inherited_table` or
`#table_text` centred is the table reset gone. `#margin_left` at 300 rather than 320 is the
border box being centred where the margin box is meant to be.

**Boxes**: 109 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

