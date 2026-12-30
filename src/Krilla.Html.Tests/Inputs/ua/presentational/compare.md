# ua/presentational

# ua/presentational

The presentational content attributes on a table, which HTML maps onto CSS as declarations below
every author rule. AngleSharp.Css 1.6 performs most of that mapping itself; `PresentationalHints`
supplies the values its mapping refuses and corrects the one it gets wrong, which is the bordered
table's colour. Every row here was measured against Chrome with both halves in place, and with
each removed: with AngleSharp's mapping alone the scenario is up to 54px out, and with the hints as
they stood before they were rewritten over it, 106px.

It is a `ua/` scenario because it has to be. `flatten.css` writes `* { margin: 0; padding: 0 }` and
a `table, td, th` rule beside it, which are author declarations and therefore beat a hint outright
— correctly, and identically in both engines, which is exactly why a flattened scenario could
measure nothing here.

What each row is for:

- `#sized` — `width`, `cellpadding`, `cellspacing` and `bgcolor` on the table, `height` and
  `valign` on a row, `align`, `bgcolor` and `nowrap` on the cells. `#held` and `#loose` hold the
  same phrase and only one of them may wrap, which is what makes `nowrap` visible in the row's
  height rather than only in its width.
- `#framed` — `border="2"`, the one attribute that reaches elements it was not written on: the
  table gets a 2px `outset` and every cell inside it a 1px `inset`. `cellspacing="6"` separates them
  so both are measurable. Its colours are declared in `input.css`, which is the case of an author
  rule beating the colour the attribute implies.
- `#captioned` — `<caption align="bottom">`, which is `caption-side` and nothing else, and which
  AngleSharp does not map. It found that the property was read off the TABLE's style alone, so a
  declaration on the caption itself — which is what this attribute is — reached nothing at all.
- `#centred`, `#ragged` — `align` on a paragraph and a heading, where the same attribute means
  `text-align` rather than `float`.
- `#beaten` — the point of the whole design. Both a `width` and a `bgcolor` attribute, both beaten
  by an author rule of the lowest possible specificity. A hint applied as an inline style would
  win here, and that is the mistake this row exists to catch.
- `#bevelled`, `#blue` — `border` with no colour named. AngleSharp maps it onto `gray`, which is
  the HTML Standard's rendering section to the letter; Chrome derives the bevel from
  `currentColor`, `#a8a8a8` over `#545454` in black text and `#3f7fff` over `#1e3c78` in
  `#3366cc` text, where grey gives `#d4d4d4` over `#2c2c2c`. The cells derive theirs from their
  OWN colour, which is the same one here.
- `#ruled` — `bordercolor`, which makes the table and every cell SOLID in that colour rather than
  bevelled. AngleSharp keeps the bevel.
- `#hashless` — `bordercolor`, `bgcolor` and a cell's `bgcolor` written without the hash. The CSS
  parser refuses them in a standards-mode document, and for the border that loses the whole
  shorthand: AngleSharp alone draws no border at all. `#eight` is the one that proves the legacy
  colour parse rather than a hash put back: eight digits read as `#dd6faa`, not as `#dde6f0` at
  two-thirds opacity.
- `#percent` — `border="5%"`, which Chrome reads by its digits and AngleSharp as one pixel.
- `#zero` — `width="0"` on a table and a cell, which Chrome IGNORES; the mapping this engine used
  to have wrote a zero width and squeezed the table to its longest word.
- `#spaced` — `cellspacing="10%"`, which Chrome ignores too, leaving the user agent's 2px. The
  background is there to make the spacing visible.
- `#lefted` — `<caption align="left">`, which leaves the caption CENTRED. The old mapping put it on
  `text-align`, which is what a reading of the attribute suggests and not what a browser draws.

## Residuals

Geometry is exact on all 62 boxes, and SSIM is 0.9999 on 1,407 differing pixels, none of them this
feature: one or two pixels on each corner of every bevelled border, where two antialiased
trapezia meet on a mitre (`block/bevelled_borders` records the cause), and the right-aligned
heading's glyphs, which PDFium moves by a third of a pixel. `text/kerning` measures that.

`#lefted` has no background for a reason. With one, this engine paints the table's background
under the CAPTION as well, where Chrome paints only the grid — 4,171 pixels, and a table-painting
defect rather than an attribute one, so it is a follow-up rather than a residual of this scenario.

## What to look at when it moves

A table at its shrink-to-fit width rather than 300 is the `width` mapping gone; cells two pixels
narrower than expected is `cellpadding` losing to the user agent's own `td { padding: 1px }`.
`#beaten` at 300px wide is the reverse mistake: a hint that has stopped being a hint. Grey bevels
on `#bevelled` are the correction no longer recognising AngleSharp's `gray` — the constant in
`PresentationalHints` is the cascade's serialisation of it, `rgba(128, 128, 128, 1)`, and a change
to that serialisation silently stops the correction. `#hashless` with no border is the fallback
gone, and `#zero` narrow is the old mapping back.

**Boxes**: 62 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0016 · SSIM 0.9999** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

