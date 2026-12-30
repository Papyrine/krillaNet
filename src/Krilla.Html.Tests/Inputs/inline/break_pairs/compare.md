# inline/break_pairs

# Where a line breaks depends on both characters

A line broke after every dash and nowhere else but at a space. It depends on what comes next as well:
`one-)two` stays together. And there are more places: after `?` and an ellipsis, and in front of an em dash.

- **`#paren` to `#dig`** have an em space and then each of those.
- **`#dparen` to `#dnbs`** have a hyphen, **`#dem` and `#dem2`** an em dash, and **`#zp`** a zero-width space,
  after which anything can start a line.
- **`#q` to `#hl`** have a question mark and an ellipsis, and **`#bef`** is before an em dash.
- **`#pp`, `#pc` and `#cur`** have a bracket after a bracket, and a percent sign before a bracket and a pound sign.
- **`#bar`**, **`#sol2`** and **`#cyr`** are a bar and a solidus. After one a line can break in front of a letter
  that is not ASCII.
- **`#qd`** has quotes round the words on both sides of an em dash.
- **`#num`** has digits, which are no different.
- **`#el` to `#el4`** have the two characters in two elements.

The rule comes from every pair of the characters up to U+00FF and from U+2000 to U+205F, some 83,000,
measured one at a time. What differs in `#cyr` is five pixels, by one level.

**Boxes**: 115 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

