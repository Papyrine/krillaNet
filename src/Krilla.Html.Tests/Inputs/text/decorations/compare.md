# text/decorations

# text/decorations

The three rules, alone and together. Underline was the only one painted; overline and line-through
were recognised and dropped, which is the worst of the three states — a strike that vanishes turns
deleted text back into text that still reads as current.

None of the positions comes from the font. They come from the font size, by the rules `text/decoration_sizes`
measures. At 16px Liberation Sans:

- **underline** at baseline + 1.
- **line-through** at baseline − 5.
- **overline** at baseline − 15.

This said that they were the font's own `post` and `OS/2` numbers. Those round to the same three rows at 16px
and at no other size, so this scenario could not tell.

All three land on the row the browser puts them on, and the page is pixel-identical.

`#nested` has a red word in a struck-out line. The strike belongs to the element that declares it, so it is
black under the red word as well.

What to look at: whether `#all` carries three rules and `#through` one. A missing overline is the
rule with no font metric behind it.

**Boxes**: 9 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

