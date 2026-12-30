# float/in_paragraph

# A float in the middle of a paragraph

A float starts no higher than the line it was written on. It started at the top of the paragraph, with
the text above it wrapped around it.

It goes beside its own line if there is room for it next to what is on the line already. Otherwise it goes
under that line, and the text after it stays on the line as long as it fits.

- **`#w4` to `#w120`** are floats of those widths after `one two `, which leaves 40px. The space before a
  float does not count, so 43px fits. **`#b43_9` to `#b45`** are either side of that.
- **`#p92` to `#p126`** have the same float in paragraphs of those widths. A word that no longer fits goes
  down, and the float stays.
- **`#nosp`** has the space after the float. **`#r30`**, **`#h40`** and **`#h10`** are on the right, taller, and
  shorter than the line.
- **`#two` to `#droplr`** have two of them. Once one has gone under the line, every later one on that line does.
- **`#margin` to `#neg2`** have margins, and are measured with them. One that comes to no width fits always.
- **`#clear` to `#clearn`** have `clear`. One that has to pass a float beside the same line goes under it.
- **`#center` to `#justify`** are aligned in what the float leaves.

**Boxes**: 337 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

