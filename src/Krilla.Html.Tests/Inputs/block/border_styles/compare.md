# block/border_styles

# block/border_styles

Dashed, dotted and double, per side and at two widths. All three were recognised and painted solid,
which is a quietly wrong render: the box is in the right place with the right colour, and only the
character of the frame is gone.

None of the geometry is specified. CSS says a dashed border is "a series of square-ended dashes"
and leaves every length to the user agent, so the numbers were measured out of Chrome:

- A **dash** is twice the border's width, with a gap of its width — a period of three times the
  width. An 8px border repeats every 24 pixels, 16 on and 8 off; a 3px border every 9. But that
  period is only what the pattern ASKS for: the gap is then adjusted so that a whole number of
  dashes fits the side and the last one ends on the corner. Two counts bracket the side — the most
  dashes that fit at the requested gap, and one more — and whichever leaves a gap closer to the one
  asked for wins. `#dashed`'s 266px side takes 30 dashes at a gap of 2.97 rather than 29 at 3.29,
  and `#thick-dashed`'s 276px side takes 12 at 7.64 rather than 11 at 10.
- A **dot** is the border's width across and repeats at twice it, and its SHAPE follows its size. At
  three pixels and below Chromium draws a crisp square snapped to the pixel grid — measured at ten
  widths, a 1, 2 or 3px dot comes back with no antialiased pixel anywhere in it — and from four
  upward it draws a genuine antialiased circle. Neither approximates the other, so both are drawn.
  `#dotted` is 3px and `#thick-dashed` is 8px so that the width-dependent half of both rules is
  exercised rather than assumed.
- A **double** border is two bands each a third of the width with a third-width gap, which is why
  6px reads 2-2-2 down a column of pixels and why `border: 1px double` is indistinguishable from
  solid.

A patterned edge is drawn along its own centre line rather than as a mitred trapezium. A browser
does not mitre these — dashes run past the corner and a double border's two bands span the whole
side — so the trapezium's purpose, joining two colours cleanly on a diagonal, does not apply.
`#mixed` is what keeps the two paths honest: three patterned edges and one solid on the same box,
so the solid edge still mitres while the others do not.

Three patterned edges that differ, as in `#mixed`, are each cut on the diagonal where they meet.
`block/patterned_corners` measures that, and `block/dot_fitting` how dots fill a side. The dots of a vertical edge
used to be the residual here. They are fitted in whole pixels, with what is left over at the ends.

**Residual**: 49 pixels, SSIM 0.9999. 40 are where a double border meets another side: the inner line of each side
runs on to the outer edge here and stops at the inner line of the next side there. The rest are one level.

What to look at: dash and dot size and spacing along every edge, which should match exactly.

**Boxes**: 7 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0001 · SSIM 0.9999** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

