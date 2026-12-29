# inline/outline_content

# An outline round what is in an inline element

`inline/outline` is about the shape. This is about what counts towards it.

- **`#imgb`, `#ibb` and `#floatb`** have an image, an inline-block or a float two elements down, which
  counts, and with its border box (**`#imgmar`**, **`#ibmar`**). In **`#abs`** the box is absolute, and does
  not.
- **`#ibover` and `#ibtall`** have an inline-block with something hanging out of it, which does not count.
- **`#relb`, `#imgrel` and `#ibrel`** have something in them that is moved, and the ring goes to where it
  went. **`#rel`**, **`#relwrap`** and **`#op`** are moved or faded themselves.
- **`#join` to `#joinrad`** are on three lines that touch.
- **`#thick` and `#neg`** are a wide one, and one inside that would meet in the middle.
- **`#lone` and `#lonetall`** hold nothing but an image.
- **`#blockin`** has a block in it, with an outline on a span in that. **`#hid`** is hidden with visible text
  in it, and draws none.
- **`#clip` and `#trans`** are in a box that clips or is transformed.
- **`#imgfrac` to `#svg`** are on an image, and **`#two`** to **`#bgover`** are several at once.

**Residual**: 139 pixels, none by more than three levels. 61 are on a rounded corner (`#joinrad`), 66 are
in text drawn twice in one place (`#ibover`) and 12 on the edge of an image between two pixels (`#imgout`).

**Boxes**: 100 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0002 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

