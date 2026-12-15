# ua/presentational_images

# ua/presentational_images

`align` on an inline image, one value per line so each is measured on its own. Exact on all 22
boxes and pixel-identical to Chrome.

The horizontal values float the picture and `ua/presentational_text` measures one of them. These
are the vertical ones, which align it on its line, and they are where AngleSharp.Css's mapping and
a browser's part company. AngleSharp maps seven: `top`, `texttop`, `absmiddle`, `absbottom`,
`bottom` and `baseline` onto the obvious keywords, and `middle` onto `-webkit-baseline-middle`, as
Chromium does. It misses `center`, which Chrome reads as `middle`, and `abscenter`, which it reads
as `absmiddle`; `PresentationalHints` supplies both.

What each row is for:

- `#middle` and `#center` — the image's MIDDLE on the baseline. That is `-webkit-baseline-middle`,
  not CSS `middle`: a 32px image sits 16px below where baseline alignment puts it, and the line is
  32px rather than 36. `VerticalAlignKind.BaselineMiddle` is the value this needed; before it the
  cascade's `-webkit-baseline-middle` parsed as nothing and fell back to baseline.
- `#absmiddle` and `#abscenter` — CSS `middle`, which takes off half the parent's x-height as
  well, so the picture sits about 4px higher than the two above. The line is 32px all the same:
  what separates the two pairs is where the TEXT sits, which only the pixels see.
- `#texttop`, `#top` and `#absbottom` — CSS `text-top`, `top` and `bottom`, each of which hangs a
  32px line from the picture and puts the text somewhere different on it.
- `#bottom` — BASELINE in a browser, whatever the name says, so its line is the 36px one
  `#baseline` and `#unaligned` have: the picture standing on the baseline with the descent below.
- `#baseline` and `#unaligned` — the control, and the attribute that changes nothing.

With AngleSharp's mapping alone `#center` and `#abscenter` are each 4px too tall, falling back to
baseline, and every row below them moves with them.

## What to look at when it moves

`#middle` 16px high and level with `#baseline` is `-webkit-baseline-middle` no longer parsing.
`#center` there too, with `#middle` right, is the fallback gone. `#absmiddle` level with `#middle`
is the two kinds of middle merged.

**Boxes**: 22 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

