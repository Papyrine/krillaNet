# Kerning with a space before a closing edge

An `A` is kerned with the space after it. Where a line ends at the space the letter is as wide as it is by
itself, if anything goes by that width. There are two exceptions:

- **`#padded` to `#inner`** and **`#innerlong` to `#innerlongfits`** have padding after the space. Where the
  padding is what does not fit, the letter keeps its kerning.
- **`#throughout`** and **`#throughouttight`** are `VA `, in which every letter is kerned with the next one. A
  browser shapes the end of a line again from the last place where that changes nothing. There is none
  here, so it stays as it is. **`#notall`** has such a place.

The others have the space in the next element, in the middle of a text, and under an underline.
