# A percentage column inside something else

In a table that is itself in a cell, or in a flex container, the percentage does not make the table ask
for more width, or a column of 100% would make every table around it as wide as the page. It counts again
when the table is laid out in the width it was given.

- **`#pplain` to `#poverflow`** have a column of 20% and **`#hplain` to `#hoverflow`** one of 100%, in the
  same arrangements.
- **`#pcell` to `#pdcell`** are in a cell, some with a width, and some with a box between the two.
- **`#pcaption`** is in a caption, which is no cell.
- **`#pflexitem` to `#piflex`** are in a flex container.
- **`#pfloat` to `#poverflow`** are in neither.
