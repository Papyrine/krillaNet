# image/shrink_to_fit

# An image with a percentage in a box sized by its content

A percentage width on an image in a float, or in a table with no width, is of something that is
itself sized by the image. It came to nothing, and the picture was not drawn.

- **`#width` to `#blockhalf`** are a float. The image counts at its own size, as though the percentage
  were not there, and the percentage is then of the result.
- **`#capped` to `#narrowheight`** are a float with less room than that. The least width of an image
  with a percentage is nothing, so `max-width: 100%` keeps it inside, where **`#narrowplain`** hangs
  out.
- **`#table` to `#itemnarrow`** are the same in a cell and in a flex item.
- **`#limited` to `#padded`** are a second limit, two images, and margins and padding, which are
  added to the image and not taken from it.
- **`#vector` to `#vectorcell`** are drawings with a `viewBox` and no size. Such a drawing asks for
  nothing, so it is only there where a height gives it a width.
- **`#vectorwidth` to `#vectorlimited`** give one a percentage width, and it then asks for 300px.

**Boxes**: 135 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

