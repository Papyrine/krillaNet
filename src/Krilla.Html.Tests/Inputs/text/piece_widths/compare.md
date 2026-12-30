# text/piece_widths

# Text in several pieces

A browser rounds the width of each piece of text up to 1/64 of a pixel, and starts the next one there. A
piece is the text of one element on one line, less any that a line break or a tab parts. The widths were
summed as they came, so the text after another element was up to 1/64 to the left for each one before it,
and now and then on the other side of a pixel's edge.

Each group is one line of text, followed by the same text centred (`c`), aligned right (`r`), in a float
sized by it (`f`), at 13px (`s`) and justified over several lines (`j`):

- **`#i`** and **`#many`** have several one-letter elements.
- **`#sp`** has spaces inside an element, and **`#words`** has whole words.
- **`#kern`** has kerning across the end of one.
- **`#dash`** has a break inside a word.
- **`#img`**, **`#ib`** and **`#pad`** have an image, an inline-block and padding.

The rest are what else ends a piece, or changes its width: preserved white space, `letter-spacing`,
`word-spacing`, a soft hyphen, a `<br>`, a `<wbr>` and `word-break`. **`#fit`**, **`#td`** and **`#flex`** are
boxes sized by such text.

**`#hang`** to **`#hangown`** have a preserved space hanging off the end of a line that wraps. It is in the
same piece as the word before it, so the word is as wide as the two together less the space, which is rounded
down. In `#hangown` the space is another element's and so a piece of its own.

**Boxes**: 262 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

