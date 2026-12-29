# What is around an absolute box with no offsets

- **`#wide` to `#widemargin`** have more text than fits. The room there is goes from where the box is
  to the far edge of its containing block, so a box further along wraps sooner.
- **`#cell` to `#inabs`** are inside another box that is moved as a whole.
- **`#margins` to `#margint`** have margins above, which count in full.
- **`#indentafter` to `#indentafterx`** come after a block, where there is no indent.
- **`#emptyb` to `#wbr`** come after what takes no room.
- **`#tcell` to `#itable`** are parts of a table, which an absolute box cannot be.

The pixels that differ are the edges of the bullets in `#list`, by up to 4 levels.
