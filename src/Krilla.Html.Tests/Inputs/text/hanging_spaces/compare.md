# text/hanging_spaces

# Preserved spaces at the end of a line

Under `pre-wrap` the white space at which a line wraps hangs off its end, whichever elements it is in, and
the line is aligned without it. Padding there is still part of the line.

- **`#right` to `#left`** have two spaces before a closing edge, and **`#twicer` to `#twicel`** have more in the
  next element.
- **`#glued` to `#hollow`** have the edge between the spaces, before them, and round nothing else.
- **`#forcedr`**, **`#forcedj`** and **`#breakr` to `#longc`** end at a line break instead, and **`#endr`** at the
  end of the text. The spaces count towards the width there.
- **`#opentight` to `#onlyfits`** have an element that starts with the space.
- **`#tabwraps` to `#tabbreak`** end with a tab, which hangs too.

**Boxes**: 113 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

