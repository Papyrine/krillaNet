# An empty inline element

A browser reports a rectangle with no width for one, as tall as its font, where it would have been.
The box dump reported nothing.

- **`#empty` to `#emptyinline`** are beside text, before it, after it, and with no line at all, where
  the rectangle has no height either.
- **`#emptybr` and `#emptybrafter`** follow a `<br>`. Nothing after one makes no line.
- **`#emptyline`, `#emptysup`, `#taller` and `#tallend`** make a line taller that is there without
  them, and in **`#tallalone`** make none.
- **`#emptypad` to `#emptymargin`** have a surround. Only a horizontal one makes a line.
- **`#wrapafter` to `#dash`** are where a line breaks.
- **`#right` to `#centrebr`** are aligned.
- **`#margins` to `#marginlast`** are between blocks, whose margins collapse as though it were not
  there.
- **`#padempty` to `#divtable`** are in other containers.
