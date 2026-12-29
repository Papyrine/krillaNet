# block/aspect_ratio_content

# An aspect ratio with content taller than it allows

An `aspect-ratio` set the height of a box whatever was in it, so content hung out of the bottom. The
ratio's height is a least height, but only while `height` and `min-height` are both `auto` and
`overflow` is `visible`.

The blue bar after each box is where flow resumes.

- **`#fits` and `#grows`** are the two cases.
- **`#hidden` to `#min`, `#minpct` and `#clip`** switch the content's part off, with `overflow` or
  with any `min-height` that was written, `0` included. **`#max`, `#maxratio` and `#maxpct`** cap it.
- **`#padded`, `#sized` and `#height`** are the box model, and a declared `height`, which leaves the
  ratio nothing to do.
- **`#margins`, `#marginfits`, `#trailing` and `#trailmin`** have margins at the ends of the content,
  which stay inside.
- **`#float`, `#contains`, `#text` and `#empty`** have a float, which counts only in a box that
  contains its floats, then text, then nothing.
- **`#floated` to `#columnitem`** are the box itself floated, positioned and as a flex item.
- **`#percent` and `#percentfits`** have a child with a percentage height, which is of the ratio's
  height even where the content makes the box taller.
- **`#flexbox` and `#flexrow` to `#flexcolumntall`** are a flex container with a ratio. Its items are
  aligned and grow in the height the ratio gives it.
- **`#minloose` and `#heightloose`** have a percentage with nothing to be of. The `min-height` still
  switches the content's part off.

**Boxes**: 191 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

