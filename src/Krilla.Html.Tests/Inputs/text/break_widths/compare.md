# text/break_widths

# How narrow a column gets when its words can be cut

As narrow as the widest piece that cannot be cut.

- **`break-all`**: the widest group of letters and signs that stay together, without the kerning at a cut.
- **`word-break: break-word`**: the widest letter.
- **`overflow-wrap: break-word`**: the longest word. It cuts a word that sticks out and makes no column narrower.
- **A soft hyphen** counts, with the letters before it. It was left out, so the hyphen stuck out of the column.

Each is a table of one pixel, which makes the column as narrow as it gets.

**Left out**: a soft hyphen in a word with `word-break: break-word`, where Chromium has one line more.

**Residual**: none.

**Boxes**: 135 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

