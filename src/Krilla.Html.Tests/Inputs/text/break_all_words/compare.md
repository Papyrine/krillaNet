# text/break_all_words

# A `break-all` word that does not fit

The start of it goes on the line there is, and the rest on the next. It went down whole to a line of its own and
was only cut there, which is what `break-word` does (**`#any`**).

- **`#words`, `#one` and `#full`** have it after another word, with one letter to spare and with none.
- **`#inline` and `#after`** have the property on an element, round the long word and round the one before it.
- **`#dash` and `#hyphen`** have another place to break as well.
- **`#padded`** has padding ahead of the word, which needs room too, and **`#nowrap`** may not be cut.
- **`#right`, `#justify`, `#float`, `#preserved` and `#image`** are aligned, beside a float, after preserved spaces
  and after a picture.

**Residual**: none.

**Boxes**: 38 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

