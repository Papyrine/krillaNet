# What an anonymous block inherits

The text beside a block is in a box of its own, which inherits what the container has. It took the
initial value of `text-indent`, `text-align-last` and `visibility`.

- **`#indent`** indents the first line of the container only, not the text after the block.
- **`#last`, `#hidden` and `#lineheight`** are the others.
- **`#flex` and `#flexlast`** make the text a flex item, and each item is indented.
- **`#table` to `#rowhide`** make it a cell.
- **`#width`** sizes a float by it.
