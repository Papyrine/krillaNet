# text/break_all_cuts

# Where `break-all` cuts a word

It does not cut in front of a comma or a closing bracket, nor after an opening one. This engine cut anywhere.

- **`#c26` to `#c45`** are `one,two` in boxes of 26 to 45 pixels. With no room for the comma the letter before it goes
  down with it.
- **`#par` to `#clos`** and **`#pct` to `#sol`** are brackets, quotes, full stops, percent and currency signs, spaces and
  dashes.
- **`#allp`** has nothing but full stops, and stays whole and sticks out. **`#allq` and `#allr`** have letters before
  them.
- **`#nar`, `#nar2` and `#nar3`** are narrower than what cannot be cut.
- **`#e1` to `#ec`**, **`#pa` to `#pc`** and **`#p8`** have more than one element. The text BEFORE the place decides whether
  there can be a cut, and what closes an element stays with what is before it.
- **`#img`, `#jus`, `#shy`, `#pre`, `#ls`, `#kern`, `#fl`** and **`#y2` to `#z4`** have a picture, a justified line, a soft
  hyphen, preserved spaces, letter spacing, kerning, a float, a `<wbr>` and an empty element.

**Left out**: four letters with a mark on each, in a box that holds two. Chromium puts three of them on the first
line, and this engine all four. And the end of a `nowrap` element inside a word, where Chromium cuts and this engine does
not.

**Residual**: a few pixels at the edge of the picture and of two letters with spacing.

**Boxes**: 190 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0001 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

