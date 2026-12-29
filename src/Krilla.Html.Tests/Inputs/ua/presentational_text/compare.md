# ua/presentational_text

# ua/presentational_text

The presentational attributes that are not a table's: `<font>`, `<hr>`, a list's `type`, and an
image's spacing and border. Exact on all 38 boxes, at SSIM 0.9999.

The sibling scenario `ua/presentational` covers the table attributes and carries the design note
about why these have to be `ua/` scenarios at all — `flatten.css` writes author declarations that
beat a hint outright, correctly and in both engines. `ua/presentational_images` covers an image's
`align`.

AngleSharp.Css maps most of these itself now. What `PresentationalHints` adds here is the values its
mapping is stricter about than a browser — a `size` read by its leading digits, a colour written
without its hash — and the rows for those are the second `<font>` paragraph and the last three
rules. With AngleSharp's mapping alone this scenario is 46px out; with the hints as they stood
before they were rewritten over it, 17px.

What each row is for:

- The first `<font>` paragraph — the size levels, which are a table of seven keywords rather than a
  length, and the two relative forms, which count from 3 rather than from the parent. Measured
  against Chrome at every one: `size="1"` is `x-small`, `size="6"` is `xx-large`, `size="+2"` is
  `x-large` and `size="-1"` is `small`. `color` and `face` are here too.
- The second — `size="5px"`, which Chrome reads as 5 and AngleSharp refuses outright;
  `face="3D Font, Liberation Serif"`, which the CSS parser refuses as a whole, an identifier not
  being allowed to start with a digit — Chrome drops it and the text keeps its inherited family,
  where the old mapping quoted each name and drew it in serif; and `color="cc3333"`, without the
  hash.
- `#plain` — the control: a rule with no attributes, drawn by its 1px `inset` border.
- `#thick` — `size="9"`. A rule is a zero-height box drawn entirely by its border, so `size` asks
  for a thicker BOX and the two border pixels come out of it. Nine pixels tall, not eleven.
- `#solid` — `noshade`, which turns the carved rule into a flat one. It is a solid GREY bar,
  measured: not the element's colour, and not the shades a carved rule derives.
- `#painted` — `color` and `width`, which is the same flat rule with the colour named.
- `#short` — `align="left"`, which is a margin pair rather than `text-align`, and `width`, which
  the border is added to: 182px for a `width="180"`.
- `#loosely` — `size="9px"`, nine pixels tall in Chrome and untouched by AngleSharp, which reads
  only a plain number.
- `#hairline` — `size="0"`, which is ONE pixel tall, not the two an unsized rule is: a size of one
  or less, or of nothing a browser can read, drops the bottom border and keeps the top one.
- `#legacy` — `color="3366cc"`, without the hash, on a flat rule.
- The four lists — `type` in both spellings and on an `<li>` rather than its list. `#mixed` is the
  one that matters: the item's own `type` has to beat the marker its list already gave it.
- `#menu` — `type="square"` on a `<menu>`, which keeps its disc. No browser reads it, and the old
  mapping did.
- `#wrapped` — `hspace`, `vspace` and `border` on an inline image, which reach the box model an
  atomic inline was not being given at all. `image/inline_surround` measures that half in CSS.
- `#around` — `align="right"`, which FLOATS a picture where the same attribute on a paragraph
  aligns its text.

## Residuals

611 pixels differ and none of them is this feature: one or two on each corner of the bevelled
rules, a few on the list markers' antialiased circles, and the rest glyph edges among the corpus's
residuals `text/kerning` measures — most of them in the first `<font>` paragraph, which carries six sizes on
three lines.

## What to look at when it moves

Six `<font>` runs on six separate lines is the element back to block-level: it has no `display` in
AngleSharp's sheet, and `UserAgentStyles` is what supplies one. A rule two pixels too tall is the
`size` subtraction gone; a hollow one is `noshade` no longer filling. `#loosely` two pixels tall is
the leading-digits fallback gone, and `#hairline` two pixels tall is the single-pixel rule gone. A
bullet where a letter belongs is `type` losing to the user agent's own `list-style-type`.

**Boxes**: 38 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0002 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

