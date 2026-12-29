# text/decoration_style

# text/decoration_style

The colour and the rule style of a text decoration, both of which were read and neither honoured: a
coloured underline came out in the colour of the text and a dashed one came out solid.

`text-decoration-color` is the simpler half and is exact. `#coloured` draws its rule in `#c02020`
and the row is one solid span of it. The colour goes with the
decoration, so a rule declared on an ancestor is drawn through its descendants in that ancestor's colour.

The three styles were measured out of the reference rather than derived, and none of the numbers is
obvious:

- **`double`** has its second rule one pixel more than the thickness further down. The thickness is 1.6px
  here, a tenth of the font size, so at baseline+1 the second is at baseline+4.
- **`dashed`** is three widths on and two off, and **`dotted`** one of each, and both lengths go by the
  thickness rounded to 2px. The rule is stroked 1.6px thick, where a solid one is cut down to 1px.
- The patterned rule is CENTRED half its thickness below where the solid one starts.

This said that a patterned rule is twice as thick as a solid one, which is what 16px looks like.
`text/decoration_sizes` has the other sizes.

`wavy` is reported and drawn solid.

**Residual**: SSIM 0.9999, and the remaining pixels are one thing. Chrome interrupts an underline
around a descender, which is `text-decoration-skip-ink` at its default of `auto`. Sixteen pixels in
`#plain`, at the `p` of "plain", the comma, and the `p` of "comparison". Implementing it needs the
glyph outlines rather than the advances, and it is not reported: it is a default rather than a
declaration, so a report would fire on every underlined document ever converted.

What to look at: the gaps in the Chrome underline under each descender, and their absence in ours.

**Boxes**: 14 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

