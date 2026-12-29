# page/absolute_header

An absolutely positioned table that continues onto a second sheet, with a `thead` and a `tfoot`.
Chromium repeats both, the same as it does for a table in flow. This engine repeated neither: the
walk that collects the groups to repeat went through a box's children, its floats and its lines, and
not through the boxes positioned against it.

The paragraph is in flow and ends above the table, on the first sheet. It is there because of the
limit on this. Room for a repeated header is made by moving everything on the page down, and what an
absolute table is drawn over is not part of the table, so Chromium leaves it where it was. Nothing
here can move the table and not the text beside it, so the groups repeat only on a page the rest of
the document does not reach. `RunningContentTests.AnAbsoluteTableMovesNothingBesideIt` keeps that
half, since this engine and the browser do differ there.

Neither band has a fill, so this measures the same thing `page/header_band` does as well: a row from
the page before would show through the header, and the header would be under it.

The words are chosen to hold no kerned pair. `text/kerning` measures what a renderer does with
those, and `Total` on its own cost this scenario seventy pixels.

Exact on geometry, and pixel-identical on both sheets.

What to look at: `Ledger` at the top of the second sheet, and `Sum` at the foot of the first.
