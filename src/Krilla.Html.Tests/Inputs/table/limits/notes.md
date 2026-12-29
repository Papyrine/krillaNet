# A minimum and maximum width on a table

- **`#min` to `#maxpercent`** are tables with no width. `max-width` cannot make one narrower than its
  columns' longest words.
- **`#width` to `#both`** have a width as well. The minimum wins over the maximum.
- **`#border` and `#content`** are the two values of `box-sizing`, a browser's own sheet choosing
  `border-box` for a table.
- **`#margins` and `#minmargins`** are centred at the limited width.
- **`#float` to `#innerwidth`** are floated, or in a float sized by them.
- **`#fixed`** is the fixed layout, **`#caption`** has a word wider than the limit, and **`#wide`** and
  **`#over`** are limited from a percentage and to more than there is room for.
