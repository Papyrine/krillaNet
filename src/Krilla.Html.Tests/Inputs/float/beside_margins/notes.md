# Margins beside a float

What `float/beside` leaves out, all identical to the browser's pixels.

- **`#mrfit` to `#mlover`** have a margin on one side that fits, or does not.
- **`#autoright` to `#autopast`** have an `auto` margin on the other, which takes what is left.
- **`#negative` to `#negativefit`** have a negative margin, which counts as nothing here.
- **`#hr` to `#hrauto`** are rules. One with `overflow: visible` lies under the float.
- **`#inside` to `#insidehidden`** have the float in the same block as the box, and **`#wrappedpad`
  to `#wrappedsecond`** have it outside. The box's top margin leaves through its parent's only while
  the box fits where that margin puts it.
- **`#previous` and `#previousfits`** follow a paragraph's bottom margin.
- **`#emptyafter` to `#empty`** have no height, which does not excuse them.
- **`#imagemargin` to `#tablefull`** are images and tables with percentages and limits.
- **`#three` to `#heighttaller`** are beside several floats, where the height decides as well.
