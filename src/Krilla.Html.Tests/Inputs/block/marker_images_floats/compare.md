# block/marker_images_floats

# Markers beside a float

An `outside` marker is moved by a float beside its line, but only by a float written BEFORE the item. One
inside the item moves the text and leaves the marker where it was.

`i` is an 8px image and `n` a number. After that:

- **`in`**, **`indiv`** and **`midin`** have the float in the item, and nothing moves.
- **`out`** to **`bfc`** have it before the list, 30px wide, and the marker goes with the text.
- **`w`** to **`wtable`** have one 60px wide, which reaches past the list's own padding.
- **`outpad`**, **`wpad`** and **`wdivpad`** have padding that puts the first line below the float, and
  **`outs`** and **`wsmall`** a float that ends part of the way down it. What counts is whether the float
  reaches the top of the marker's own line.
- **`wover`** is an item with `overflow: hidden`, which goes beside the float whole.

The rest are about inheritance: **`#nestnone`** to **`#nestol`** are lists inside an item with an image,
and only `list-style` or `list-style-image` on the inner one gets rid of it.

**Boxes**: 294 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

