# text/unicode_spaces

# Spaces other than the ordinary one

A line can break after U+2000 to U+200A, all but U+2007, and after U+200B, which has no width. It could not.
In everything else they are letters that happen to be blank. One stays at the end of a line and counts
towards its width. It is not widened to justify the line, nor by `word-spacing`.

- **`#b2000` to `#ba0`** have each one between two words. U+2007, U+202F and U+00A0 are the three that hold them
  together.
- **`#r2003` to `#r200b`** are aligned right, **`#n2003`** and **`#n200b`** are as narrow as the first word,
  and **`#j2003`** to **`#j200b`** are justified.
- **`#fitw` and `#fitw2`** are either side of the width with the space in it.
- **`#two` to `#zs`** have two of them, one next to an ordinary space, and one at the end of the text.
- **`#pre2` and `#pre3`** are `pre-wrap`, **`#nws`** is `nowrap` and **`#bw`** can be cut.
- **`#ls` and `#ls3`** have `letter-spacing`, which U+200B does not get, having no width.
- **`#kern2`** has one between two letters that are kerned.

The two letters that differ are a third of a pixel to the left, for the reason `text/justify_preserved` gives.

**Boxes**: 149 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0002 · SSIM 0.9999** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

