# block/bevelled_shades

# block/bevelled_shades

The ends of the bevelled styles' shading that `block/bevelled_borders` does not reach: a colour too
pale to lighten, and an edge too thin to carve. Nothing here is specified, so all of it was measured
out of Chromium.

## A pale colour keeps itself for the lit edge

Lightening a pale colour gives white, and on a white page a white edge is one that is not there.
Above a threshold Chromium draws the lit edge in the DECLARED colour instead. The dark edge is
derived as usual, so this is not the mirror image of the rule for dark colours, which moves both.

The switch is on relative luminance. `#tint-below` is lightened although its brightest channel, 252,
beats the 236 of `#above`, which is kept. It lies between 0.830770 (`#ebebeb`, the highest seen
lightened) and 0.830777 (`#fee7d6`, the lowest seen kept), measured over 480 pastels packed around
it and 248 colours spread over the whole range.

It also explains a pair of constants. An undeclared colour is drawn `#9a9a9a` over `#eeeeee`, which
used to be recorded as two greys no derivation predicts. It is one: the undeclared colour is
`#eeeeee`, which darkens to the first and is too pale to lighten.

## One pixel is solid

A groove and a ridge are two bands, and one pixel cannot hold two. Chromium draws it solid in the
declared colour, not in either shade; this drew the outer band's. `inset` and `outset` are one band
already, so `#thin-inset` is still shaded.

`#thin-current` is where both halves meet: a 1px groove with no colour declared is plain `#eeeeee`,
whatever `color` says.

## Residual

SSIM 0.9998, and every differing pixel is on a mitre diagonal, the seam `block/bevelled_borders`
records.

**Boxes**: 12 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0003 · SSIM 0.9998** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

