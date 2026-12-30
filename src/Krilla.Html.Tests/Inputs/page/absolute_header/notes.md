# page/absolute_header

An absolutely positioned table that continues onto a second sheet, with a `thead` and a `tfoot`.
Chromium repeats both, the same as it does for a table in flow. This engine repeated neither: the
walk that collects the groups to repeat went through a box's children, its floats and its lines, and
not through the boxes positioned against it.

The paragraph is in flow and ends above the table, on the first sheet. The table has pages of its own,
so room for its header moves nothing beside it. `page/absolute_edges` has one with text beside it.

Neither band has a fill, so this measures the same thing `page/header_band` does as well: a row from
the page before would show through the header, and the header would be under it.

The words are chosen to hold no kerned pair. `text/kerning` measures what a renderer does with
those, and `Total` on its own cost this scenario seventy pixels.

Exact on geometry, and pixel-identical on both sheets.

What to look at: `Ledger` at the top of the second sheet, and `Sum` at the foot of the first.
