# What generated content inherits

From the element it is generated in. It inherited from the element around that one, so the text before a
red word in a black paragraph was black. A `text-transform` did not reach it at all.

- **`#size` to `#family`** set one property each on the element, and `#all` several.
- **`#onblock` to `#nested`** set it on a block, or further up.
- **`#em` to `#percent`** declare a size of their own, relative to the element's, or ask to inherit it.
- **`#padding` to `#blockbold`** have properties that are not inherited.
- **`#hidden` and `#shown`** are the `visibility` of the element and of the content.
- **`#only`** has no other text.

The pixels that differ are the edges of the raised letters in `#raised`, by up to 9 levels.
