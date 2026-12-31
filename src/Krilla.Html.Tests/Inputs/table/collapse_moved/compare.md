# table/collapse_moved

# table/collapse_moved

A collapsed table that is moved after it has been laid out. Geometry is exact and the page is
pixel-identical to Chrome.

`table/collapse` measures the border model and every table in it sits where flow put it, so it could
not see any of this. Most of what holds a table measures it first and places it second: a float, an
absolute box, a flex item, an inline-block and a table cell all do.

## What it found

**The rules stayed behind.** A collapsed table's lines belong to the table rather than to the boxes
either side of them, so they are a list on the table and not part of its subtree. `LayoutBox.Translate`
walked the subtree. The cells moved, and the lines were drawn wherever the table was first laid out,
which is usually the page origin.

**The borders were halved more than once.** Giving each box half of the line beside it rewrites the
borders that the next pass reads, and a flex item is laid out twice. Its second table came out with
quarter lines, 6px narrower than the first. The shared borders are resolved once now, as the box tree
is built.

**Whatever wrapped a table was too wide.** Two causes, both here. The intrinsic width of a table
included its own border and padding, which the caller then added again: a float round a table with a
5px border was 10px wider than the table, under either border model. And it was measured before the
borders were shared, with the `border-spacing` a collapsed table does not have.

**`position: relative` did nothing to a table**, under either border model. A table takes over its own
layout, and returned before the offset was applied.

**A `<col>` reported the wrong place.** Its rectangle left out where the table's content starts, and
did not move with the table. That reaches the box dump and nothing on the page.

## The rows

| | |
|---|---|
| `#flow` | Never moved, and so always right |
| `#absolute`, `#float` | The table itself is what moves |
| `#floated`, `#flex`, `#inline` | The table is inside what moves, and decides how wide it is |
| `#outer` | Nested in a cell that centres it |
| `#relative`, `#separate` | The offset on the table, under both border models |
| `#lifted` | Inside a relative box, with three column definitions over two columns |

There is no text and every cell is sized, so nothing here depends on a font.

**Boxes**: 105 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

