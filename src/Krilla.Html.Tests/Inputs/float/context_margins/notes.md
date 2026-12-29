# The margins of a box beside a float

A box with an `overflow` goes beside a float. Its margins were taken out of the room that was left, on
both sides, and it was not moved by the left one.

A margin on the side of the float is measured from the container, and the float is inside it. So it
does nothing until it reaches past the float.

- **`#plain` to `#negative`** are that margin: none, less than the float, more, and below zero.
- **`#far` and `#both`** are the margin on the other side, which does come out of the width.
- **`#auto`** is nothing.
- **`#right` to `#rightnegative`** are the same with the float on the right.
- **`#ratio` and `#padded`** are a box that does not fill the room, and one with padding.
