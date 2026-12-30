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
