# Limits on an image, combined

`image/limits` takes the limits one or two at a time. These are the combinations left over.

- **`#bothmax` to `#three`** are two on one side, two on opposite sides, and three with a height.
- **`#sized` to `#sizedwidth`** are `border-box`, with the picture's own ratio and with one given.
- **`#percentmax` and `#percentwidth`** mix a percentage of the width with a limit on the height.
- **`#heightmax`** has a height and a `max-width`, and is distorted.
- **`#autoratio`** is `aspect-ratio: auto 1/1`, which is only for a picture with no ratio of its own.
- **`#line`** has an image limited both ways between words.
