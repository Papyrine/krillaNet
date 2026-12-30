# text/underline_offset

# text/underline_offset

`text-decoration-thickness` and `text-underline-offset`, and the two measured rules underneath them
that had been wrong at every size but 16px without anything noticing.

The scenario is at **20px**, which is the point. `text/decorations` measures the default rules at
16px and is pixel-identical, and that agreement turned out to be a coincidence: the engine read the
face's `post` table, Chrome does not read the face at all, and the two round to the same answer at
16px and part company immediately above it.

Measured out of Chrome across nineteen sizes from 10px to 60px, exact at every one:

- **Thickness is `max(1, floor(size / 10))`.** Nothing to do with the font — Liberation Sans gives
  0.8px at 16px, and both rules give 1 there. At 20px the font gives 1 and Chrome draws 2. The FLOOR
  is the whole of it: 19px is one pixel thick and 20px is two, which no rounded expression
  reproduces.
- **The underline sits half its thickness below the baseline**, rounded up, and at least one pixel: the
  thickness before it is cut to a whole pixel, so `max(1, ceil(size / 20))` where none is declared.
  `#thick` at 4px sits two pixels down where the size alone says one.
- **A declared `text-underline-offset` REPLACES that position rather than adding to it.** CSS
  describes the property as an offset from the initial position, which reads as additive; at 20px the
  resolved position is one pixel down and `text-underline-offset: 6px` puts the rule six down rather
  than seven. `#lowered` is the row that says so and `#both` confirms it against an overridden
  thickness at the same time.

**Residual**: SSIM 0.9997, and all of it is `#raised`, whose rule crosses the letters. Chromium interrupts it
round every one of them, which is `text-decoration-skip-ink`, and `text/decoration_style` says why that is
left out.

What to look at: the rows each rule occupies. `#thin` is one row, `#plain` two, `#thick` four, and
`#lowered` starts six below the baseline rather than seven.

**Boxes**: 14 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0002 · SSIM 0.9997** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

