# Percentage padding on a box sized by its content

A percentage padding was measured as nothing, and then taken out of the width that gave. The content
was left too little room and wrapped.

- **`#float`, `#inline`, `#absolute`, `#item` and `#column`** are the boxes sized that way. The
  padding goes round the content.
- **`#itemgrown`** is flexed, so its padding comes out of a width already settled.
- **`#declared` and `#sized`** declare a width, under each `box-sizing`.
- **`#narrow` and `#max`** have less room than the content and the padding want.
- **`#nested`** has the padding on a child. The float does not know its own width yet when it measures
  that, so the padding does count as nothing there and the words wrap.
- **`#one`** is padded on one side.
