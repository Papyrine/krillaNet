# inline/closing_edge_kerning

# Kerning with a space before a closing edge

An `A` is kerned with the space after it. Where a line ends at the space the letter is as wide as it is by
itself, if anything goes by that width. There are two exceptions:

- **`#padded` to `#inner`** and **`#innerlong` to `#innerlongfits`** have padding after the space. Where the
  padding is what does not fit, the letter keeps its kerning.
- **`#throughout`** and **`#throughouttight`** are `VA `, in which every letter is kerned with the next one. A
  browser shapes the end of a line again from the last place where that changes nothing. There is none
  here, so it stays as it is. **`#notall`** has such a place.

The others have the space in the next element, in the middle of a text, and under an underline.

**Boxes**: 92 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

