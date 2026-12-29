# What follows a box with a percentage height

A box with nothing in it and `height: 50%` was taken for one with no height when its margins were
worked out, so the next box was drawn on top of it. An image's percentage height was ignored.

- **`#empty` and `#margins`** are the fault: one empty box, and two with margins between them.
- **`#loose` and `#loosemin`** have nothing for the percentage to be of. The box really has no height
  then, and its margins do collapse through it.
- **`#min` and `#zero`** are a `min-height`, and `0%`.
- **`#nested` and `#nestedloose`** chain one percentage to another, and break the chain.
- **`#image` to `#imagepadded`** are an image: block and inline, with nothing to be of, with a width
  of its own, limited by `max-width`, and with padding inside its box.
- **`#tables`** has three tables, each filling the cell of the one outside it.
